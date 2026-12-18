using Godot;
using Fronglet.Landscape;
using Fronglet.Props.GroundCover;
using Fronglet.Simulation;
using N2=System.Numerics.Vector2;

namespace Fronglet.World;

// Owns the cached, opaque grass layer for one real Compatibility terrain chunk. All locations are
// projected with PixelWorld's existing isometric transform. No per-blade nodes, physics or save data.
public partial class LandscapeGrassPatch : Node2D
{
    internal static readonly bool Requested=OS.GetCmdlineUserArgs().Contains("--landscape-next");
    internal static readonly Color[] Tones=[new("#82965b"),new("#829653"),new("#688746"),new("#78924c"),
        new("#a99d63"),new("#b1a569"),new("#60836a"),new("#658f70")];
    private readonly List<MeadowPad> pads=[],lastPads=[];
    private SimulationWorld? w;
    private Hd2dWorldGroundCoverField? field;
    private int cx,cz;
    private long revision=-1;private ulong neighborhood;
    private bool useFar,initial=true,wasReduced;
    private Rect2 screenBounds;private long padRevision=-1;private long clock=long.MinValue;
    private Sprig[] recipe=[];
    private MeshInstance2D? coarse,details;
    private ShaderMaterial? paint;
    private ArrayMesh? coarseMesh,extraMesh;
    internal int DrawSites{get;private set;}
    internal int CoarseSites{get;private set;}
    internal int Builds{get;private set;}
    internal ulong Digest{get;private set;}
    internal static Color Ground(Color old,int seed,N2 p)
    {
        float den=SwardV2.Density(seed,p),dry=SwardV2.Dryness(seed,p);
        var soil=old.Lerp(new Color("#b09e72"),.58f*(1-den));
        return soil.Lerp(new Color("#618346"),den*.44f).Lerp(new Color("#b3a56e"),Mathf.SmoothStep(.53f,.83f,dry)*.26f);
    }
    internal void Bind(SimulationWorld world, ChunkCoordinate key)
    {
        if(coarse==null){
            coarse=new MeshInstance2D{Name="Distant tufts"};details=new MeshInstance2D{Name="Close tufts"};
            paint=new ShaderMaterial{Shader=GD.Load<Shader>("res://assets/groundcover/landscape-sward-canvas.gdshader")};
            coarse.Material=details.Material=paint;AddChild(coarse);AddChild(details);
        }
        if(!ReferenceEquals(w,world)||cx!=key.X||cz!=key.Y){
            w=world;cx=key.X;cz=key.Y;field=new(world.Terrain);initial=true;clock=long.MinValue;revision=-1;
        }
        float x=cx*SimulationWorld.ChunkWidth,y=cz*SimulationWorld.ChunkHeight;
        screenBounds=new Rect2(PixelWorld.ToScreen(new(x,y)),Vector2.Zero);
        foreach(var corner in new[]{new Vector2(x+SimulationWorld.ChunkWidth,y),new Vector2(x,y+SimulationWorld.ChunkHeight),new Vector2(x+SimulationWorld.ChunkWidth,y+SimulationWorld.ChunkHeight)})
            screenBounds=screenBounds.Expand(PixelWorld.ToScreen(corner));
        screenBounds=screenBounds.Grow(14);
        UpdateGrass(true);
    }
    public override void _Process(double delta){if(IsVisibleInTree()&&(GetGlobalTransformWithCanvas()*screenBounds).Intersects(GetViewportRect()))UpdateGrass(false);}
    private ulong Key()
    {
        ulong h=145631ul;var t=w!.Terrain;
        for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++){
            var c=new ChunkCoordinate(cx+x,cz+z);
            h=MeadowV1.Fold(h,w.Chunks.Contains(c)?unchecked((uint)t.ChunkRevisions.GetValueOrDefault(c)+1):0u);
        }return h;
    }
    private void PoolPads()
    {
        pads.Clear();var world=w!;int cw=SimulationWorld.ChunkWidth,ch=SimulationWorld.ChunkHeight;
        float x0=cx*cw,z0=cz*ch;
        void Pad(MeadowPad pad){if(pad.X1>=x0&&pad.Z1>=z0&&pad.X0<x0+cw&&pad.Z0<z0+ch)pads.Add(pad);}
        void Room(N2 p,int width,int height){var a=p-new N2(10);var b=a+new N2(width*20,height*20);
            Pad(new(a.X-8,a.Y-8,b.X+8,b.Y+8));float mid=(a.X+b.X)*.5f;Pad(new(mid-13,b.Y-6,mid+13,b.Y+25));}
        foreach(var b in world.Buildings)Room(b.Position,b.WidthPlots,b.HeightPlots);
        foreach(var s in world.ConstructionSites)if(s.Status=="active"){Room(s.Position,3,3);Pad(MeadowPad.At(s.Access,12));}
        foreach(var p in world.Props)if(!p.Held)Pad(MeadowPad.At(p.Position,p.Kind=="tree"?10:8));
        foreach(var f in world.Foods)if(f.Portions>0)Pad(MeadowPad.At(f.Position,11));
        foreach(var d in world.DroppedItems)if(d.Quantity>0)Pad(MeadowPad.At(d.Position,10));
    }
    private void UpdateGrass(bool force)
    {
        if(w==null||paint==null||coarse==null||details==null)return;
        float zoom=GetCanvasTransform().X.Length();bool far=useFar?zoom<1.17f:zoom<.94f;
        if(far!=useFar){useFar=far;details.Visible=!far;}
        bool reduced=(GetParent()?.GetParent()?.GetParent() as PixelWorld)?.ReducedMotion??false;
        // Room/food pads get polled even while paused: an existing hand/tool can edit a frozen world.
        // Statistics are not an excuse to walk all entities separately for every displayed blade.
        bool geometry=initial;
        if(revision!=w.Terrain.Revision || initial || force){
            ulong next=Key();geometry|=next!=neighborhood || force;neighborhood=next;revision=w.Terrain.Revision;
        }
        if(geometry){recipe=SwardV2.Generate(w.Settings.Seed,cx,cz,SimulationWorld.ChunkWidth,SimulationWorld.ChunkHeight,field!);initial=false;}
        long step=(long)Math.Floor(w.Time*8);
        if(!geometry&&step==clock&&wasReduced==reduced&&padRevision==w.SaveRevision)return;
        PoolPads();padRevision=w.SaveRevision;
        if(geometry||!System.Runtime.InteropServices.CollectionsMarshal.AsSpan(pads).SequenceEqual(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(lastPads))){
            ulong h=MeadowV1.Begin(cx,cz);List<Sprig> low=[],high=[];
            foreach(var s in recipe){bool ok=true;foreach(var box in pads)if(box.Contains(s.Position)){ok=false;break;} if(!ok)continue;
                h=MeadowV1.Fold(h,s);(SwardV2.KeepFar(s)?low:high).Add(s);}
            if(Builds==0||h!=Digest){
                coarse.Mesh=null;details.Mesh=null;coarseMesh?.Dispose();extraMesh?.Dispose();
                coarse.Mesh=coarseMesh=MakeMesh(low);details.Mesh=extraMesh=MakeMesh(high);
                DrawSites=low.Count+high.Count;CoarseSites=low.Count;Digest=h;Builds++;
            }
            lastPads.Clear();lastPads.AddRange(pads);
        }
        if(step==clock&&wasReduced==reduced)return;clock=step;wasReduced=reduced;
        var sample=LandscapeWind.Sample(w.Settings.Seed,step/8d,(cx+.5f)*SimulationWorld.ChunkWidth,(cz+.5f)*SimulationWorld.ChunkHeight,reduced);
        var axis=PixelWorld.ToScreen(new(sample.DirectionX,sample.DirectionY))-PixelWorld.ToScreen(Vector2.Zero);
        paint.SetShaderParameter("lean",axis*sample.Motion01*1.65f);
        paint.SetShaderParameter("phase",(float)((step/8d)%32.0)*(Mathf.Tau/4));
    }
    private static ArrayMesh? MakeMesh(List<Sprig> sites)
    {
        if(sites.Count==0)return null;
        List<Vector2> pos=[],uv=[];List<Color> col=[];
        foreach(var s in sites){
            var p=PixelWorld.ToScreen(new(s.Position.X,s.Position.Y));var tone=Tones[s.Tint];
            var style=SwardV2.Type(s);float k=s.Scale100*.01f; uint rank=SwardV2.Score(s);
            float side=MathF.Cos(s.Heading*Mathf.Tau/65536f), phase=(rank&255)*(Mathf.Tau/256);
            float reach=(style switch{SwardV2.Habit.Carpet=>4.8f,SwardV2.Habit.Straw=>3.1f,SwardV2.Habit.Bank=>3.4f,_=>4.1f})*k;
            float top=(style switch{SwardV2.Habit.Carpet=>2.1f,SwardV2.Habit.Straw=>5.3f,SwardV2.Habit.Bank=>7.1f,_=>4.1f})*k;
            void V(float x,float y,float weight,Color c){pos.Add(p+new Vector2(x,y));uv.Add(new(phase,weight));col.Add(c);}
            int n=style==SwardV2.Habit.Carpet?4:5;
            for(int j=0;j<n;j++){
                float spread=2f*j/(n-1)-1;
                float height=top*(1-.38f*Math.Abs(spread))*(.87f+.13f*((rank>>(j*3))&1));
                float at=spread*reach*.48f,tip=spread*reach+side*height*.22f;
                float half=style==SwardV2.Habit.Carpet?1.35f:.87f;
                V(at-half,0,0,tone.Darkened(.20f));V(at+half,0,0,tone);V(tip,-height,1,tone.Lightened((j&1)==0?.14f:.05f));
                if(style==SwardV2.Habit.Straw&&j==2){
                    Color awn=new("#c1ac72");V(tip-.6f,-height+.2f,.94f,awn);V(tip+.75f,-height-.1f,1,awn);V(tip+.65f,-height-1.6f,1,awn.Lightened(.11f));
                }
            }
        }
        var a=new Godot.Collections.Array();a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex]=pos.ToArray();a[(int)Mesh.ArrayType.Color]=col.ToArray();a[(int)Mesh.ArrayType.TexUV]=uv.ToArray();
        var mesh=new ArrayMesh();mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,a);a.Dispose();return mesh;
    }
    public override void _ExitTree(){if(coarse!=null&&IsInstanceValid(coarse))coarse.Mesh=null;if(details!=null&&IsInstanceValid(details))details.Mesh=null;
        coarseMesh?.Dispose();extraMesh?.Dispose();paint?.Dispose();coarseMesh=extraMesh=null;paint=null;}
}
