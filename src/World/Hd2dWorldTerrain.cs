using Godot;
using Fronglet.Simulation;
using NVector=System.Numerics.Vector2;

namespace Fronglet.World;

// Chunk-scoped opaque 3D surfaces. Exact Core plots and clipped water polygons;
// no new physics/colliders. Tiny visual lift avoids coplanar water z-fighting.
internal sealed class Hd2dWorldTerrain : IDisposable
{
    private sealed record ChunkMesh(MeshInstance3D Node, ArrayMesh Mesh, int Revision,int Vertices);
    private readonly Node3D root;
    private readonly Dictionary<ChunkCoordinate,ChunkMesh> chunks=[];
    private readonly StandardMaterial3D surface=new()
    {
        VertexColorUseAsAlbedo=true, Roughness=.95f, CullMode=BaseMaterial3D.CullModeEnum.Disabled
    };
    private static readonly Color MeadowLow=new("#577b47"),MeadowHigh=new("#91ac61"),
        WaterLow=new("#346b79"),WaterHigh=new("#639fa0"),LoamGrass=new("#a4a873"),DampGrass=new("#9b9b72"),
        DeepLow=new("#3d707a"),DeepHigh=new("#497d84"),Shallow=new("#829e91");
    private long revision=-1;
    private int count=-1,algorithm;
    private bool requestedEnhanced,builtEnhanced;
    internal bool Enhanced=>requestedEnhanced;
    internal void SetEnhanced(bool enabled)=>requestedEnhanced=enabled;
    internal int VertexCount{get;private set;}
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
        var c=MeadowLow.Lerp(MeadowHigh,Noise(seed,x,z,11)*.5f+Noise(seed+19,x,z,4)*.3f+Noise(seed+613,x,z,25)*.2f);
        return c;
    }
    private static Color Water(NVector p)=>WaterLow.Lerp(WaterHigh,Noise(91,p.X/20,p.Y/20,8));

    private ArrayMesh Build(SimulationWorld world, ChunkCoordinate chunk,out int vertexCount)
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
        // Used only while rebuilding a dirty chunk. Adjacent chunks sample the same coordinate
        // and actual clipped shoreline, so tessellation and draw order cannot make a tile border.
        Dictionary<NVector,float>? shore=requestedEnhanced?new():null;
        float Shore(NVector p)
        {
            if(shore!.TryGetValue(p,out float t))return t;
            return shore[p]=Hd2dWorldLightingRules.Shore(world.Terrain,p);
        }
        Color EnhancedGrass(NVector p)
        {
            var meadow=Grass(world.Settings.Seed,p);
            // Broad dry-grass clearings, sampled in absolute plot coordinates (no per-cell hash flecks).
            float broad=Noise(world.Settings.Seed+173,p.X/20,p.Y/20,15);
            meadow=meadow.Lerp(LoamGrass,.38f*Mathf.SmoothStep(.29f,.77f,broad));
            return meadow.Lerp(DampGrass,.62f*Shore(p));
        }
        Color EnhancedWater(NVector p)
        {
            var deep=DeepLow.Lerp(DeepHigh,
                Noise(world.Settings.Seed+117,p.X/20,p.Y/20,9));
            return deep.Lerp(Shallow,Shore(p)*.89f);
        }
        void Fan(NVector[] points,float y,Func<NVector,Color> paint)
        {
            // Centre and true edge midpoints form a modest world-space gradient mesh. Shared edges
            // use identical physical midpoints; no screen-space ripple or tile-relative noise.
            NVector center=default;foreach(var p in points)center+=p;center/=points.Length;
            Color cc=paint(center);
            for(int i=0;i<points.Length;i++){
                NVector a=points[i],b=points[(i+1)%points.Length],m=(a+b)*.5f;
                if(a==b)continue;
                if(Shore(a)<=0&&Shore(b)<=0&&Shore(m)<=0){
                    Vertex(center,y,cc,Vector3.Up);Vertex(a,y,paint(a),Vector3.Up);Vertex(b,y,paint(b),Vector3.Up);continue;
                }
                var mc=paint(m);Vertex(center,y,cc,Vector3.Up);Vertex(a,y,paint(a),Vector3.Up);Vertex(m,y,mc,Vector3.Up);
                Vertex(center,y,cc,Vector3.Up);Vertex(m,y,mc,Vector3.Up);Vertex(b,y,paint(b),Vector3.Up);
            }
        }
        void Edge(NVector a,NVector b,Vector3 normal)
        {
            Color upper=new("#81684b"),bottom=new("#4a5240");
            if(requestedEnhanced){
                // Small turf cap + exposed loam. Geometry is vertical and entirely below the physical plot.
                Color cap=new("#83915e"),loam=new("#8a7554");
                Vertex(a,0,cap,normal);Vertex(b,0,cap,normal);Vertex(b,-.03f,loam,normal);
                Vertex(a,0,cap,normal);Vertex(b,-.03f,loam,normal);Vertex(a,-.03f,loam,normal);
                Vertex(a,-.03f,loam,normal);Vertex(b,-.03f,loam,normal);Vertex(b,-.21f,bottom,normal);
                Vertex(a,-.03f,loam,normal);Vertex(b,-.21f,bottom,normal);Vertex(a,-.21f,bottom,normal);return;
            }
            Vertex(a,0,upper,normal);Vertex(b,0,upper,normal);Vertex(b,-.21f,bottom,normal);
            Vertex(a,0,upper,normal);Vertex(b,-.21f,bottom,normal);Vertex(a,-.21f,bottom,normal);
        }
        int columns=SimulationWorld.ChunkWidth/PlotTerrain.Size,rows=SimulationWorld.ChunkHeight/PlotTerrain.Size;
        for(int z=chunk.Y*rows;z<(chunk.Y+1)*rows;z++)for(int x=chunk.X*columns;x<(chunk.X+1)*columns;x++)
        {
            if(!world.Terrain.Plots.Contains(new(x,z)))continue;
            NVector a=new(x*20,z*20),b=a+new NVector(20,0),c=a+new NVector(20,20),d=a+new NVector(0,20);
            var tile=new Plot(x,z);var waters=world.Terrain.WaterPolygons(tile);
            if(!requestedEnhanced)
            {
                Polygon([a,b,c,d],0,p=>Grass(world.Settings.Seed,p));
                foreach(var water in waters)Polygon(water,.001f,Water);
            }
            else
            {
                int mask=world.Terrain.WaterMask(tile);
                bool near=mask is >0 and <15||Shore(a)>0||Shore(b)>0||Shore(c)>0||Shore(d)>0||
                    Shore((a+b)*.5f)>0||Shore((b+c)*.5f)>0||Shore((c+d)*.5f)>0||Shore((d+a)*.5f)>0||Shore(tile.Center)>0;
                // Plain meadow and deep water keep the control's cheap geometry.
                if(near&&mask!=15)Fan([a,b,c,d],0,EnhancedGrass);else Polygon([a,b,c,d],0,EnhancedGrass);
                foreach(var water in waters){if(near)Fan(water,.001f,EnhancedWater);else Polygon(water,.001f,EnhancedWater);}
            }
            if(!world.Terrain.Plots.Contains(new(x+1,z)))Edge(b,c,Vector3.Right);
            if(!world.Terrain.Plots.Contains(new(x,z+1)))Edge(c,d,Vector3.Back);
            if(!world.Terrain.Plots.Contains(new(x-1,z)))Edge(d,a,Vector3.Left);
            if(!world.Terrain.Plots.Contains(new(x,z-1)))Edge(a,b,Vector3.Forward);
        }
        vertexCount=vertices;
        if(vertices==0)return new ArrayMesh();
        return builder.Commit();
    }

    internal void Sync(SimulationWorld world)
    {
        var terrain=world.Terrain;
        if(requestedEnhanced==builtEnhanced&&revision==terrain.Revision&&count==terrain.Plots.Count&&algorithm==terrain.AlgorithmVersion)return;
        bool all=requestedEnhanced!=builtEnhanced||algorithm!=terrain.AlgorithmVersion || (count!=terrain.Plots.Count &&
            world.Chunks.All(c=>chunks.TryGetValue(c,out var m)&&m.Revision==terrain.ChunkRevisions.GetValueOrDefault(c)));
        // A neighbour's expansion also changes its former boundary's visual vertical edge.
        var dirty=world.Chunks.Where(c=>all||!chunks.TryGetValue(c,out var m)||m.Revision!=terrain.ChunkRevisions.GetValueOrDefault(c)).ToHashSet();
        foreach(var c in dirty.ToArray())for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++){
            // A new coast in a diagonal chunk can shade the opposite corner (field width < one plot).
            if(!requestedEnhanced&&dx!=0&&dy!=0)continue;
            var n=new ChunkCoordinate(c.X+dx,c.Y+dy);
            if(world.Chunks.Contains(n))dirty.Add(n);
        }
        foreach(var c in chunks.Keys.Where(c=>!world.Chunks.Contains(c)).ToArray())Retire(c);
        foreach(var c in dirty)
        {
            Retire(c);
            var mesh=Build(world,c,out int vertices);var node=new MeshInstance3D{Mesh=mesh,MaterialOverride=surface,
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
            root.AddChild(node);chunks.Add(c,new(node,mesh,terrain.ChunkRevisions.GetValueOrDefault(c),vertices));VertexCount+=vertices;Builds++;
        }
        builtEnhanced=requestedEnhanced;revision=terrain.Revision;count=terrain.Plots.Count;algorithm=terrain.AlgorithmVersion;
    }
    private void Retire(ChunkCoordinate id)
    {if(chunks.Remove(id,out var old)){VertexCount-=old.Vertices;if(GodotObject.IsInstanceValid(old.Node))old.Node.Free();old.Mesh.Dispose();}}
    internal void ReleaseAfterOwnerExit(){foreach(var c in chunks.Values)c.Mesh.Dispose();chunks.Clear();VertexCount=0;surface.Dispose();}
    public void Dispose(){foreach(var id in chunks.Keys.ToArray())Retire(id);surface.Dispose();}
}
