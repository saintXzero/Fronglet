using Fronglet.Landscape;
using Fronglet.Simulation;
using Godot;
using N2=System.Numerics.Vector2;

namespace Fronglet.World;

/// <summary>One opt-in water skin from the exact convex wet faces that also constrain movement.
/// Geometry is not displaced; distance and exposure drive the appearance inside those faces only.</summary>
internal sealed class LandscapeWaterSurface : IDisposable
{
    internal static readonly bool Requested=OS.GetCmdlineUserArgs().Contains("--landscape-next");
    private readonly Node root;
    private readonly bool spatial;
    private readonly ShaderMaterial paint;
    private sealed record Piece(Node? Node,ArrayMesh? Mesh,long TerrainKey);
    private readonly Dictionary<ChunkCoordinate,Piece> pieces=[];
    private SimulationWorld? owner;
    private long revision=-1;
    private int plots=-1,algorithm;
    private double lastTime=double.NaN;
    private bool lastReduced;
    private static readonly StringName Clock=new("water_clock"),Wind=new("water_wind"),
        Strength=new("water_energy"),Seed=new("water_seed");
    internal int Builds{get;private set;}
    internal int DrawBatches=>pieces.Values.Count(p=>p.Node!=null);
    internal int WetVertices{get;private set;}
    internal LandscapeWaterSurface(Node root,bool spatial)
    {
        this.root=root;this.spatial=spatial;
        var shader=GD.Load<Shader>("res://assets/landscape/water/bank_"+(spatial?"spatial":"canvas")+".gdshader")
            ??throw new InvalidDataException("Missing landscape water material");
        paint=new(){Shader=shader};
    }
    private static float Unit(float low,float high,float x){float u=Math.Clamp((x-low)/(high-low),0,1);return u*u*(3-2*u);}
    internal static Vector2 SurfaceField(PlotTerrain terrain,N2 p)
    {
        var s=terrain.SampleShore(p);
        // Missing shore in the 60-unit disk while actually on an interior wet
        // vertex means this is open water, not that every small stream has fetch.
        float depth=Math.Clamp(-s.SignedDistance,0,60);
        float exposure=s.HasShore?Unit(68,115,s.Fetch):(depth>59?1:0);
        return new(depth,exposure);
    }
    internal static double Phase(double seconds,bool reduced)=>
        (reduced?0:(seconds%48+48)%48)*Math.Tau/48.0;
    private long Key(SimulationWorld w,ChunkCoordinate c)
    {
        // A changed adjacent chunk can open or obstruct offshore fetch rays.
        // Bounds: search + ray length < the shorter chunk dimension (380 units).
        unchecked{long h=17;
            for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++){
                ChunkCoordinate n=new(c.X+i,c.Y+j);
                h=h*31+(w.Chunks.Contains(n)?1+w.Terrain.ChunkRevisions.GetValueOrDefault(n):0);
            }return h;
        }
    }
    internal void Sync(SimulationWorld w,bool reduced)
    {
        bool switched=!ReferenceEquals(owner,w)||algorithm!=w.Terrain.AlgorithmVersion;
        bool dirty=switched||revision!=w.Terrain.Revision||plots!=w.Terrain.Plots.Count||pieces.Count!=w.Chunks.Count;
        if(dirty)
        {
            foreach(var c in pieces.Keys.Where(c=>!w.Chunks.Contains(c)).ToArray())Retire(c,false);
            foreach(var c in w.Chunks)
            {
                long k=Key(w,c);
                if(!switched&&pieces.TryGetValue(c,out var old)&&old.TerrainKey==k&&plots==w.Terrain.Plots.Count)continue;
                // Known expansion should not rebuild distant, unchanged chunks.
                if(!switched&&revision!=w.Terrain.Revision&&pieces.TryGetValue(c,out old)&&old.TerrainKey==k)continue;
                Retire(c,false);pieces.Add(c,Build(w,c,k));Builds++;
            }
            owner=w;algorithm=w.Terrain.AlgorithmVersion;revision=w.Terrain.Revision;plots=w.Terrain.Plots.Count;
            paint.SetShaderParameter(Seed,(w.Settings.Seed&1023)*0.017f);
        }
        // Fixed view + reduced motion is time invariant, including wind. Otherwise
        // pause and rollback use simulation time, never a renderer/wall clock.
        double waterTime=reduced?0:w.Time;
        if(!dirty&&waterTime==lastTime&&reduced==lastReduced)return;
        lastTime=waterTime;lastReduced=reduced;
        var wind=LandscapeWind.Sample(w.Settings.Seed,waterTime,0,0,reduced);
        paint.SetShaderParameter(Wind,new Vector2(wind.DirectionX,wind.DirectionY));
        paint.SetShaderParameter(Strength,wind.Strength01);
        paint.SetShaderParameter(Clock,(float)Phase(w.Time,reduced));
    }
    private Piece Build(SimulationWorld world,ChunkCoordinate c,long key)
    {
        var ids=new Dictionary<N2,int>();var vertices=new List<Vector3>();var fields=new List<Vector2>();var indices=new List<int>();
        var t=world.Terrain;const int n=PlotTerrain.Size;
        int cw=SimulationWorld.ChunkWidth/n,ch=SimulationWorld.ChunkHeight/n;
        int I(N2 p){
            if(ids.TryGetValue(p,out int id))return id;
            id=vertices.Count;ids.Add(p,id);
            vertices.Add(spatial?new Vector3(p.X*.01f,.002f,p.Y*.01f):new Vector3(p.X,p.Y,0));
            fields.Add(SurfaceField(t,p));return id;
        }
        for(int j=c.Y*ch;j<(c.Y+1)*ch;j++)for(int i=c.X*cw;i<(c.X+1)*cw;i++){
            Plot tile=new(i,j);if(!t.Plots.Contains(tile))continue;
            foreach(var ring in t.WaterPolygons(tile)){
                if(ring.Length<3)continue;
                N2 mid=default;foreach(var p in ring)mid+=p;mid/=ring.Length;int m=I(mid);
                for(int s=0;s<ring.Length;s++){
                    N2 a=ring[s],b=ring[(s+1)%ring.Length];if(a==b)continue;
                    indices.Add(m);indices.Add(I(a));indices.Add(I(b));
                }
            }
        }
        if(indices.Count==0)return new(null,null,key);
        var mesh=new ArrayMesh();
        using var arrays=new Godot.Collections.Array();arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=vertices.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV]=fields.ToArray();
        if(spatial){var normals=new Vector3[vertices.Count];Array.Fill(normals,Vector3.Up);arrays[(int)Mesh.ArrayType.Normal]=normals;}
        arrays[(int)Mesh.ArrayType.Index]=indices.ToArray();mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
        Node node;
        if(spatial)node=new MeshInstance3D{Mesh=mesh,MaterialOverride=paint,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
        else {
            node=new MeshInstance2D{Mesh=mesh,Material=paint,Transform=PixelWorld.WaterProjection};
        }
        node.Name=$"Beach_{c.X}_{c.Y}";root.AddChild(node);WetVertices+=vertices.Count;return new(node,mesh,key);
    }
    private void Retire(ChunkCoordinate c,bool ownerExiting)
    {
        if(!pieces.Remove(c,out var piece)||piece.Mesh is null)return;
        WetVertices-=piece.Mesh.SurfaceGetArrayLen(0);
        if(!ownerExiting&&GodotObject.IsInstanceValid(piece.Node))piece.Node!.Free();
        piece.Mesh.Dispose();
    }
    internal void Release(bool ownerExiting){foreach(var c in pieces.Keys.ToArray())Retire(c,ownerExiting);paint.Dispose();}
    public void Dispose()=>Release(false);
}

public partial class PixelWorld
{
    internal static Transform2D WaterProjection=>Projection;
}

public partial class PlotGround
{
    private LandscapeWaterSurface? _beach;
    internal LandscapeWaterSurface? ProofWater=>_beach;
    private Node2D? _wetIsland;
    // In the default camera this node sits at the *floor's* Z and after its
    // own cached terrain children; it can never paint over an actor or a HUD.
    public override void _Process(double delta)
    {
        if(!LandscapeWaterSurface.Requested||_world==null||!IsVisibleInTree())return;
        if(_wetIsland==null){_wetIsland=new Node2D{Name="WaterSurface"};AddChild(_wetIsland);_beach=new(_wetIsland,false);}
        // Grid is an explicit inspection overlay: retain the original filled
        // polygons + grid rather than covering the grid's surveying marks.
        _wetIsland.Visible=!Grid;
        if(Grid)return;
        if(_wetIsland.GetIndex()!=GetChildCount()-1)MoveChild(_wetIsland,-1);
        _beach!.Sync(_world,(GetParent() as PixelWorld)?.ReducedMotion??false);
    }
    public override void _ExitTree(){_beach?.Release(true);_beach=null;_wetIsland=null;}
}
