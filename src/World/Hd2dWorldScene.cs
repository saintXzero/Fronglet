using Godot;
using Fronglet.Props;
using Fronglet.Props.Catalogue;
using Fronglet.PropWorld;
using Fronglet.Simulation;
using System.Diagnostics;
using NVector=System.Numerics.Vector2;
using NVector3=System.Numerics.Vector3;

namespace Fronglet.World;

/// <summary>One disposable alternate presentation of the current PixelWorld. No model or save ownership.</summary>
internal sealed partial class Hd2dWorldScene : IDisposable
{
    private readonly PixelWorld source;
    private readonly string worldKey;
    private readonly CanvasLayer layer=new(){Layer=-1};
    private readonly SubViewport viewport=new(){OwnWorld3D=true,RenderTargetUpdateMode=SubViewport.UpdateMode.Always,
        Msaa3D=Viewport.Msaa.Disabled,Msaa2D=Viewport.Msaa.Disabled,UseTaa=false,UseDebanding=false};
    private readonly TextureRect display=new(){MouseFilter=Control.MouseFilterEnum.Ignore,
        TextureFilter=CanvasItem.TextureFilterEnum.Nearest,ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode=TextureRect.StretchModeEnum.Scale};
    private readonly Node3D root=new();
    private readonly Camera3D camera=new(){Projection=Camera3D.ProjectionType.Orthogonal,Near=.05f,Far=65};
    private readonly Godot.Environment environment=new(){BackgroundMode=Godot.Environment.BGMode.Color,
        BackgroundColor=new("#19352e"),AmbientLightSource=Godot.Environment.AmbientSource.Color,
        AmbientLightColor=new("#a8b8c5"),AmbientLightEnergy=.55f,TonemapMode=Godot.Environment.ToneMapper.Linear};
    private readonly DirectionalLight3D sun=new(){LightColor=new("#ffe4b2"),LightEnergy=1.15f,
        ShadowEnabled=true,ShadowBias=.02f,ShadowNormalBias=1.0f,DirectionalShadowMaxDistance=60,
        DirectionalShadowMode=DirectionalLight3D.ShadowMode.Parallel2Splits};
    private Fronglet.Landscape.LandscapeSun.Sample? publishedSolar;
    private WorldBridge? bridge;
    private Hd2dWorldTerrain? terrain;
    private IWorldActorPresenter? actors;
    private Hd2dWorldLifeDetails? details;
    private Hd2dWorldEffectsRig? _worldNextEffects;
    internal Hd2dEffectsReceipt? WorldEffectsReceipt=>_worldNextEffects?.Receipt;
    internal Hd2dWorldTerrain? ProofTerrain=>terrain;
    internal IWorldActorPresenter? ActorPresenter=>actors;
    internal Hd2dWorldBuildings? ProofRooms=>_nextBuildings;
    // Unimplemented optional partial calls compile away in the isolated unit.
    partial void BindSavedVisuals(SimulationWorld world, string key);
    partial void ResolveSavedKit(SourceIdentity identity, string kind, string stage, ref Kit? kit);
    partial void TraceBuildingOcclusion(Vector3 rayOrigin, Vector3 rayDirection, ref float nearestDistance);
    partial void SyncBuildingExtension(PixelWorld source, Node3D root, Camera3D camera, SimulationWorld world);
    partial void ReleaseBuildingExtension(bool ownerExiting);
    partial void SyncLightingExtension(PixelWorld source, Node3D root, Camera3D camera, DirectionalLight3D sun, Godot.Environment environment, SimulationWorld world);
    partial void ReleaseLightingExtension(bool ownerExiting);
    partial void ResolveSleepExtension(Guid buildingId, Guid actorId, ref bool found, ref NVector ground, ref float risePixels);
    internal bool TrySleepAt(Guid building, Guid actor, out NVector ground, out float lift)
    {
        bool found=false;ground=default;lift=0;
        ResolveSleepExtension(building,actor,ref found,ref ground,ref lift);return found;
    }
    internal int EggCount=>details?.EggCount??0;
    internal int BloodCount=>details?.BloodCount??0;
    private bool disposed;
    private readonly record struct VisualId(byte Domain,Guid Guid,int Number=0);
    private sealed record MeshAsset(ArrayMesh Mesh, System.Collections.Immutable.ImmutableArray<Surface> Surfaces, Fronglet.Props.Bounds Bounds, string Hash, bool ProceduralPlant=false)
    {
        // Built on a click, at most once per actual shared mesh/immutable recipe.
        internal TriangleMesh? PickMesh;
        internal TriangleMesh Picker()
        {
            if(PickMesh!=null)return PickMesh;
            // Keep the exact immutable input geometry. Headless dummy renderers can discard mesh
            // server data, so do not read vertices back from a GPU RID to implement input.
            var surfaces=Surfaces;Vector3[] faces=new Vector3[surfaces.Sum(surface=>surface.Indices.Length)];int k=0;
            foreach(var surface in surfaces)
                for(int i=0;i<surface.Indices.Length;i+=3)
                    for(int j=0;j<3;j++)
                    {
                        var v=surface.Positions[surface.Indices[i+(j==0?0:3-j)]];faces[k++]=new(v.X,v.Y,v.Z);
                    }
            var tree=new TriangleMesh();
            if(!tree.CreateFromFaces(faces)){tree.Dispose();throw new InvalidDataException("Invalid catalogue picking triangles.");}
            return PickMesh=tree;
        }
    }
    private sealed record Placed(string Kind,Selection Selection,MeshAsset Asset,MeshInstance3D Node,Sprite3D? Quantity);
    private readonly Dictionary<Selection,MeshAsset> meshes=[];
    private readonly Dictionary<string,MeshAsset> restoredMeshes=new(StringComparer.Ordinal);
    private readonly Dictionary<string,StandardMaterial3D> materials=new(StringComparer.Ordinal);
    private readonly Dictionary<VisualId,Placed> placed=[];
    private readonly HashSet<VisualId> seen=[];
    private readonly HashSet<Guid> actorIds=[];
    private readonly List<VisualId> removed=[];
    private ImageTexture? pixel;
    internal int InstanceCount=>placed.Count;
    internal int KitCount=>meshes.Count+restoredMeshes.Count+_floraMeshCount;
    internal int MaterialCount=>materials.Count;
    internal int ActorCount=>actors?.Count??0;
    internal int ChunkCount=>terrain?.Count??0;
    internal int TerrainBuilds=>terrain?.Builds??0;
    internal double LastSyncMs {get;private set;}
    internal long LastSyncBytes {get;private set;}
    internal Camera3D Camera=>camera;
    internal Vector2I InternalSize=>viewport.Size;
    internal float SunEnergy=>sun.LightEnergy;
    internal string? RecipeHash(Guid id)=>placed.GetValueOrDefault(new(0,id))?.Asset.Hash;
    internal Vector3? PropPosition(Guid id)=>placed.GetValueOrDefault(new(0,id))?.Node.Position;

    internal Hd2dWorldScene(PixelWorld source,string worldKey){this.source=source;this.worldKey=worldKey;}
    private bool WorldWindowDepth(Guid id,out float metres)
    {
        metres=0;return _nextBuildings?.TryWindowRevealDepth(id,out metres)==true;
    }

    internal void Initialize()
    {
        static T Good<T>(Result<T> result) where T:class=>result.Ok?result.Value!:throw new InvalidDataException(result.Error!.Code+": "+result.Error.Reason);
        string[] paths=["trees/small-deciduous.v1.json","stones/fieldstone.v1.json","bushes/leafy.v1.json"];
        var controls=paths.Select(p=>Good(Presets.Parse(Godot.FileAccess.GetFileAsString("res://assets/props/presets/"+p)))).ToArray();
        bridge=new WorldBridge(Good(Library.Open(Godot.FileAccess.GetFileAsString("res://art-src/prop-kits/matte.v2.json"),controls)));
        BindSavedVisuals(source.World,worldKey);
        if(source.Hd2dWorldNext)root.SetMeta("fronglet_hd2d_world_next",true);
        source.AddChild(layer);layer.AddChild(viewport);
        viewport.AddChild(root);root.AddChild(camera);camera.Current=true;
        root.AddChild(new WorldEnvironment{Environment=environment});root.AddChild(sun);
        sun.LookAt(sun.Position+new Vector3(1,-.42f,.12f),Vector3.Up);
        layer.AddChild(display);display.Texture=viewport.GetTexture();
        terrain=new(root);
        actors=source.Hd2dWorldNext?new Hd2dWorldActor3D(source,root):new Hd2dWorldBillboards(source,root);
        if(source.Hd2dWorldNext)
            _worldNextEffects=new(root,source,NextWindowPane,Hd2dEffectsOptions.FromArgs(OS.GetCmdlineUserArgs()),WorldWindowDepth);
        details=new(source,root);
        using var img=Image.CreateEmpty(1,1,false,Image.Format.Rgba8);img.Fill(Colors.White);pixel=ImageTexture.CreateFromImage(img);
    }

    private StandardMaterial3D Paint(Fronglet.Props.Material paint)
    {
        string key=Codec.PaintKey(paint);
        if(materials.TryGetValue(key,out var value))return value;
        if(materials.Count>=128)throw new InvalidOperationException("Preview material budget exceeded.");
        return materials[key]=new StandardMaterial3D{AlbedoColor=new Color(paint.Color),
            Roughness=paint.RoughnessPermille/1000f,Metallic=0,CullMode=BaseMaterial3D.CullModeEnum.Back};
    }
    private MeshAsset Asset(Selection selection, Kit? saved)
    {
        Kit kit;
        if(saved==null)
        {
            if(meshes.TryGetValue(selection,out var existing))return existing;
            if(meshes.Count>=32)throw new InvalidOperationException("Preview kit budget exceeded.");
            var resolved=bridge!.ResolveLive(selection);
            if(!resolved.Ok)throw new InvalidDataException(resolved.Error!.Code);
            kit=resolved.Value!;
        }
        else kit=saved;
        var frozen=Codec.Freeze(kit);
        if(!frozen.Ok)throw new InvalidDataException(frozen.Error!.Code);
        if(saved!=null)
        {
            if(restoredMeshes.TryGetValue(frozen.Value!.Sha256,out var existing))return existing;
            if(restoredMeshes.Count>=32)throw new InvalidOperationException("Restored recipe mesh budget exceeded.");
        }
        if(kit.Parts.Length!=1||kit.Parts[0].Offset!=NVector3.Zero)throw new InvalidDataException("Preview only supports single grounded prop/item kits.");
        var part=kit.Parts[0];var result=new MeshAsset(UploadPlantOrProp(part.Surfaces,part.Materials),part.Surfaces,kit.Bounds,frozen.Value!.Sha256);
        if(saved==null)meshes.Add(selection,result);else restoredMeshes.Add(result.Hash,result);
        return result;
    }

    private ArrayMesh UploadPlantOrProp(System.Collections.Immutable.ImmutableArray<Surface> surfaces,
        System.Collections.Immutable.ImmutableArray<Fronglet.Props.Material> paints)
    {
        var mesh=new ArrayMesh();
        try
        {
            foreach(var surface in surfaces)
            {
                using var build=new SurfaceTool();build.Begin(Mesh.PrimitiveType.Triangles);
                build.SetMaterial(Paint(paints[surface.Material]));
                for(int i=0;i<surface.Positions.Length;i++)
                {
                    var p=surface.Positions[i];var n=surface.Normals[i];
                    build.SetNormal(new(n.X,n.Y,n.Z));build.AddVertex(new(p.X,p.Y,p.Z));
                }
                // Catalogue/glTF is counter-clockwise; Godot's front face is clockwise.
                for(int i=0;i<surface.Indices.Length;i+=3)
                {build.AddIndex(surface.Indices[i]);build.AddIndex(surface.Indices[i+2]);build.AddIndex(surface.Indices[i+1]);}
                build.Commit(mesh);
            }
            return mesh;
        }
        catch{mesh.Dispose();throw;}
    }

    private Placed Get(VisualId id,string kind,WorldProp? liveProp=null)
    {
        if(!seen.Add(id))throw new InvalidDataException("Duplicate live visual identity.");
        if(placed.TryGetValue(id,out var old))
        {
            if(old.Kind!=kind)throw new InvalidDataException("Live identity changed kind.");
            return old;
        }
        string domain=id.Domain switch{0=>"prop",1=>"food",_=>"drop"};
        string key=id.Domain==1?id.Number.ToString(System.Globalization.CultureInfo.InvariantCulture):id.Guid.ToString("N");
        var identity=new SourceIdentity(worldKey,domain,key);
        var selection=WorldBridge.SelectLive(new(identity,kind))??throw new InvalidDataException("Unsupported binding: "+kind);
        Kit? saved=null;ResolveSavedKit(identity,kind,domain,ref saved);
        var asset=PixelWorld.LandscapeFloraEnabled && saved==null && liveProp is not null && liveProp.Kind is ("tree" or "bush")
            ? LandscapePlantAsset(source.FloraKeyFor(liveProp)) : Asset(selection,saved);var node=new MeshInstance3D{Mesh=asset.Mesh};root.AddChild(node);
        var badge=id.Domain==2?Hd2dWorldBillboards.MakeSprite():null;
        if(badge!=null)root.AddChild(badge);
        return placed[id]=new(kind,selection,asset,node,badge);
    }

    internal void Sync(SimulationWorld world)
    {
        long started=Stopwatch.GetTimestamp(),allocated=GC.GetAllocatedBytesForCurrentThread();
        var rect=source.GetViewportRect();
        // Full internal resolution. No viewport downsampling until native readability is accepted.
        var size=new Vector2I(Math.Max(2,Mathf.RoundToInt(rect.Size.X)),Math.Max(2,Mathf.RoundToInt(rect.Size.Y)));
        if(viewport.Size!=size)viewport.Size=size;
        if(display.Size!=rect.Size){display.Position=rect.Position;display.Size=rect.Size;}
        Hd2dWorldCamera.Bind(camera,source.GetCanvasTransform(),rect);
        if(source.LandscapeSunEnabled)
        {
            var sample=source.SolarFor(world);
            // Do not dirty the caster/shadow map each render frame while simulation time is paused.
            if(publishedSolar!=sample){PixelWorld.ApplySolarLighting(sample,sun,environment);publishedSolar=sample;}
        }
        else
        {
            float daylight=Math.Clamp((MathF.Cos(((float)world.DayPhase-.5f)*Mathf.Tau)+.2f)/1.2f,0,1);
            sun.LightEnergy=.22f+.93f*daylight;
            sun.LightColor=new Color("#b5c8ef").Lerp(new Color("#ffe4b2"),daylight);
            environment.AmbientLightEnergy=.3f+.25f*daylight;
            environment.BackgroundColor=new Color("#14262d").Lerp(new Color("#19352e"),daylight);
        }
        // Current room apertures feed lighting; lighting selects the terrain pass before upload.
        SyncBuildingExtension(source,root,camera,world);
        if(_worldNextEffects is {} nextLighting)nextLighting.Sync(camera,sun,environment,world,source.ReducedMotion);
        else SyncLightingExtension(source,root,camera,sun,environment,world);
        terrain!.ConfigureGroundCover(source.Hd2dWorldNext||LandscapeGrassPatch.Requested,source.ReducedMotion);
        terrain.Sync(world);
        seen.Clear();
        foreach(var prop in world.Props)
        {
            var p=Get(new(0,prop.Id),prop.Kind,prop);
            var pose=source.ReadWoodlandPose(prop);
            p.Node.Position=Hd2dWorldCamera.Physical(pose.Ground,pose.LiftPixels);
            if(p.Asset.ProceduralPlant)p.Node.Basis=source.FloraMeshBasis(prop);
        }
        foreach(var food in world.Foods)
        {
            if(food.Portions<=0)continue;
            var p=Get(new(1,Guid.Empty,food.Id),food.Kind);
            p.Node.Position=Hd2dWorldCamera.Physical(food.Position);
        }
        foreach(var drop in world.DroppedItems)
        {
            if(drop.Quantity<=0)continue;
            var p=Get(new(2,drop.Id),drop.Kind);
            p.Node.Position=Hd2dWorldCamera.Physical(drop.Position);
            if(drop.Quantity>1)Hd2dWorldBillboards.Place(p.Quantity!,pixel!,drop.Position,0,new(-4,-1),new(8,1),
                new Color("#d7c698")*source.Modulate,.07f);
            else p.Quantity!.Visible=false;
        }
        removed.Clear();foreach(var id in placed.Keys)if(!seen.Contains(id))removed.Add(id);
        foreach(var id in removed){var p=placed[id];p.Node.Free();p.Quantity?.Free();placed.Remove(id);}
        actorIds.Clear();
        foreach(var f in world.Creatures)
        {
            if(!source.TryActorFrame(f,out var frame))throw new InvalidOperationException("Shared pose unavailable.");
            if (!actorIds.Add(f.Id))throw new InvalidDataException("Duplicate actor identity.");var tint=source.Modulate;actors!.Show(frame,new(tint.R,tint.G,tint.B));
        }
        actors!.RetireMissing(actorIds);
        details!.Sync(world.Eggs,world.BloodMarks,source.Modulate);
        LastSyncMs=Stopwatch.GetElapsedTime(started).TotalMilliseconds;LastSyncBytes=GC.GetAllocatedBytesForCurrentThread()-allocated;
    }

    internal Guid? PickActor(Vector2 projected)
    {
        if(actors==null || !actors.TryHit(projected,out var id,out var hit))return null;
        if(details!=null&&details.TryHit(projected,out _,out var eggHit)&&eggHit.Dot(Hd2dWorldCamera.Back)>hit.Dot(Hd2dWorldCamera.Back))return null;
        return IsOccluded(hit)?null:id;
    }
    internal Guid? PickEgg(Vector2 projected)
    {
        if(details==null||!details.TryHit(projected,out var id,out var hit))return null;
        if(actors!=null&&actors.TryHit(projected,out _,out var body)&&body.Dot(Hd2dWorldCamera.Back)>=hit.Dot(Hd2dWorldCamera.Back))return null;
        return IsOccluded(hit)?null:id;
    }
    private bool IsOccluded(Vector3 hit)
    {
        // Exact rendered prop triangles only when an actor or egg silhouette is clicked. No physics
        // colliders, GPU depth readback or per-frame triangle rebuild. Leaves real gaps pickable.
        var ray=-Hd2dWorldCamera.Back;const float nearSpan=64;
        var origin=hit-ray*nearSpan;float nearest=nearSpan;
        TraceBuildingOcclusion(origin,ray,ref nearest);
        if(nearest<nearSpan-.001f)return true;
        foreach(var p in placed.Values)
        {
            var node=p.Node;var local=origin-node.Position;var localRay=ray;var localEnd=hit-node.Position;
            if(p.Asset.ProceduralPlant){var inv=node.Basis.Inverse();local=inv*local;localRay=inv*ray;localEnd=inv*localEnd;}
            var bbox=p.Asset.Bounds;var lo=bbox.Min;var span=bbox.Max-lo;
            var bounds=new Aabb(new(lo.X,lo.Y,lo.Z),new(span.X,span.Y,span.Z));
            if(!bounds.IntersectsSegment(local,localEnd))continue;
            var triangles=p.Asset.Picker();
            using var crossing=triangles.IntersectRay(local,localRay);
            if(crossing.TryGetValue("position",out var position)){
                float distance=p.Asset.ProceduralPlant?origin.DistanceTo(node.Transform*position.AsVector3()):local.DistanceTo(position.AsVector3());
                if(distance<nearSpan-.001f)return true;
            }
        }
        return false;
    }

    internal bool TryBounds(Guid id,out Rect2 bounds)
    {
        bounds=default;if(!placed.TryGetValue(new(0,id),out var prop))return false;
        Vector2 min=new(float.PositiveInfinity,float.PositiveInfinity),max=new(float.NegativeInfinity,float.NegativeInfinity);
        var b=prop.Asset.Bounds;
        for(int i=0;i<8;i++)
        {
            var corner=new Vector3((i&1)==0?b.Min.X:b.Max.X,(i&2)==0?b.Min.Y:b.Max.Y,(i&4)==0?b.Min.Z:b.Max.Z);
            var p=prop.Asset.ProceduralPlant?prop.Node.Transform*corner:prop.Node.Position+corner;
            var pt=PixelWorld.ToScreen(new(p.X*100,p.Z*100))-new Vector2(0,p.Y*(float)Registry.H*100);
            min=new(Math.Min(min.X,pt.X),Math.Min(min.Y,pt.Y));max=new(Math.Max(max.X,pt.X),Math.Max(max.Y,pt.Y));
        }
        bounds=new(min,max-min);return true;
    }

    internal void ReleaseAfterOwnerExit()
    {
        if(disposed)return;disposed=true;
        _worldNextEffects?.Release(true);_worldNextEffects=null;
        ReleaseBuildingExtension(true);ReleaseLightingExtension(true);
        details?.ReleaseAfterOwnerExit();terrain?.ReleaseAfterOwnerExit();actors?.ReleaseAfterOwnerExit();ReleaseResources();
    }

    public void Dispose()
    {
        if(disposed)return;disposed=true;
        // First detach/free render instances, then drop owned resources. Root/viewport may
        // already be exiting with the old PixelWorld; do not touch freed Godot handles.
        _worldNextEffects?.Release(false);_worldNextEffects=null;
        ReleaseBuildingExtension(false);ReleaseLightingExtension(false);
        details?.Dispose();terrain?.Dispose();actors?.Dispose();
        if(GodotObject.IsInstanceValid(layer))
        {
            if(layer.GetParent()!=null)layer.GetParent().RemoveChild(layer);
            layer.Free();
        }
        // Initialize can fail before parenting. Free unattached nodes too.
        foreach(Node n in new Node[]{display,viewport,root,camera,sun})if(GodotObject.IsInstanceValid(n))n.Free();
        ReleaseResources();
    }
    private void ReleaseResources()
    {
        foreach(var asset in meshes.Values){asset.PickMesh?.Dispose();asset.Mesh.Dispose();}
        ReleaseLandscapePlantAssets();
        foreach(var asset in restoredMeshes.Values){asset.PickMesh?.Dispose();asset.Mesh.Dispose();}
        restoredMeshes.Clear();
        foreach(var mat in materials.Values)mat.Dispose();
        pixel?.Dispose();environment.Dispose();placed.Clear();meshes.Clear();materials.Clear();bridge=null;
    }
}
