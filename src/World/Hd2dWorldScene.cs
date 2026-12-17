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
internal sealed class Hd2dWorldScene : IDisposable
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
    private WorldBridge? bridge;
    private Hd2dWorldTerrain? terrain;
    private IWorldActorPresenter? actors;
    private bool disposed;
    private readonly record struct VisualId(byte Domain,Guid Guid,int Number=0);
    private sealed record MeshAsset(ArrayMesh Mesh, Fronglet.Props.Bounds Bounds, string Hash);
    private sealed record Placed(string Kind,Selection Selection,MeshAsset Asset,MeshInstance3D Node,Sprite3D? Quantity);
    private readonly Dictionary<Selection,MeshAsset> meshes=[];
    private readonly Dictionary<string,StandardMaterial3D> materials=new(StringComparer.Ordinal);
    private readonly Dictionary<VisualId,Placed> placed=[];
    private readonly HashSet<VisualId> seen=[];
    private readonly HashSet<Guid> actorIds=[];
    private readonly List<VisualId> removed=[];
    private ImageTexture? pixel;
    internal int InstanceCount=>placed.Count;
    internal int KitCount=>meshes.Count;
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
    internal void Initialize()
    {
        static T Good<T>(Result<T> result) where T:class=>result.Ok?result.Value!:throw new InvalidDataException(result.Error!.Code+": "+result.Error.Reason);
        string[] paths=["trees/small-deciduous.v1.json","stones/fieldstone.v1.json","bushes/leafy.v1.json"];
        var controls=paths.Select(p=>Good(Presets.Parse(Godot.FileAccess.GetFileAsString("res://assets/props/presets/"+p)))).ToArray();
        bridge=new WorldBridge(Good(Library.Open(Godot.FileAccess.GetFileAsString("res://art-src/prop-kits/matte.v2.json"),controls)));
        source.AddChild(layer);layer.AddChild(viewport);
        viewport.AddChild(root);root.AddChild(camera);camera.Current=true;
        root.AddChild(new WorldEnvironment{Environment=environment});root.AddChild(sun);
        sun.LookAt(sun.Position+new Vector3(1,-.42f,.12f),Vector3.Up);
        layer.AddChild(display);display.Texture=viewport.GetTexture();
        terrain=new(root);actors=new Hd2dWorldBillboards(source,root);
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
    private MeshAsset Asset(Selection selection)
    {
        if(meshes.TryGetValue(selection,out var asset))return asset;
        // Current slice has at most 9 woodland + 13 fixed item selections; hard guard on expansion.
        if(meshes.Count>=32)throw new InvalidOperationException("Preview kit budget exceeded.");
        var resolved=bridge!.ResolveLive(selection);
        if(!resolved.Ok)throw new InvalidDataException(resolved.Error!.Code);
        var kit=resolved.Value!;
        var frozen=Codec.Freeze(kit);
        if(!frozen.Ok)throw new InvalidDataException(frozen.Error!.Code);
        if(kit.Parts.Length!=1||kit.Parts[0].Offset!=NVector3.Zero)throw new InvalidDataException("Preview only supports single grounded prop/item kits.");
        var mesh=new ArrayMesh();
        try
        {
            foreach(var surface in kit.Parts[0].Surfaces)
            {
                using var build=new SurfaceTool();build.Begin(Mesh.PrimitiveType.Triangles);
                build.SetMaterial(Paint(kit.Parts[0].Materials[surface.Material]));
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
            return meshes[selection]=new(mesh,kit.Bounds,frozen.Value!.Sha256);
        }
        catch{mesh.Dispose();throw;}
    }

    private Placed Get(VisualId id,string kind)
    {
        if(!seen.Add(id))throw new InvalidDataException("Duplicate live visual identity.");
        if(placed.TryGetValue(id,out var old))
        {
            if(old.Kind!=kind)throw new InvalidDataException("Live identity changed kind.");
            return old;
        }
        string domain=id.Domain switch{0=>"prop",1=>"food",_=>"drop"};
        string key=id.Domain==1?id.Number.ToString(System.Globalization.CultureInfo.InvariantCulture):id.Guid.ToString("N");
        var selection=WorldBridge.SelectLive(new(new(worldKey,domain,key),kind))??throw new InvalidDataException("Unsupported binding: "+kind);
        var asset=Asset(selection);var node=new MeshInstance3D{Mesh=asset.Mesh};root.AddChild(node);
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
        // Keep the 3D world reactive to day/night but don't animate decorative light motion.
        float daylight=Math.Clamp((MathF.Cos(((float)world.DayPhase-.5f)*Mathf.Tau)+.2f)/1.2f,0,1);
        sun.LightEnergy=.22f+.93f*daylight;
        sun.LightColor=new Color("#b5c8ef").Lerp(new Color("#ffe4b2"),daylight);
        environment.AmbientLightEnergy=.3f+.25f*daylight;
        environment.BackgroundColor=new Color("#14262d").Lerp(new Color("#19352e"),daylight);
        terrain!.Sync(world);
        seen.Clear();
        foreach(var prop in world.Props)
        {
            var p=Get(new(0,prop.Id),prop.Kind);
            var pose=source.ReadWoodlandPose(prop);
            p.Node.Position=Hd2dWorldCamera.Physical(pose.Ground,pose.LiftPixels);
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
            actorIds.Add(f.Id);var tint=source.Modulate;actors!.Show(frame,new(tint.R,tint.G,tint.B));
        }
        actors!.RetireMissing(actorIds);
        LastSyncMs=Stopwatch.GetElapsedTime(started).TotalMilliseconds;LastSyncBytes=GC.GetAllocatedBytesForCurrentThread()-allocated;
    }

    internal bool TryBounds(Guid id,out Rect2 bounds)
    {
        bounds=default;if(!placed.TryGetValue(new(0,id),out var prop))return false;
        Vector2 min=new(float.PositiveInfinity,float.PositiveInfinity),max=new(float.NegativeInfinity,float.NegativeInfinity);
        var b=prop.Asset.Bounds;
        for(int i=0;i<8;i++)
        {
            var p=prop.Node.Position+new Vector3((i&1)==0?b.Min.X:b.Max.X,(i&2)==0?b.Min.Y:b.Max.Y,(i&4)==0?b.Min.Z:b.Max.Z);
            var pt=PixelWorld.ToScreen(new(p.X*100,p.Z*100))-new Vector2(0,p.Y*(float)Registry.H*100);
            min=new(Math.Min(min.X,pt.X),Math.Min(min.Y,pt.Y));max=new(Math.Max(max.X,pt.X),Math.Max(max.Y,pt.Y));
        }
        bounds=new(min,max-min);return true;
    }

    internal void ReleaseAfterOwnerExit()
    {
        if(disposed)return;disposed=true;
        terrain?.ReleaseAfterOwnerExit();actors?.ReleaseAfterOwnerExit();ReleaseResources();
    }

    public void Dispose()
    {
        if(disposed)return;disposed=true;
        // First detach/free render instances, then drop owned resources. Root/viewport may
        // already be exiting with the old PixelWorld; do not touch freed Godot handles.
        terrain?.Dispose();actors?.Dispose();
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
        foreach(var asset in meshes.Values)asset.Mesh.Dispose();
        foreach(var mat in materials.Values)mat.Dispose();
        pixel?.Dispose();environment.Dispose();placed.Clear();meshes.Clear();materials.Clear();bridge=null;
    }
}
