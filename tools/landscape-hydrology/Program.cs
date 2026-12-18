using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Fronglet.Simulation;
using Fronglet.Persistence;
using Fronglet.Inference;

int assertions=0;
void Need(bool value,string label){if(!value)throw new InvalidOperationException(label);assertions++;}
static string Digest(PlotTerrain t,IEnumerable<Plot> tiles)
{
    using var stream=new MemoryStream();using var w=new BinaryWriter(stream,Encoding.UTF8,true);
    foreach(var tile in tiles.OrderBy(v=>v.Y).ThenBy(v=>v.X))
    {
        w.Write(tile.X);w.Write(tile.Y);w.Write(t.WaterMask(tile));var polygons=t.WaterPolygons(tile);
        w.Write(polygons.Length);
        foreach(var poly in polygons){w.Write(poly.Length);foreach(var p in poly){w.Write(p.X);w.Write(p.Y);}}
        foreach(var offset in new[]{new Vector2(1.25f,4.7f),new(10.73f,17.1f),new(16.125f,2.1f)})
        {var v=new Vector2(tile.X*20,tile.Y*20)+offset;w.Write(t.IsWater(v));w.Write(t.CanWalk(v));}
    }
    w.Flush();return Convert.ToHexString(SHA256.HashData(stream.ToArray())).ToLowerInvariant();
}
ModelProfile[] MockProfiles()=>[new(){RegistryId="ground-default",DisplayName="Test Ground",ApiModelId="test-ground",MaxFrongs=40},new(){RegistryId="sun-default",DisplayName="Test Sun",ApiModelId="test-sun",MaxFrongs=40}];
int[] seeds=[4317,-83,0,9,15091];
var legacy=new List<string>();
foreach(int seed in seeds)
foreach(int version in new[]{1,2})
{
    var t=new PlotTerrain(seed){AlgorithmVersion=version};
    var nine=Enumerable.Range(0,9).Select(i=>new ChunkCoordinate(i%3,i/3)).ToHashSet();
    foreach(var c in nine)t.GenerateChunk(c,nine);
    legacy.Add($"{seed}/v{version}={Digest(t,t.Plots)}");
}
var legacyHash=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n",legacy)))).ToLowerInvariant();
Console.WriteLine("legacy="+legacyHash);
Need(legacyHash=="8ccac20f7c22ec643b4ce3860bd6273def211e670e42550dd8da3e15791345ba","Legacy terrain changed against measured untouched Core");
#if BASELINE_ONLY
bool olderRejected=false;
try{_=WorldSnapshots.Restore(WorldSnapshots.Capture(new SimulationWorld(new())) with{TerrainVersion=3});}catch(InvalidDataException){olderRejected=true;}
Need(olderRejected,"Expected pre-v3 executable to refuse a newer terrain authority");
Console.WriteLine("oldReaderRefusesV3="+olderRejected);
if(args.Length==2&&args[0]=="--emit-legacy")
{
    // Do not write into an existing directory: these are synthetic slots for cross-binary testing.
    if(Directory.Exists(args[1]))throw new IOException("Fixture output must not already exist.");
    var lib=new WorldLibrary(args[1]);var synthetic=MockProfiles();
    foreach(int ver in new[]{1,2}){var old=lib.Create("Synthetic authority "+ver,new(){Seed=4317,InitialChunkColumns=ver==1?1:3,InitialChunkRows=ver==1?1:3},synthetic);
       // The baseline's genuine v1 generator has no lakes in the initial 1x1 footprint.
       old.World.Terrain.AlgorithmVersion=ver;old.World.Step(.35f,false);
       lib.Save(old.Entry.Id,old.Entry.Name,WorldSnapshots.Capture(old.World),synthetic);}
}

#else
bool InPoly(Vector2 p,Vector2[] poly)
{
    // Independent convex half-plane oracle; sample points avoid exact boundaries.
    return Enumerable.Range(0,poly.Length).All(i=>{var a=poly[i];var b=poly[(i+1)%poly.Length];var d=b-a;var q=p-a;return d.X*q.Y-d.Y*q.X>=0;});
}
var results=new List<object>();var hashes=new HashSet<string>();
int totalPairs=0,totalTests=0,wetSamples=0,drySamples=0,pinnedShoreSeams=0,broad=0,narrow=0;
foreach(int seed in seeds)
{
    var w=new SimulationWorld(new(){Seed=seed},PlotTerrain.NaturalWaterVersion);var t=w.Terrain;var tiles=t.Plots.ToArray();
    var reverse=new PlotTerrain(seed){AlgorithmVersion=3};foreach(var c in w.Chunks.Reverse())reverse.GenerateChunk(c,w.Chunks);
    Need(t.Plots.SetEquals(reverse.Plots),"expansion order changed footprint");
    string before=Digest(t,tiles);
    Need(before==Digest(reverse,reverse.Plots),"build or lookup order changed geometry");Need(hashes.Add(before),"seeds yielded identical topologies");
    int nonMid=0,pairs=0,bra=0,nar=0,boundary=0;var directions=new HashSet<int>();
    var endpoints=new Dictionary<Vector2,int>();
    foreach(var tile in tiles)
    {
        foreach(var e in t.ShoreEdges(tile))
        {
            endpoints[e.A]=endpoints.GetValueOrDefault(e.A)+1;endpoints[e.B]=endpoints.GetValueOrDefault(e.B)+1;
            var middle=(e.A+e.B)/2;var edge=e.B-e.A;
            Need(MathF.Abs(e.LandwardNormal.LengthSquared()-1)<.00001f&&MathF.Abs(Vector2.Dot(e.LandwardNormal,edge))<.001f,"invalid real shore normal");
            if(edge.Length()<2)continue;
            Need(!t.IsWater(middle+e.LandwardNormal*.035f)&&t.IsWater(middle-e.LandwardNormal*.035f),"normal does not face true land");
            var sample=t.SampleShore(middle-e.LandwardNormal*.07f);
            Need(sample.HasShore&&sample.SignedDistance<0&&Math.Abs(sample.SignedDistance+.07f)<.015f,"not actual near-shore signed geometry");
            Need(t.SampleShore(middle+e.LandwardNormal*.07f).SignedDistance>0,"landward distance sign");
            Need(sample.Fetch>=0&&sample.Fetch<=PlotTerrain.MaxFetch,"unbounded fetch");
            if(sample.Fetch>=96)bra++;if(sample.Fetch>0&&sample.Fetch<=56)nar++;
            int angle=(int)MathF.Round(MathF.Atan2(edge.Y,edge.X)*36/MathF.PI);directions.Add(angle);
            if(e.A.X%10!=0||e.A.Y%10!=0)nonMid++;
            pairs++;
        }
        foreach(var p in new[]{tile.Center+new Vector2(-4.937f,3.719f),tile.Center+new Vector2(2.543f,-6.313f)})
        {
            bool poly=t.WaterPolygons(tile).Any(g=>InPoly(p,g));
            Need(poly==t.IsWater(p)&&t.CanWalk(p)==!poly,"point disagrees between mesh and physics");
            if(poly)wetSamples++;else drySamples++;totalTests++;
        }
    }
    foreach(var (pt,degree) in endpoints)
    {
        Plot p=PlotTerrain.At(pt);
        // Clipped island footprint can terminate a water contour on the void edge.
        if(!new[]{new Plot(p.X,p.Y),new(p.X-1,p.Y),new(p.X,p.Y-1),new(p.X-1,p.Y-1)}.All(t.Plots.Contains))continue;
        Need(degree==2,"open or branched bank inside generated footprint");
        if(pt.X%SimulationWorld.ChunkWidth==0 ||pt.Y%SimulationWorld.ChunkHeight==0)boundary++;
    }
    Need(nonMid>40&&directions.Count>24&&bra>15&&nar>10,"expected curved lake and shallow narrow channel");
    int joined=0;var wet=t.Plots.Where(v=>t.IsWater(v.Center)).ToHashSet();
    var start=wet.Where(p=>p.X>=9&&p.X<=21&&p.Y>=8&&p.Y<=18).First();var stack=new Stack<Plot>();var connected=new HashSet<Plot>{start};stack.Push(start);
    while(stack.TryPop(out var cell)){if(cell.X>=49&&cell.Y>=22)joined++;foreach(var nbr in new[]{new Plot(cell.X+1,cell.Y),new(cell.X-1,cell.Y),new(cell.X,cell.Y+1),new(cell.X,cell.Y-1)})if(wet.Contains(nbr)&&connected.Add(nbr))stack.Push(nbr);}
    Need(joined>30,"feeder lost connectivity between pond and lake");
    Need(w.Creatures.All(c=>w.CanWalk(c.Position))&&w.Props.All(p=>w.CanWalk(p.Position))&&w.Foods.All(p=>w.CanWalk(p.Position)),"actor/prop/food submerged after generation");
    var widest=t.Plots.SelectMany(p=>t.ShoreEdges(p)).Select(e=>(mid:(e.A+e.B)/2,normal:e.LandwardNormal,open:t.SampleShore((e.A+e.B)/2).Fetch)).MaxBy(e=>e.open);
    var one=w.FindLand(widest.mid+widest.normal*15);
    var other=w.FindLand(widest.mid-widest.normal*Math.Min(145,widest.open)+new Vector2(0,51));
    if(Navigation.Clear(w,one,other))other=w.FindLand(widest.mid-widest.normal*(widest.open+58));
    Need(!Navigation.Clear(w,one,other),"wide water fixture needs opposite banks");
    var route=Navigation.Route(w,one,other);Need(route.Count>1&&route[^1]==other,"unable to navigate around lake");
    var cursor=one;foreach(var stop in route){Need(w.CanWalk(stop)&&Navigation.Clear(w,cursor,stop),"route crossed open water");cursor=stop;}
    Need(w.Foods.Count(f=>f.Kind=="apple")==3,"new shoreline swallowed starter apples");
    var snapshot=WorldSnapshots.Capture(w);var restored=WorldSnapshots.Restore(snapshot);
    Need(restored.Terrain.AlgorithmVersion==3&&Digest(restored.Terrain,tiles)==before&&restored.RandomState==w.RandomState,"snapshot did not reproduce exact authority or RNG");
    var step=w.Expand(true);Need(step!=null&&Digest(t,tiles)==before,"expansion moved an old coast");var expanded=WorldSnapshots.Restore(WorldSnapshots.Capture(w));
    Need(Digest(t,t.Plots)==Digest(expanded.Terrain,expanded.Terrain.Plots),"expansion/two-sided reload mismatch");
    var off=t.SampleShore(new(float.NaN,0));Need(!off.HasShore&&float.IsFinite(off.SignedDistance),"nonfinite input");
    results.Add(new{seed,tiles=tiles.Length,shorePairs=pairs,nonMidpoint=nonMid,angles=directions.Count,bra,nar,sharedChunkEndpoints=boundary,connectedLakeCells=joined});
    totalPairs+=pairs;pinnedShoreSeams+=boundary;broad+=bra;narrow+=nar;
}
Need(pinnedShoreSeams>0,"no true inter-chunk shore actually exercised");
Need(new SimulationWorld(new()).Terrain.AlgorithmVersion==2,"default generation changed");
foreach(int seed in seeds){var small=new SimulationWorld(new(){Seed=seed,InitialChunkColumns=1,InitialChunkRows=1,StartWithEgg=true},3);
 Need(small.Eggs.Count==1&&small.CanWalk(small.Eggs[0].Position)&&WorldSnapshots.Restore(WorldSnapshots.Capture(small)).Eggs.Count==1,"small egg start or reload failed");}
if(args.Length==2&&args[0]=="--map")
{
    int cols=420,rows=285,gap=8,width=2*cols+gap;using var f=File.Create(args[1]);f.Write(Encoding.ASCII.GetBytes($"P6\n{width} {rows}\n255\n"));
    var refW=new[]{new SimulationWorld(new(){Seed=4317},2),new SimulationWorld(new(){Seed=4317},3)};
    var scan=new byte[3*width];
    for(int y=0;y<rows;y++){for(int x=0;x<width;x++){
        int side=x<cols?0:1,xx=x-(side==0?0:cols+gap);Vector2 p=new(xx*4+2,y*4+2);
        var terrain=refW[side].Terrain;bool ground=xx>=0&&terrain.Plots.Contains(PlotTerrain.At(p));bool wet=ground&&terrain.IsWater(p);
        (byte r,byte g,byte b)=(!ground)?((byte)30,(byte)47,(byte)48):wet?((byte)57,(byte)125,(byte)146):((byte)141,(byte)164,(byte)105);
        if(ground&&!wet&&(terrain.IsWater(p+new Vector2(4,0))||terrain.IsWater(p+new Vector2(-4,0))||terrain.IsWater(p+new Vector2(0,4))||terrain.IsWater(p+new Vector2(0,-4))))(r,g,b)=(214,196,141);
        int i=x*3;scan[i]=r;scan[i+1]=g;scan[i+2]=b;}f.Write(scan);}
}
if(args.Length==2&&args[0]=="--read-legacy")
{
    var lib=new WorldLibrary(args[1]);var entries=lib.List();
    Need(entries.Count==2,"two baseline-written slots required");var seen=new HashSet<int>();
    foreach(var entry in entries){var p=Path.Combine(args[1],entry.Id,"world.sqlite");
        var pre=SHA256.HashData(File.ReadAllBytes(p));var disk=SqliteWorldStore.Load(p);var loaded=lib.Load(entry.Id).World;
        var current=WorldSnapshots.Capture(loaded);
        Need(seen.Add(disk.TerrainVersion)&&disk.TerrainVersion==loaded.Terrain.AlgorithmVersion,"cross-binary slot version");
        Need(pre.SequenceEqual(SHA256.HashData(File.ReadAllBytes(p))),"load changed old database bytes");
        Need(current.Time==disk.Time && current.RandomState==disk.RandomState && current.Props!.SequenceEqual(disk.Props!)&&current.Plots!.SequenceEqual(disk.Plots!)&&current.Foods.SequenceEqual(disk.Foods),"old topology, actors or resources changed on load");
        Need(current.Creatures.Select(c=>(c.Id,c.X,c.Y,c.Name)).SequenceEqual(disk.Creatures.Select(c=>(c.Id,c.X,c.Y,c.Name))),"old actors moved");
    }
    Need(seen.SetEquals(new[]{1,2}),"expected both saved terrain families");Console.WriteLine("crossBinary=legacy v1+v2 database content hash/footprint/entities/clock/RNG unchanged");
}
var root=Path.Combine(Path.GetTempPath(),"fronglet-hydrology-"+Guid.NewGuid().ToString("N"));
try
{
    var lib=new WorldLibrary(root);
    var profiles=MockProfiles();
    foreach(int version in new[]{1,2,3})
    {
        var initial=lib.Create("synthetic shoreline v"+version,new(){Seed=4317},profiles,version);
        string id=initial.Entry.Id;var w=initial.World;var orig=Digest(w.Terrain,w.Terrain.Plots);var rand=w.RandomState;
        w.Expand(true);w.Step(.1f,false);lib.Save(id,initial.Entry.Name,WorldSnapshots.Capture(w),profiles);
        var advanced=lib.Load(id);Need(advanced.World.Terrain.AlgorithmVersion==version&&advanced.World.Chunks.Count==10,"persisted expanded source");
        var backup=lib.ListBackups(id).Single();var rollback=lib.RestoreBackup(id,backup.BackupId);
        Need(rollback.World.Terrain.AlgorithmVersion==version&&rollback.World.Chunks.Count==9&&rollback.World.RandomState==rand&&Digest(rollback.World.Terrain,rollback.World.Terrain.Plots)==orig,"SQLite rollback changed water authority");
    }
}
finally {if(Directory.Exists(root))Directory.Delete(root,true);}
Console.WriteLine(JsonSerializer.Serialize(new{seeds=results,legacyHash,assertions,totalPairs,totalTests,wetSamples,drySamples,pinnedShoreSeams,broad,narrow,sqliteVersions=new[]{1,2,3}},new JsonSerializerOptions{WriteIndented=true}));
#endif
