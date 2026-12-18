using Godot;
using Fronglet.Props.GroundCover;
using Fronglet.Simulation;
using System.Diagnostics;
using N2=System.Numerics.Vector2;
namespace Fronglet.World;

internal readonly record struct GroundCoverReceipt(int RecipeVersion,int Tufts,int Ripples,int Batches,
    int SharedMeshes,int SharedMaterials,int ChunkBuilds,int RecipeBuilds,ulong BindingDigest,bool ReducedMotion,
    double LastSyncMicroseconds,long LastSyncAllocatedBytes);

// One geometry recipe per actual loaded chunk. Room/prop/item changes only re-filter the old
// accepted sites. No camera dependence, world writes, per-instance nodes or process-wide resources.
internal sealed class Hd2dWorldGroundCover : IDisposable
{
    private sealed record Batch(MultiMesh Data,MultiMeshInstance3D Node)
    {
        public void Release(bool exiting){if(!exiting&&GodotObject.IsInstanceValid(Node))Node.Free();Data.Dispose();}
    }
    private sealed class Chunk
    {
        internal readonly List<MeadowPad> Current=[];
        internal readonly List<MeadowPad> Last=[];
        internal Sprig[] Sites=[];internal int Tufts,Ripples;
        internal ulong Digest;internal long Neighbours=-1;internal bool Built;
        internal Batch? Grass,Water;internal int FarCount;
        internal void Retire(bool exiting){Grass?.Release(exiting);Grass=null;Water?.Release(exiting);Water=null;}
    }
    private readonly Dictionary<ChunkCoordinate,Chunk> chunks=[];
    // ChunkCoordinate is a reference-type simulation record; do not allocate one per blocker
    // bin lookup per render frame. These value keys reuse the same chunk ownership.
    private readonly Dictionary<(int X,int Z),Chunk> byLocation=[];
    private readonly List<ChunkCoordinate> retired=[];
    private readonly Node3D root;
    private readonly ArrayMesh grass,water;
    private readonly ShaderMaterial grassPaint=new(),waterPaint=new();
    private Hd2dWorldGroundCoverField? field;
    private SimulationWorld? boundWorld;
    private int builds,recipes,lastCount=-1,lastAlgo;
    private int animationStep=-1;
    private bool previousReduced,disposed;
    internal GroundCoverReceipt Stats{get;private set;}
    internal static readonly Color[] GrassTones=[new("#718849"),new("#8a995c"),new("#819155"),new("#73895c"),
        new("#8e9858"),new("#77874f"),new("#85945a"),new("#999b64")];
    private static readonly Color[] WaterTones=[new("#589196"),new("#609698"),new("#518991"),new("#539095"),
        new("#589092"),new("#528b93"),new("#589297"),new("#649594")];
    internal Hd2dWorldGroundCover(Node3D root)
    {
        this.root=root;
        var shader=GD.Load<Shader>("res://assets/groundcover/meadow-v1.gdshader")
            ??throw new InvalidDataException("meadow.woven.v1 shader missing");
        grassPaint.Shader=LandscapeGrassPatch.Requested
            ?GD.Load<Shader>("res://assets/groundcover/landscape-sward-spatial.gdshader")??throw new InvalidDataException("Sward shader missing") :shader;
        waterPaint.Shader=shader;waterPaint.SetShaderParameter("is_water",true);
        grass=GrassMesh();water=RippleMesh();
    }
    private static ArrayMesh GrassMesh()
    {
        using var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);
        // Hand-shaped folded leaves. Low, dark outer fold and sun-facing upper ridges.
        void Blade(float angle,float height,float width,float lean,float start,float sideOffset=0){
            var ahead=new Vector3(MathF.Cos(angle),0,MathF.Sin(angle));var across=new Vector3(-ahead.Z,0,ahead.X);
            var baseP=ahead*start+across*sideOffset;var side=across*width;var center=baseP+Vector3.Up*height*.42f+ahead*.0035f;
            Vector3 l=baseP-side,r=baseP+side,tip=baseP+Vector3.Up*height+ahead*lean;
            void V(Vector3 p,Vector3 n,float v,Color col){s.SetNormal(n);s.SetUV(new(0,v));s.SetColor(col);s.AddVertex(p);}
            void Face(Vector3 a,Vector3 b,Vector3 c,bool shade){
                var n=(c-a).Cross(b-a).Normalized();if(n.Y<0)n=-n;
                foreach(var p in new[]{a,b,c}){float k=p.Y/height;
                    float g=(shade?.65f:.78f)+.21f*k;V(p,n,k,new Color(g,g+.026f,g-.035f));}
            }
            Face(l,center,tip,true);Face(center,r,tip,false);Face(l,baseP,center,true);Face(baseP,r,center,false);
        }
        Blade(-.9f,.048f,.012f,.026f,.006f,-.008f);Blade(.8f,.061f,.012f,.021f,.005f,.011f);
        Blade(2.4f,.053f,.013f,.029f,.003f,-.009f);Blade(4.0f,.039f,.012f,.025f,.009f,.009f);
        Blade(1.7f,.072f,.011f,.016f,.003f);Blade(.2f,.025f,.014f,.034f,.003f,-.005f);
        Blade(2.9f,.031f,.013f,.032f,.005f,.006f);return s.Commit();
    }
    private static ArrayMesh RippleMesh()
    {
        using var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);
        void Stroke(float x,float z,float len,float thickness,float bend,float light){
            Vector3 a=new Vector3(x-len,0,z),b=new Vector3(x,0,z+bend+thickness),c=new Vector3(x+len,0,z+bend*.4f),d=new Vector3(x,0,z+bend-thickness);
            foreach(var v in new[]{a,b,c,a,c,d}){s.SetNormal(Vector3.Up);s.SetUV(Vector2.Zero);
                s.SetColor(new Color(light,light,light));s.AddVertex(v);}
        }
        Stroke(0,0,.043f,.0047f,.005f,.95f);Stroke(-.007f,.019f,.019f,.0036f,.002f,.9f);return s.Commit();
    }
    private Batch? Upload(ChunkCoordinate key,List<Sprig> list,bool wet)
    {
        if(list.Count==0)return null;
        int x0=key.X*SimulationWorld.ChunkWidth,z0=key.Y*SimulationWorld.ChunkHeight;
        var data=new MultiMesh{TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,UseColors=true,Mesh=wet?water:grass};
        data.InstanceCount=list.Count;
        data.CustomAabb=new Aabb(new(-.08f,-.004f,-.08f),new((SimulationWorld.ChunkWidth+16)*.01f,LandscapeGrassPatch.Requested?.16f:.105f,(SimulationWorld.ChunkHeight+16)*.01f));
        for(int i=0;i<list.Count;i++){
            var s=list[i];var p=s.Position;float k=s.Scale100*.01f;
            float theta=wet?(s.Heading/65535f-.5f)*.7f+.55f:s.Heading*(Mathf.Tau/65536f);
            // Both short spreading fans and taller bunches use the exact same mesh and batch.
            var shape=wet?Vector3.One:new Vector3(1.02f,s.Tint switch {0 or 1=>.66f,6 or 7=>1.15f,_=>.94f},.97f);
            if(!wet&&LandscapeGrassPatch.Requested)shape=SwardV2.Type(s) switch {
                SwardV2.Habit.Carpet=>new(1.13f,.46f,1.04f),SwardV2.Habit.Straw=>new(.78f,1.16f,.72f),
                SwardV2.Habit.Bank=>new(.72f,1.41f,.84f),_=>new(.91f,.86f,1.05f)};
            data.SetInstanceTransform(i,new Transform3D(new Basis(Vector3.Up,theta).ScaledLocal(shape*k),
                new Vector3((p.X-x0)*.01f,wet?.0028f:.0006f,(p.Y-z0)*.01f)));
            data.SetInstanceColor(i,(wet?WaterTones:LandscapeGrassPatch.Requested?LandscapeGrassPatch.Tones:GrassTones)[s.Tint]);
        }
        var node=new MultiMeshInstance3D{Name=wet?"ShallowWaterStrokes":"WovenMeadowTufts",Position=new(x0*.01f,0,z0*.01f),
            Multimesh=data,MaterialOverride=wet?waterPaint:grassPaint,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
        root.AddChild(node);return new(data,node);
    }
    private void AddPad(MeadowPad pad)
    {
        int cw=SimulationWorld.ChunkWidth,ch=SimulationWorld.ChunkHeight;
        for(int j=(int)MathF.Floor(pad.Z0/ch);j<=(int)MathF.Floor(pad.Z1/ch);j++)
        for(int i=(int)MathF.Floor(pad.X0/cw);i<=(int)MathF.Floor(pad.X1/cw);i++)
            if(byLocation.TryGetValue((i,j),out var ctx))ctx.Current.Add(pad);
    }
    private void RoomPad(N2 p,int w,int h){
        N2 lo=p-new N2(10),hi=lo+new N2(w*20,h*20);
        AddPad(new(lo.X-8,lo.Y-8,hi.X+8,hi.Y+8));
        float mid=(lo.X+hi.X)*.5f;AddPad(new(mid-15,hi.Y-3,mid+15,hi.Y+29));
    }
    private long NeighbourSignature(SimulationWorld w,ChunkCoordinate c)
    {
        ulong h=MeadowV1.Begin(c.X,c.Y);
        for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++){var n=new ChunkCoordinate(c.X+i,c.Y+j);
            h=MeadowV1.Fold(h,w.Chunks.Contains(n)?unchecked((uint)w.Terrain.ChunkRevisions.GetValueOrDefault(n)+1):0u);}
        return (long)h;
    }
    private static bool Same(List<MeadowPad> a,List<MeadowPad> b){
        if(a.Count!=b.Count)return false;for(int i=0;i<a.Count;i++)if(a[i]!=b[i])return false;return true;
    }
    private static bool Clear(List<MeadowPad> pads,N2 p){foreach(var pad in pads)if(pad.Contains(p))return false;return true;}
    internal void Sync(SimulationWorld w,bool reduced)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        long now=Stopwatch.GetTimestamp(),bytes=GC.GetAllocatedBytesForCurrentThread();
        var t=w.Terrain;bool replace=!ReferenceEquals(boundWorld,w)||lastAlgo!=t.AlgorithmVersion;
        if(!ReferenceEquals(boundWorld,w)){field=new(t);boundWorld=w;}
        retired.Clear();foreach(var k in chunks.Keys)if(!w.Chunks.Contains(k))retired.Add(k);
        foreach(var c in retired){chunks[c].Retire(false);chunks.Remove(c);byLocation.Remove((c.X,c.Y));}
        foreach(var c in w.Chunks){if(!chunks.TryGetValue(c,out var ctx)){chunks.Add(c,ctx=new());byLocation.Add((c.X,c.Y),ctx);}ctx.Current.Clear();}
        foreach(var b in w.Buildings)RoomPad(b.Position,b.WidthPlots,b.HeightPlots);
        // Active construction is normally a whole-original fallback. Keep its known approach clear
        // in standalone fixtures and if a future supported construction presenter is registered.
        var sites=w.ConstructionSites;for(int i=0;i<sites.Count;i++)if(sites[i].Status=="active"){
            RoomPad(sites[i].Position,3,3);AddPad(MeadowPad.At(sites[i].Access,12));}
        foreach(var b in w.Props)if(!b.Held)AddPad(MeadowPad.At(b.Position,b.Kind=="tree"?10:8));
        foreach(var f in w.Foods)if(f.Portions>0)AddPad(MeadowPad.At(f.Position,11));
        var drops=w.DroppedItems;for(int i=0;i<drops.Count;i++)if(drops[i].Quantity>0)AddPad(MeadowPad.At(drops[i].Position,10));
        bool identifiable=t.Revision!=lastTerrainRevision;
        foreach(var (key,ctx) in chunks){
            long sig=ctx.Built&&!identifiable&&retired.Count==0&&lastChunkCount==w.Chunks.Count?ctx.Neighbours:NeighbourSignature(w,key);
            bool recalc=!ctx.Built||replace||sig!=ctx.Neighbours||(lastCount!=t.Plots.Count&&!identifiable&&retired.Count==0);
            if(recalc){ctx.Sites=MeadowV1.Generate(w.Settings.Seed,key.X,key.Y,SimulationWorld.ChunkWidth,SimulationWorld.ChunkHeight,field!);if(LandscapeGrassPatch.Requested){
                    // Retain original water strokes; only the dry recipe is replaced.
                    var drySites=SwardV2.Generate(w.Settings.Seed,key.X,key.Y,SimulationWorld.ChunkWidth,SimulationWorld.ChunkHeight,field!);
                    ctx.Sites=[..drySites,..ctx.Sites.Where(s=>s.Water)];
                }
                ctx.Neighbours=sig;recipes++;}
            if(!recalc&&Same(ctx.Current,ctx.Last))continue;
            ctx.Last.Clear();ctx.Last.AddRange(ctx.Current);
            List<Sprig> dry=[],wet=[];ulong h=MeadowV1.Begin(key.X,key.Y);
            foreach(var s in ctx.Sites)if(Clear(ctx.Current,s.Position)){(s.Water?wet:dry).Add(s);h=MeadowV1.Fold(h,s);}
            // Avoid even reuploading when e.g. a nearby moving item affected no tuft.
            if(ctx.Built&&h==ctx.Digest&&ctx.Tufts==dry.Count&&ctx.Ripples==wet.Count)continue;
            ctx.Retire(false);ctx.Grass=Upload(key,dry,false);ctx.Water=Upload(key,wet,true);
            ctx.FarCount=LandscapeGrassPatch.Requested?dry.Count(s=>SwardV2.KeepFar(s)):0;ctx.Digest=h;ctx.Tufts=dry.Count;ctx.Ripples=wet.Count;ctx.Built=true;builds++;
        }
        lastCount=t.Plots.Count;lastAlgo=t.AlgorithmVersion;lastChunkCount=w.Chunks.Count;lastTerrainRevision=t.Revision;
        int step=reduced?0:(int)Math.Floor((w.Time%48)*6.0);
        if(LandscapeGrassPatch.Requested){
            // Godot culls each one-chunk MultiMesh. Its low-detail prefix is a permanent subset of
            // the same ordered sites. Zoom changes the instance count, never the geometry allocation.
            var viewport=root.GetViewport();var cam=viewport.GetCamera3D();
            float zoom=cam==null||cam.Size<=0?1.45f:viewport.GetVisibleRect().Size.Y/(cam.Size*Hd2dWorldCamera.PixelsPerMetre);
            farDetail=farDetail?zoom<1.17f:zoom<.94f;
            long actualStep=(long)Math.Floor(w.Time*8);
            var wind=Fronglet.Landscape.LandscapeWind.At(w.Settings.Seed,actualStep/8d);
            bool windsChanged=actualStep!=lastWindStep||reduced!=previousReduced||builds!=lastWindBuilds||replace;
            foreach(var (key,ctx) in chunks)if(ctx.Grass is {} draw){
                int visible=farDetail?ctx.FarCount:ctx.Tufts;
                if(draw.Data.VisibleInstanceCount!=visible)draw.Data.VisibleInstanceCount=visible;
                if(windsChanged){
                    var local=wind.SampleAt((key.X+.5f)*SimulationWorld.ChunkWidth,(key.Y+.5f)*SimulationWorld.ChunkHeight,reduced);
                    draw.Node.SetInstanceShaderParameter("sward_flow",new Vector2(local.DirectionX,local.DirectionY)*local.Motion01);
                }
            }
            if(windsChanged)grassPaint.SetShaderParameter("sward_phase",(float)((actualStep/8d)%32.0)*(Mathf.Tau/4));
            lastWindStep=actualStep;lastWindBuilds=builds;
        }
        if(step!=animationStep||previousReduced!=reduced){
            if(!LandscapeGrassPatch.Requested)grassPaint.SetShaderParameter("wind_amount",reduced?0f:1f);waterPaint.SetShaderParameter("wind_amount",reduced?0f:1f);
            float phase=step*(Mathf.Tau/48f);if(!LandscapeGrassPatch.Requested)grassPaint.SetShaderParameter("wind_phase",phase);waterPaint.SetShaderParameter("wind_phase",phase*.5f);
            animationStep=step;previousReduced=reduced;
        }
        int cg=0,cw=0,batches=0;ulong all=0;
        foreach(var c in chunks.Values){cg+=c.Tufts;cw+=c.Ripples;batches+=(c.Grass!=null?1:0)+(c.Water!=null?1:0);all^=c.Digest;}
        Stats=new(LandscapeGrassPatch.Requested?SwardV2.Version:MeadowV1.Version,cg,cw,batches,2,2,builds,recipes,all,reduced,Stopwatch.GetElapsedTime(now).TotalMicroseconds,
            GC.GetAllocatedBytesForCurrentThread()-bytes);
    }
    private long lastWindStep=long.MinValue;private int lastWindBuilds=-1;private bool farDetail;
    private int lastChunkCount=-1;private long lastTerrainRevision=-1;
    internal void Release(bool exiting){
        if(disposed)return;disposed=true;foreach(var c in chunks.Values)c.Retire(exiting);
        chunks.Clear();byLocation.Clear();retired.Clear();grass.Dispose();water.Dispose();grassPaint.Dispose();waterPaint.Dispose();
        Stats=default;boundWorld=null;field=null;
    }
    public void Dispose()=>Release(false);
}
