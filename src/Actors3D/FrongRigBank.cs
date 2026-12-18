using Godot;
using N=System.Numerics;

namespace Fronglet.Actors3D;

/// <summary>One opaque vertex-colour material per scene; share the same immutable posed assets across actors.</summary>
public sealed class FrongRigBank : IDisposable
{
    public const string Revision=RigIdentity.Revision;
    public static uint CosmeticSeed(Guid id)=>RigIdentity.CosmeticSeed(id);
    private readonly Dictionary<(string,int),FrongSculpt> recipes=[];
    private readonly Dictionary<(string,int,Joint),ArrayMesh> assets=[];
    private StandardMaterial3D? surface;
    private bool closed;
    public int MeshCount=>assets.Count;
    public int MaterialCount=>surface==null?0:1;
    public FrongRigInstance Add(Node3D owner,Guid id,string species)
    {
        if(closed)throw new ObjectDisposedException(nameof(FrongRigBank));
        if(!GodotObject.IsInstanceValid(owner)||id==Guid.Empty)throw new ArgumentException("Valid owner and persistent actor identity required.");
        int variant=RigIdentity.Variant(id);
        if(!recipes.TryGetValue((species,variant),out var sculpt))
            recipes.Add((species,variant),sculpt=FrongSculpt.Make(species,variant));
        var meshes=new Mesh[sculpt.Parts.Length];
        for(int i=0;i<meshes.Length;i++){
            var part=sculpt.Parts[i];int shape=part.Joint switch{Joint.Head=>variant&1,Joint.EarL or Joint.EarR=>variant>>1,_=>0};
            var key=(species,shape,part.Joint);
            if(!assets.TryGetValue(key,out var mesh))assets.Add(key,mesh=Upload(sculpt,part));
            meshes[i]=mesh;
        }
        return new FrongRigInstance(owner,id,sculpt,meshes);
    }
    private ArrayMesh Upload(FrongSculpt sculpt,Section part)
    {
        surface??=new StandardMaterial3D{ResourceName="mossbud-opaque-faceted-v1",VertexColorUseAsAlbedo=true,
            VertexColorIsSrgb=true,Metallic=0,Roughness=1,CullMode=BaseMaterial3D.CullModeEnum.Back};
        int count=part.Faces.Length*3;
        var vertices=new Vector3[count];var normals=new Vector3[count];var colors=new Color[count];int i=0;
        foreach(var f in part.Faces){
            // Godot's front face is clockwise; canonical sculpt/OBJ/statistical geometry is right-handed CCW.
            uint ink=sculpt.Rgb[(int)f.Dye];var tint=new Color((ink>>16&255)/255f,(ink>>8&255)/255f,(ink&255)/255f);
            vertices[i]=G(f.A);vertices[i+1]=G(f.C);vertices[i+2]=G(f.B);
            normals[i]=normals[i+1]=normals[i+2]=G(f.Normal);colors[i]=colors[i+1]=colors[i+2]=tint;i+=3;
        }
        using var arrays=new Godot.Collections.Array();arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=vertices;arrays[(int)Mesh.ArrayType.Normal]=normals;arrays[(int)Mesh.ArrayType.Color]=colors;
        var mesh=new ArrayMesh{ResourceName=$"mossbud.{sculpt.Species}.{part.Joint}"};
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
        mesh.SurfaceSetMaterial(0,surface);return mesh;
    }
    internal static Vector3 G(N.Vector3 v)=>new(v.X,v.Y,v.Z);
    internal static Transform3D Transform(N.Matrix4x4 m)=>new(new Basis(new(m.M11,m.M12,m.M13),
        new(m.M21,m.M22,m.M23),new(m.M31,m.M32,m.M33)),new(m.M41,m.M42,m.M43));
    public void ReleaseAfterOwnerExit()=>Dispose();
    public void Dispose()
    {
        if(closed)return;closed=true;foreach(var m in assets.Values)m.Dispose();
        assets.Clear();recipes.Clear();surface?.Dispose();surface=null;
    }
}

/// <summary>Rigid pose transforms and visibility only; no new mesh, texture, collider, or material on animation ticks.</summary>
public sealed class FrongRigInstance : IDisposable
{
    public Node3D Root {get;}
    public int Variant=>sculpt.Variant;
    public IReadOnlyList<MeshInstance3D> Parts {get;}
    private readonly MeshInstance3D[] nodes;
    private readonly FrongSculpt sculpt;
    private readonly RigState pose;
    private bool disposed;
    private bool boundsDirty;
    private Aabb bounds;
    internal FrongRigInstance(Node3D owner,Guid id,FrongSculpt shape,Mesh[] meshes)
    {
        sculpt=shape;pose=new(shape);
        Root=new Node3D{Name="Rig_"+id.ToString("N")};owner.AddChild(Root);
        nodes=new MeshInstance3D[meshes.Length];Parts=Array.AsReadOnly(nodes);
        for(int i=0;i<nodes.Length;i++){
            nodes[i]=new MeshInstance3D{Name=shape.Parts[i].Joint.ToString(),Mesh=meshes[i],CastShadow=GeometryInstance3D.ShadowCastingSetting.On};
            Root.AddChild(nodes[i]);
        }
        Show(new(FrongPoseMode.Idle,0,0));
    }
    public void Show(FrongRigPose input)
    {
        if(disposed)throw new ObjectDisposedException(nameof(FrongRigInstance));
        if(!pose.Update(input))return;
        for(int i=0;i<nodes.Length;i++){
            var t=FrongRigBank.Transform(pose.Matrices[i]);
            if(nodes[i].Transform!=t)nodes[i].Transform=t;
            if(nodes[i].Visible!=pose.Visible[i])nodes[i].Visible=pose.Visible[i];
        }
        boundsDirty=true;
    }
    public Aabb LocalBounds
    {
        get{if(boundsDirty){var (a,b)=pose.Extents(N.Matrix4x4.Identity); bounds=new(FrongRigBank.G(a),FrongRigBank.G(b-a));boundsDirty=false;}return bounds;}
    }
    public Vector3 Anchor(string name)=>Root.GlobalTransform*FrongRigBank.G(pose.Socket(name));
    private static N.Vector3 N3(Vector3 v)=>new(v.X,v.Y,v.Z);
    private static bool Slab(N.Vector3 p,N.Vector3 d,N.Vector3 min,N.Vector3 max,float limit)
    {
        float near=0,far=limit;
        for(int i=0;i<3;i++){float k=d[i];
            if(MathF.Abs(k)<1e-8f){if(p[i]<min[i]||p[i]>max[i])return false;continue;}
            float a=(min[i]-p[i])/k,b=(max[i]-p[i])/k;if(a>b)(a,b)=(b,a);
            near=Math.Max(near,a);far=Math.Min(far,b);if(far<near)return false;
        }
        return true;
    }
    /// <summary>World ray against only currently visible deformed rigid facets; reports physical nearest surface, not a 2D bound.</summary>
    public bool TryPick(Vector3 worldRayOrigin,Vector3 unitWorldRayDirection,out Vector3 hit)
    {
        hit=default;if(disposed||!Root.IsVisibleInTree()||!worldRayOrigin.IsFinite()||!unitWorldRayDirection.IsFinite()||unitWorldRayDirection.LengthSquared()<1e-9f)return false;
        float best=float.PositiveInfinity;var rootInv=Root.GlobalTransform.AffineInverse();
        var orig=rootInv*worldRayOrigin;var dir=rootInv.Basis*unitWorldRayDirection;
        var bb=LocalBounds;
        if(!Slab(N3(orig),N3(dir),N3(bb.Position),N3(bb.End),best))return false;
        for(int i=0;i<nodes.Length;i++){
            if(!pose.Visible[i])continue;
            var section=sculpt.Parts[i];var inv=nodes[i].Transform.AffineInverse();
            var o=N3(inv*orig);var d=N3(inv.Basis*dir);
            if(!Slab(o,d,section.Min,section.Max,best))continue;
            foreach(var tri in section.Faces){
                var edge=tri.B-tri.A;var e2=tri.C-tri.A;var cross=N.Vector3.Cross(d,e2);float det=N.Vector3.Dot(edge,cross);
                if(det<1e-10f)continue; // front faces only, like the opaque material
                var delta=o-tri.A;float u=N.Vector3.Dot(delta,cross)/det;
                if(u<0||u>1)continue;var q=N.Vector3.Cross(delta,edge);float v=N.Vector3.Dot(d,q)/det;
                if(v<0||v+u>1)continue;float t=N.Vector3.Dot(e2,q)/det;if(t>=0&&t<best)best=t;
            }
        }
        if(!float.IsFinite(best))return false;hit=worldRayOrigin+unitWorldRayDirection*best;return true;
    }
    public void ReleaseAfterOwnerExit(){disposed=true;}
    public void Dispose()
    {
        if(disposed)return;disposed=true;if(GodotObject.IsInstanceValid(Root))Root.Free();
    }
}
