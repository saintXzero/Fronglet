using Godot;
using Fronglet.Simulation;
using NVector=System.Numerics.Vector2;

namespace Fronglet.World;

// Chunk-scoped opaque 3D surfaces. Exact Core plots and clipped water polygons;
// no new physics/colliders. Tiny visual lift avoids coplanar water z-fighting.
internal sealed class Hd2dWorldTerrain : IDisposable
{
    private sealed record ChunkMesh(MeshInstance3D Node, ArrayMesh Mesh, int Revision);
    private readonly Node3D root;
    private readonly Dictionary<ChunkCoordinate,ChunkMesh> chunks=[];
    private readonly StandardMaterial3D surface=new()
    {
        VertexColorUseAsAlbedo=true, Roughness=.95f, CullMode=BaseMaterial3D.CullModeEnum.Disabled
    };
    private long revision=-1;
    private int count=-1,algorithm;
    internal int Count=>chunks.Count;
    internal int Builds {get;private set;}
    internal Hd2dWorldTerrain(Node3D root)=>this.root=root;

    private static float Noise(int seed,float x,float z,int scale)
    {
        float gx=x/scale,gz=z/scale;int ix=(int)MathF.Floor(gx),iz=(int)MathF.Floor(gz);
        float a=gx-ix,b=gz-iz;a=a*a*(3-2*a);b=b*b*(3-2*b);
        float V(int i,int j)=>(PlotTerrain.Hash(seed,i,j)%1000)/999f;
        return Mathf.Lerp(Mathf.Lerp(V(ix,iz),V(ix+1,iz),a),Mathf.Lerp(V(ix,iz+1),V(ix+1,iz+1),a),b);
    }
    private static Color Grass(int seed,NVector p)
    {
        float x=p.X/20,z=p.Y/20;
        var c=new Color("#577b47").Lerp(new Color("#91ac61"),Noise(seed,x,z,11)*.5f+Noise(seed+19,x,z,4)*.3f+Noise(seed+613,x,z,25)*.2f);
        return c;
    }
    private static Color Water(NVector p)=>new Color("#346b79").Lerp(new Color("#639fa0"),Noise(91,p.X/20,p.Y/20,8));

    private ArrayMesh Build(SimulationWorld world, ChunkCoordinate chunk)
    {
        using var builder=new SurfaceTool();
        builder.Begin(Mesh.PrimitiveType.Triangles);
        int vertices=0;
        void Vertex(NVector p,float y,Color color,Vector3 normal)
        {builder.SetColor(color);builder.SetNormal(normal);builder.AddVertex(new(p.X*.01f,y,p.Y*.01f));vertices++;}
        void Polygon(NVector[] p,float y,Func<NVector,Color> paint)
        {
            for(int i=1;i<p.Length-1;i++)
            {Vertex(p[0],y,paint(p[0]),Vector3.Up);Vertex(p[i],y,paint(p[i]),Vector3.Up);Vertex(p[i+1],y,paint(p[i+1]),Vector3.Up);}
        }
        void Edge(NVector a,NVector b,Vector3 normal)
        {
            Color upper=new("#81684b"),bottom=new("#4a5240");
            Vertex(a,0,upper,normal);Vertex(b,0,upper,normal);Vertex(b,-.21f,bottom,normal);
            Vertex(a,0,upper,normal);Vertex(b,-.21f,bottom,normal);Vertex(a,-.21f,bottom,normal);
        }
        int columns=SimulationWorld.ChunkWidth/PlotTerrain.Size,rows=SimulationWorld.ChunkHeight/PlotTerrain.Size;
        for(int z=chunk.Y*rows;z<(chunk.Y+1)*rows;z++)for(int x=chunk.X*columns;x<(chunk.X+1)*columns;x++)
        {
            if(!world.Terrain.Plots.Contains(new(x,z)))continue;
            NVector a=new(x*20,z*20),b=a+new NVector(20,0),c=a+new NVector(20,20),d=a+new NVector(0,20);
            Polygon([a,b,c,d],0,p=>Grass(world.Settings.Seed,p));
            foreach(var water in world.Terrain.WaterPolygons(new(x,z))) Polygon(water,.001f,Water);
            if(!world.Terrain.Plots.Contains(new(x+1,z)))Edge(b,c,Vector3.Right);
            if(!world.Terrain.Plots.Contains(new(x,z+1)))Edge(c,d,Vector3.Back);
            if(!world.Terrain.Plots.Contains(new(x-1,z)))Edge(d,a,Vector3.Left);
            if(!world.Terrain.Plots.Contains(new(x,z-1)))Edge(a,b,Vector3.Forward);
        }
        if(vertices==0)return new ArrayMesh();
        return builder.Commit();
    }

    internal void Sync(SimulationWorld world)
    {
        var terrain=world.Terrain;
        if(revision==terrain.Revision&&count==terrain.Plots.Count&&algorithm==terrain.AlgorithmVersion)return;
        bool all=algorithm!=terrain.AlgorithmVersion || (count!=terrain.Plots.Count &&
            world.Chunks.All(c=>chunks.TryGetValue(c,out var m)&&m.Revision==terrain.ChunkRevisions.GetValueOrDefault(c)));
        // A neighbour's expansion also changes its former boundary's visual vertical edge.
        var dirty=world.Chunks.Where(c=>all||!chunks.TryGetValue(c,out var m)||m.Revision!=terrain.ChunkRevisions.GetValueOrDefault(c)).ToHashSet();
        foreach(var c in dirty.ToArray())foreach(var n in new[]{new ChunkCoordinate(c.X+1,c.Y),new(c.X-1,c.Y),new(c.X,c.Y+1),new(c.X,c.Y-1)})
            if(world.Chunks.Contains(n))dirty.Add(n);
        foreach(var c in chunks.Keys.Where(c=>!world.Chunks.Contains(c)).ToArray())Retire(c);
        foreach(var c in dirty)
        {
            Retire(c);
            var mesh=Build(world,c);var node=new MeshInstance3D{Mesh=mesh,MaterialOverride=surface,
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
            root.AddChild(node);chunks.Add(c,new(node,mesh,terrain.ChunkRevisions.GetValueOrDefault(c)));Builds++;
        }
        revision=terrain.Revision;count=terrain.Plots.Count;algorithm=terrain.AlgorithmVersion;
    }
    private void Retire(ChunkCoordinate id)
    {if(chunks.Remove(id,out var old)){if(GodotObject.IsInstanceValid(old.Node))old.Node.Free();old.Mesh.Dispose();}}
    internal void ReleaseAfterOwnerExit(){foreach(var c in chunks.Values)c.Mesh.Dispose();chunks.Clear();surface.Dispose();}
    public void Dispose(){foreach(var id in chunks.Keys.ToArray())Retire(id);surface.Dispose();}
}
