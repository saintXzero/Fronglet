using Godot;

namespace Fronglet.World;

// Only structural optics. These are the *actual* bounded room meshes the presenter already casts,
// including ShadowsOnly immutable geometry. An occluded/slightly uncertain pane loses the optional
// stylized accent; ordinary physical sunlight still comes from the same GPU shadow map.
internal sealed class Hd2dWorldEffectsOcclusion : IDisposable
{
    internal const string Marker="fronglet_physical_light_root";
    private const int RoomLimit=128,CasterLimit=192,MeshLimit=512,CacheLimit=128*8;
    private readonly Node3D root;
    private readonly Dictionary<Guid,Group> rooms=[];
    private readonly Dictionary<Mesh,TriangleMesh?> trees=[];
    private readonly Dictionary<(Guid,int,int),Memo> memo=[];
    private readonly record struct Memo(long Version,Vector3 From,Vector3 Side,Vector3 Height,Vector3 Direction,bool Clear);
    private long version;private bool overflow,disposed;
    private sealed class Caster(MeshInstance3D n)
    {
        internal readonly MeshInstance3D Node=n;
        internal Mesh? Shape;
        internal bool Active;
        internal Aabb WorldBox,LocalBox;
        internal Transform3D Frame,Inverse;
    }
    private sealed class Group
    {
        internal readonly Guid Id;internal readonly Node3D Root;internal Aabb Bounds;
        internal readonly List<Caster> Solids=[];
        private readonly Hd2dWorldEffectsOcclusion owner;private bool rebuild=true;
        internal Group(Hd2dWorldEffectsOcclusion owner,Guid id,Node3D root){
            this.owner=owner;Id=id;Root=root;
            root.ChildEnteredTree+=Enter;root.ChildExitingTree+=Exit;
            foreach(var n in root.GetChildren())Enter(n);
        }
        void Enter(Node n){
            if(n is not MeshInstance3D s||s.CastShadow==GeometryInstance3D.ShadowCastingSetting.Off)return;
            if(Solids.Count>=CasterLimit){owner.overflow=true;return;}
            Solids.Add(new(s));rebuild=true;owner.version++;
        }
        void Exit(Node n){for(int i=0;i<Solids.Count;i++)if(ReferenceEquals(Solids[i].Node,n)){Solids.RemoveAt(i);rebuild=true;owner.version++;break;}}
        internal void Refresh(){
            foreach(var c in Solids){
                var mesh=c.Node.Mesh;bool active=mesh!=null&&c.Node.IsVisibleInTree()&&c.Node.CastShadow!=GeometryInstance3D.ShadowCastingSetting.Off;
                if(!active){if(c.Active){c.Active=false;rebuild=true;}continue;}
                var tf=c.Node.GlobalTransform;if(c.Active&&ReferenceEquals(c.Shape,mesh)&&c.Frame.Equals(tf))continue;
                c.Active=true;c.Shape=mesh;c.Frame=tf;c.LocalBox=mesh!.GetAabb();c.WorldBox=tf*c.LocalBox;
                if(!tf.IsFinite()||MathF.Abs(tf.Basis.Determinant())<1e-12f){owner.overflow=true;continue;}
                c.Inverse=tf.AffineInverse();rebuild=true;
            }
            if(!rebuild)return;
            int count=0;Aabb b=default;
            foreach(var c in Solids)if(c.Active)b=count++==0?c.WorldBox:b.Merge(c.WorldBox);
            Bounds=b;rebuild=false;owner.version++;
        }
        internal void Disconnect(){if(!GodotObject.IsInstanceValid(Root))return;Root.ChildEnteredTree-=Enter;Root.ChildExitingTree-=Exit;}
    }
    internal Hd2dWorldEffectsOcclusion(Node3D root)
    {
        this.root=root;root.ChildEnteredTree+=Enter;root.ChildExitingTree+=Exit;
        foreach(var n in root.GetChildren())Enter(n);
    }
    private void Enter(Node n)
    {
        if(n is not Node3D node||!node.HasMeta(Marker))return;
        if(!Guid.TryParseExact(node.GetMeta(Marker).AsString(),"N",out var id)||id==Guid.Empty||rooms.Count>=RoomLimit||rooms.ContainsKey(id)){
            overflow=true;return;
        }
        rooms.Add(id,new(this,id,node));version++;
    }
    private void Exit(Node n)
    {
        if(n is not Node3D node||!node.HasMeta(Marker))return;
        if(Guid.TryParseExact(node.GetMeta(Marker).AsString(),"N",out var id)&&rooms.Remove(id,out var g)){g.Disconnect();version++;}
    }
    // Refresh actual moved/removed/changed furniture or seals once, then cache all eyelets
    // for unchanged transforms/variants and light direction. No tree lookup in a hot static frame.
    internal void Refresh(){foreach(var g in rooms.Values)g.Refresh();}
    internal bool Clear(Guid id,int face,int slot,Hd2dApertureLight beam,Vector3 towardSun)
    {
        if(overflow||!rooms.TryGetValue(id,out var own)||own.Solids.Count==0)return false;
        static Vector3 G(System.Numerics.Vector3 v)=>new(v.X,v.Y,v.Z);
        var from=G(beam.Start)-towardSun*.0006f;var side=G(beam.Across)*.82f;
        var height=Vector3.Up*(beam.HalfHeight*.82f);var k=(id,face,slot);
        if(memo.TryGetValue(k,out var old)&&old.Version==version&&old.From.Equals(from)&&old.Side.Equals(side)&&old.Height.Equals(height)&&old.Direction.Equals(towardSun))return old.Clear;
        // The beam's five points must get out of the selected real shell and above all supported
        // physical room heights. Existing fixed sun is sufficiently steep; grazing rays fail closed.
        if(towardSun.Y<.10f)return false;
        float reach=(.75f-from.Y)/towardSun.Y;
        if(reach<=0||reach>8)return false;
        bool clear=true;
        for(int i=0;i<5&&clear;i++){
            var a=i==0?from:from+((i&1)==0?-side:side)+(i<=2?-height:height);
            var b=a+towardSun*reach;
            foreach(var g in rooms.Values){
                if(!g.Bounds.IntersectsSegment(a,b))continue;
                foreach(var c in g.Solids){
                    if(!c.Active||!c.WorldBox.IntersectsSegment(a,b))continue;
                    var la=c.Inverse*a;var lb=c.Inverse*b;if(!c.LocalBox.IntersectsSegment(la,lb))continue;
                    // Solid boxes have exact local slabs. Other originals are individually triangle-tested
                    // so the bounding box of a perforated wall or pitched roof does not plug its own hole.
                    if(c.Shape is BoxMesh||c.Shape==null){clear=false;break;}
                    if(!trees.TryGetValue(c.Shape,out var tree)){
                        if(trees.Count>=MeshLimit){clear=false;break;}
                        tree=c.Shape.GenerateTriangleMesh();trees.Add(c.Shape,tree);
                    }
                    if(tree==null){clear=false;break;}
                    using var hit=tree.IntersectSegment(la,lb);
                    if(hit.Count!=0){clear=false;break;}
                }
                if(!clear)break;
            }
        }
        if(memo.Count>=CacheLimit&&!memo.ContainsKey(k))memo.Clear();
        memo[k]=new(version,from,side,height,towardSun,clear);return clear;
    }
    public void Dispose(){
        if(disposed)return;disposed=true;
        if(GodotObject.IsInstanceValid(root)){root.ChildEnteredTree-=Enter;root.ChildExitingTree-=Exit;}
        foreach(var g in rooms.Values)g.Disconnect();rooms.Clear();
        foreach(var t in trees.Values)t?.Dispose();trees.Clear();memo.Clear();
    }
}
