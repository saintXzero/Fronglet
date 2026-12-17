using Godot;
using Fronglet.PropWorld;
using Fronglet.Props.BuildingShells;
using Fronglet.Props.Catalogue;
using Fronglet.Props.RoomsV2;
using Fronglet.Simulation;
using N2=System.Numerics.Vector2;

namespace Fronglet.World;

// View-local render instances. No world tick, collision, nav or inference ownership.
internal sealed class Hd2dWorldBuildings(Node3D root,WorldBridge bridge,Func<Guid,string>? accentForRoom=null,bool? worldNext=null):IDisposable
{
    internal const int Limit=128;
    // Freeze the selector on presenter creation. No view, model or setting is mutated by a flag.
    internal bool CandidateActive { get; }=worldNext ?? (root.HasMeta("fronglet_hd2d_world_next") && root.GetMeta("fronglet_hd2d_world_next").AsBool());
    internal string GeometryRevision=>CandidateActive?ShellV2.Revision:ShellV1.Revision;
    internal string InteriorRevision=>CandidateActive?WorkedRoom.Revision:"catalogue.v1";
    internal int VisiblePartCount=>live.Values.Sum(v=>v.VisibleGeometry.Count(n=>n.Visible));
    internal int ShadowCasterCount=>live.Values.Sum(v=>v.Moving.Count); // permanent shadow-only shell instances
    internal const float FloorClearance=.002f; // metres; prevents ground and floor being coplanar
    sealed class RoomView(BuildingState b)
    {
        internal readonly Node3D Node=new();
        internal readonly Dictionary<string,MeshInstance3D> Parts=[];
        internal readonly List<MeshInstance3D> VisibleGeometry=[];
        internal readonly List<(ShellGroup Spec,MeshInstance3D Instance)> Moving=[];
        internal readonly CutawayV1 Cut=new();
        internal BuildingState State=b;
        internal int Mask=-1;internal bool Food,New=true;
        internal MeshInstance3D? DoorMark;internal string Accent="original";
    }
    readonly Hd2dBuildingMeshes meshes=new();
    readonly Dictionary<Mesh,TriangleMesh> hitMeshes=[];
    static readonly Aabb roomEnvelope=new(new Vector3(-.017f,-.05f,-.017f),new Vector3(.634f,.54f,.634f)); // includes v1/v2 roof/ridge/restaurant chimney
    readonly Dictionary<string,StandardMaterial3D> accents=[];
    readonly Dictionary<Guid,RoomView> live=[];
    readonly Dictionary<string,System.Collections.Immutable.ImmutableArray<ShellGroup>> shellSpecs=[];
    readonly HashSet<Guid> seen=[]; readonly List<Guid> retired=[];
    bool disposed;
    internal int Count=>live.Count;
    internal int MeshCount=>meshes.MeshCount;
    internal int GeneratedRoomStates{get;private set;}
    internal static bool Supports(BuildingState b)=>b.Id!=Guid.Empty&&ShellV1.Supports(b.Kind)
        &&b.WidthPlots==3&&b.HeightPlots==3&&b.SleepingSlots.Length==(b.Kind=="town_hall"?3:0)
        &&float.IsFinite(b.Position.X)&&float.IsFinite(b.Position.Y);
    static MeshInstance3D Place(Node3D parent,Mesh mesh,GeometryInstance3D.ShadowCastingSetting shadows,string role)
    {
        var n=new MeshInstance3D{Mesh=mesh,CastShadow=shadows,Name=role.Replace('.','_')};parent.AddChild(n);return n;
    }

    void Mount(RoomView v)
    {
        // Lighting only queries marked, bounded rooms. The immutable ShadowsOnly meshes and
        // fixed opaque furniture cast; the moving CastShadow.Off draw-only meshes do not.
        if(CandidateActive)v.Node.SetMeta("fronglet_physical_light_root",v.State.Id.ToString("N"));
        root.AddChild(v.Node);
        if(!shellSpecs.TryGetValue(v.State.Kind,out var groups))
            shellSpecs[v.State.Kind]=groups=CandidateActive?ShellV2.Create(v.State.Kind):ShellV1.Create(v.State.Kind);
        foreach(var group in groups){
            var mesh=meshes.Shell(v.State.Kind,group);
            bool moves=group.Face.HasValue||group.IsRoof;
            var node=Place(v.Node,mesh,moves?GeometryInstance3D.ShadowCastingSetting.Off:
                GeometryInstance3D.ShadowCastingSetting.On,group.Role);
            v.VisibleGeometry.Add(node);
            if(group.Role=="door-mark")v.DoorMark=node;
            if(moves){
                // Physical walls/roof cast the same aperture shadow before, during and after a camera cutaway.
                Place(v.Node,mesh,GeometryInstance3D.ShadowCastingSetting.ShadowsOnly,group.Role+"_shadow");
                v.Moving.Add((group,node));
            }
        }
    }

    void RefreshInterior(RoomView r,int mask,bool food)
    {
        var kind=r.State.Kind;
        var selected=Selection.For("building."+kind,state:new(mask,food,"none"));
        var resolved=bridge.ResolveLive(selected);
        if(!resolved.Ok)throw new InvalidDataException("Invalid room recipe: "+resolved.Error?.Code);
        // Keep only source foundation/floor and individual furniture. Do NOT draw the old walls under the shell.
        foreach(var part in resolved.Value!.Parts){
            if(part.Index==null && part.Name is not ("floor" or "foundation"))continue;
            int variant=part.Id.Contains("furniture.bed.",StringComparison.Ordinal)
                ? (mask>>(part.Index??0))&1 : part.Id.Contains("furniture.table.",StringComparison.Ordinal)&&food?1:0;
            if(CandidateActive && part.Name=="foundation")continue; // built into the v2 floor's closed plinth.
            ArrayMesh mesh;
            if(CandidateActive){
                var piece=part.Index is {} ix?Registry.Rooms.Single(q=>q.Kind==kind).Pieces.Single(p=>p.Index==ix):null;
                mesh=meshes.Worked(kind,part.Name,piece,variant);
            }else mesh=meshes.Interior(kind,part,variant);
            if(!r.Parts.TryGetValue(part.Name,out var old)){
                r.Parts[part.Name]=old=Place(r.Node,mesh,GeometryInstance3D.ShadowCastingSetting.On,part.Name);
                old.Position=Hd2dBuildingMeshes.V(part.Offset);r.VisibleGeometry.Add(old);
            }else if(old.Mesh!=mesh)old.Mesh=mesh;
        }
        r.Mask=mask;r.Food=food;GeneratedRoomStates++;
    }

    internal void Sync(SimulationWorld world,Camera3D camera,float canvasZoom,bool reducedMotion,double deltaSeconds)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        if(world.Buildings.Count>Limit)throw new InvalidDataException("building preview limit");
        var back=camera.GlobalBasis.Z.Normalized();var pos=camera.GlobalPosition;
        if(Math.Abs(back.Y)<.001f)throw new InvalidOperationException("parallel camera cannot focus the floor");
        var focus=pos-back*(pos.Y/back.Y);seen.Clear();
        foreach(var b in world.Buildings){
            if(!Supports(b)||!seen.Add(b.Id))throw new InvalidDataException("unsupported or duplicate room");
            if(!live.TryGetValue(b.Id,out var v)){
                live[b.Id]=v=new RoomView(b);
                Mount(v);
            }else if(v.State.Kind!=b.Kind)throw new InvalidDataException("room kind changed without replacement");
            v.State=b;
            string accent=accentForRoom?.Invoke(b.Id)??"original";
            if(accent is not ("original" or "sage" or "ochre" or "indigo"))accent="original"; // unknown is never a material path
            if(accent!=v.Accent){
                v.Accent=accent;
                if(accent=="original")v.DoorMark!.MaterialOverride=null;
                else{
                    if(!accents.TryGetValue(accent,out var paint)){
                        string swatch=accent switch{"sage"=>"#8fa688","ochre"=>"#d29d57",_=>"#777da7"};
                        accents[accent]=paint=new StandardMaterial3D{AlbedoColor=new Color(swatch),Roughness=.93f};
                    }
                    v.DoorMark!.MaterialOverride=paint;
                }
            }
            var origin=Hd2dBuildingMeshes.V(Registry.BuildingOrigin(b.Position));
            origin.Y+=FloorClearance;
            if(v.Node.Position!=origin)v.Node.Position=origin;
            int mask=b.Kind=="house" && b.ResidentId!=null?1:0;
            if(b.Kind=="town_hall")for(int i=0;i<3;i++)if(b.SleepingSlots[i]!=null)mask|=1<<i;
            bool food=false;
            if(b.Kind is "town_hall" or "restaurant")foreach(var kv in b.Stock)
                if(kv.Value>0 && ItemCatalog.IsFood(kv.Key)){food=true;break;}
            if(mask!=v.Mask||food!=v.Food)RefreshInterior(v,mask,food);
            float distance=new Vector2(origin.X+.30f-focus.X,origin.Z+.30f-focus.Z).Length();
            v.Cut.Advance(canvasZoom,distance,new(back.X,back.Z),(float)deltaSeconds,reducedMotion||v.New);v.New=false;
            foreach(var (group,node) in v.Moving){
                // Move visible geometry only, not the fixed shadow caster, original colliders or the actors.
                float open=group.IsRoof?v.Cut.RoofOpen:v.Cut.Open(group.Face!.Value);
                if(open==1){if(node.Visible)node.Visible=false;continue;}
                float keep=1-open;var scale=group.IsRoof?new Vector3(keep,1,1):new Vector3(1,keep,1);
                var offset=group.IsRoof?new Vector3(.3f*open,0,0):
                    new Vector3(0,Registry.Local(0,ShellV1.Sill,0).Y*open,0);
                if(node.Scale!=scale)node.Scale=scale;if(node.Position!=offset)node.Position=offset;
                if(!node.Visible)node.Visible=true;
            }
        }
        retired.Clear();foreach(var id in live.Keys)if(!seen.Contains(id))retired.Add(id);
        foreach(var id in retired){live[id].Node.Free();live.Remove(id);}
    }

    // Actual visible triangles only. A room AABB cannot make a window or an open door opaque.
    // Called on pick probes, not every world tick; cached BVHs share lifetime and mesh bound with the view.
    internal void TraceBuildingOcclusion(Vector3 rayOrigin,Vector3 rayDirection,ref float nearestDistance)
    {
        if(disposed||nearestDistance<=0||float.IsNaN(nearestDistance)||!rayOrigin.IsFinite()||!rayDirection.IsFinite()||rayDirection.LengthSquared()<1e-10f)return;
        var unit=rayDirection.Normalized();
        foreach(var room in live.Values){
            var origin=room.Node.Position;
            float limit=Math.Min(nearestDistance,rayOrigin.DistanceTo(origin)+2);
            var end=rayOrigin+unit*limit;
            if(!roomEnvelope.IntersectsSegment(rayOrigin-origin,end-origin))continue;
            foreach(var node in room.VisibleGeometry){
                if(!node.Visible)continue;
                var mesh=node.Mesh;var frame=node.GlobalTransform;var inv=frame.AffineInverse();
                var a=inv*rayOrigin;var b=inv*end;
                if(!mesh.GetAabb().IntersectsSegment(a,b))continue;
                if(!hitMeshes.TryGetValue(mesh,out var triangles)){
                    triangles=mesh.GenerateTriangleMesh()??throw new InvalidDataException("Room has no pick triangles");
                    hitMeshes.Add(mesh,triangles);
                }
                using var hit=triangles.IntersectSegment(a,b);
                if(!hit.TryGetValue("position",out var position))continue;
                float distance=unit.Dot(frame*position.AsVector3()-rayOrigin);
                if(distance>=0&&distance<nearestDistance){nearestDistance=distance;end=rayOrigin+unit*distance;}
            }
        }
    }

    // Stable physical pane, independent of decorative near-wall cut. Full mullion/frames excluded.
    // Origin is the exterior face; halfSize.X is horizontal along the facade and Y is vertical.
    internal bool TryWindowPane(Guid buildingId,ShellFace face,int paneIndex,out Vector3 centre,
        out Vector3 outward,out Vector2 halfSize)
    {
        centre=default;outward=default;halfSize=default;
        if(paneIndex is not (0 or 1)||!live.TryGetValue(buildingId,out var room))return false;
        foreach(var a in CandidateActive?ShellV2.Openings(room.State.Kind):ShellV1.Openings){
            if(a.Face!=face||a.Kind!="window")continue;
            float mid=a.Along+a.Width*.5f;
            float halfPost=CandidateActive?ShellV2.Mullion*.5f:.55f;
            float from=paneIndex==0?a.Along:mid+halfPost,to=paneIndex==0?mid-halfPost:a.Along+a.Width;
            float along=(from+to)*.5f,y=(a.Bottom+a.Top)*.5f;
            var p=face switch{ShellFace.North=>Registry.Local(along,y,0),ShellFace.West=>Registry.Local(0,y,along),
                ShellFace.East=>Registry.Local(60,y,along),_=>Registry.Local(along,y,60)};
            centre=room.Node.Position+Hd2dBuildingMeshes.V(p);
            outward=face switch{ShellFace.North=>Vector3.Forward,ShellFace.West=>Vector3.Left,ShellFace.East=>Vector3.Right,_=>Vector3.Back};
            halfSize=new((to-from)*.005f,Registry.Local(0,(a.Top-a.Bottom)*.5f,0).Y);
            return true;
        }
        return false;
    }

    internal bool TryWindowRevealDepth(Guid buildingId,out float metres)
    {
        metres=0;if(!live.ContainsKey(buildingId))return false;
        metres=CandidateActive?ShellV2.Skin*.01f:.02f;
        return true;
    }

    internal bool TrySleepAnchor(Guid buildingId,Guid actorId,out N2 ground,out float risePixels)
    {
        ground=default;risePixels=0;
        if(!live.TryGetValue(buildingId,out var room)||actorId==Guid.Empty)return false;
        var b=room.State;
        int i=b.Kind=="house"&&b.ResidentId==actorId?0:Array.IndexOf(b.SleepingSlots,actorId);
        if(!ShellV1.TryBed(b.Kind,i,b.Position,out ground,out risePixels))return false;
        risePixels+=FloorClearance*100*(float)Registry.H;
        return true;
    }

    internal void ReleaseAfterOwnerExit(){if(disposed)return;disposed=true;live.Clear();foreach(var tree in hitMeshes.Values)tree.Dispose();hitMeshes.Clear();meshes.Dispose();foreach(var m in accents.Values)m.Dispose();accents.Clear();shellSpecs.Clear();}
    public void Dispose()
    {
        if(disposed)return;
        foreach(var v in live.Values)if(GodotObject.IsInstanceValid(v.Node))v.Node.Free();
        ReleaseAfterOwnerExit();
    }
}
