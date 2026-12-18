using Godot;
using Fronglet.Props;
using Fronglet.Props.Catalogue;
using Fronglet.Props.BuildingShells;
using Fronglet.Props.RoomsV2;
using N3=System.Numerics.Vector3;

namespace Fronglet.World;

internal sealed class Hd2dBuildingMeshes : IDisposable
{
    readonly Dictionary<(string Kind,string Role),ArrayMesh> shell=[];
    readonly Dictionary<(string Id,string Name,int Variant),ArrayMesh> interior=[];
    readonly Dictionary<string,StandardMaterial3D> paints=new(StringComparer.Ordinal);
    readonly StandardMaterial3D shellPaint=new(){VertexColorUseAsAlbedo=true,VertexColorIsSrgb=true,Roughness=.93f};
    internal int MeshCount=>shell.Count+interior.Count;
    internal static Vector3 V(N3 p)=>new(p.X,p.Y,p.Z);

    internal ArrayMesh Shell(string kind,ShellGroup group)
    {
        if(shell.TryGetValue((kind,group.Role),out var ready))return ready;
        if(shell.Count>=64)throw new InvalidOperationException("shell kit budget");
        using var tool=new SurfaceTool(); tool.Begin(Mesh.PrimitiveType.Triangles);tool.SetMaterial(shellPaint);
        foreach(var b in group.Solids)
        {
            float x=b.X,xx=x+b.Width,z=b.Z,zz=z+b.Depth;
            static Vector3 P(float x,float y,float z)=>V(Registry.Local(x,y,z));
            var points=new[]{P(x,b.BottomL,z),P(xx,b.BottomR,z),P(xx,b.BottomR,zz),P(x,b.BottomL,zz),
                             P(x,b.TopL,z),P(xx,b.TopR,z),P(xx,b.TopR,zz),P(x,b.TopL,zz)};
            var centre=(points[0]+points[1]+points[2]+points[3]+points[4]+points[5]+points[6]+points[7])/8;
            var color=new Color(b.Paint);
            void Tri(int ia,int ib,int ic){
                var a=points[ia];var bb=points[ib];var c=points[ic];var n=(bb-a).Cross(c-a);
                if(n.LengthSquared()<1e-16f)return;
                if(n.Dot((a+bb+c)/3-centre)<0){(bb,c)=(c,bb);n=-n;}
                var normal=n.Normalized();
                void Vertex(Vector3 v){tool.SetColor(color);tool.SetNormal(normal);tool.AddVertex(v);}
                Vertex(a);Vertex(c);Vertex(bb); // Godot clockwise face, normal points out
            }
            void Quad(int a,int c,int d,int e){Tri(a,c,d);Tri(a,d,e);}
            Quad(0,1,2,3);Quad(4,5,6,7);Quad(0,4,5,1);Quad(1,5,6,2);Quad(2,6,7,3);Quad(3,7,4,0);
        }
        var result=tool.Commit();shell[(kind,group.Role)]=result;return result;
    }

    internal ArrayMesh Worked(string kind,string partName,Piece? piece,int variant)
    {
        string key="worked."+partName+"."+variant;
        if(shell.TryGetValue((kind,key),out var cached))return cached;
        var source=piece==null?WorkedRoom.Floor(kind):WorkedRoom.PieceMesh(kind,piece,variant==1);
        return Shell(kind,source with{Role=key});
    }

    internal ArrayMesh Interior(string kind,Part part,int variant)
    {
        var key=(kind,part.Name,variant);
        if(interior.TryGetValue(key,out var ready))return ready;
        if(interior.Count>=64)throw new InvalidOperationException("interior kit budget");
        var mesh=new ArrayMesh();
        try{
            foreach(var s in part.Surfaces){
                var m=part.Materials[s.Material];string pk=Codec.PaintKey(m);
                if(!paints.TryGetValue(pk,out var paint)){
                    if(paints.Count>=48)throw new InvalidOperationException("interior paint budget");
                    paints[pk]=paint=new StandardMaterial3D{AlbedoColor=new Color(m.Color),Roughness=m.RoughnessPermille/1000f};
                }
                using var t=new SurfaceTool();t.Begin(Mesh.PrimitiveType.Triangles);t.SetMaterial(paint);
                for(int i=0;i<s.Positions.Length;i++){t.SetNormal(V(s.Normals[i]));t.AddVertex(V(s.Positions[i]));}
                for(int i=0;i<s.Indices.Length;i+=3){t.AddIndex(s.Indices[i]);t.AddIndex(s.Indices[i+2]);t.AddIndex(s.Indices[i+1]);}
                t.Commit(mesh);
            }
            interior[key]=mesh;return mesh;
        }catch{mesh.Dispose();throw;}
    }

    public void Dispose()
    {
        foreach(var m in shell.Values)m.Dispose();
        foreach(var m in interior.Values)m.Dispose();
        foreach(var m in paints.Values)m.Dispose();
        shellPaint.Dispose();shell.Clear();interior.Clear();paints.Clear();
    }
}
