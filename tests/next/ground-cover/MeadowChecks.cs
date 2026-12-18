#if FRONGLET_MEADOW_TESTS
using System.Numerics;
using System.Text.Json;
using Fronglet.Props.GroundCover;
using Fronglet.Simulation;
using Fronglet.World;

int checks=0;void Require(bool v,string label){if(!v)throw new Exception(label);Console.WriteLine("PASS "+label);checks++;}
int seed=4317;
var w=new SimulationWorld(new(){Seed=seed,Mode="mock",StartWithEgg=false,InitialPopulation=2});
foreach(int version in new[]{1,2}){
    w.Terrain.AlgorithmVersion=version;
    var state=JsonSerializer.SerializeToUtf8Bytes(WorldSnapshots.Capture(w));var rng=w.RandomState;
    var field=new Hd2dWorldGroundCoverField(w.Terrain);List<Sprig> all=[];ulong digest=0;
    foreach(var ch in w.Chunks.OrderBy(c=>c.Y).ThenBy(c=>c.X)){
        var a=MeadowV1.Generate(seed,ch.X,ch.Y,560,380,field);var b=MeadowV1.Generate(seed,ch.X,ch.Y,560,380,field);
        Require(a.SequenceEqual(b),$"v{version} seed replay at {ch.X},{ch.Y}");
        Require(a.Count(s=>s.Water)<=MeadowV1.MaxRipplesPerChunk&&a.Count(s=>!s.Water)<=MeadowV1.MaxTuftsPerChunk,$"v{version} upload bounds at {ch.X},{ch.Y}");
        Require(a.All(s=>{var p=s.Position;return p.X>=ch.X*560&&p.X<(ch.X+1)*560&&p.Y>=ch.Y*380&&p.Y<(ch.Y+1)*380;}),
            $"v{version} crop to authoritative chunk at {ch.X},{ch.Y}");
        ulong h=MeadowV1.Begin(ch.X,ch.Y);foreach(var s in a)h=MeadowV1.Fold(h,s);digest^=h;all.AddRange(a);
    }
    Require(all.Any(s=>s.Water)&&all.Any(s=>!s.Water)&&all.DistinctBy(s=>(s.X4,s.Z4)).Count()==all.Count,$"v{version} unique dry and wet placement across non-multiple chunk dimensions");
    bool independentCheck=true;foreach(var s in all)for(int j=0;j<20;j++){
        // Independent point-in-surface checks around the full authored geometry envelope.
        float theta=j*MathF.Tau/20;var p=s.Position+new Vector2(MathF.Cos(theta),MathF.Sin(theta))*(s.Water?5.8f:5.5f);
        independentCheck&=w.Terrain.Plots.Contains(PlotTerrain.At(p))&&w.Terrain.IsWater(p)==s.Water;
    }
    Require(independentCheck,$"v{version} independent sampled extent avoids water/land and void");
    var edge=w.Terrain.Plots.First(t=>!w.Terrain.Plots.Contains(t with{X=t.X-1})&&!w.Terrain.IsWater(t.Center));
    Require(!field.Supports(new(edge.X*20+.1f,edge.Y*20+10),1,false),$"v{version} even partial footprint over void is excluded");
    Require(w.RandomState==rng&&state.SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(WorldSnapshots.Capture(w))),$"v{version} snapshot and simulation RNG remain unchanged");
    Console.WriteLine($"version={version} tufts={all.Count(s=>!s.Water)} ripples={all.Count(s=>s.Water)} unblockedDigest={digest:x16}");
}
// Production water supports opposite wet corners; the current map seed needn't contain either saddle.
Plot tile=new(0,0);Vector2 a0=new(0,0),b0=new(20,0),c0=new(20,20),d0=new(0,20);
Vector2 ab=(a0+b0)/2,bc=(b0+c0)/2,cd=(c0+d0)/2,da=(d0+a0)/2,mid=new(10,10);
foreach(Vector2[][] split in new Vector2[][][]{[[a0,ab,da],[c0,cd,bc]],[[b0,bc,ab],[d0,da,cd]]}){
    Require(Hd2dWorldGroundCoverField.CutsShore(tile,mid,8*8,split),"a disc spanning a real diagonal in this separated saddle is excluded");
    Require(!Hd2dWorldGroundCoverField.CutsShore(tile,mid,3*3,split),"middle of a separated saddle is not a fabricated joined shoreline");
    var far=(split[1][1]+split[1][2])/2;
    Require(Hd2dWorldGroundCoverField.CutsShore(tile,far,.1f,split),"second disjoint polygon is not ignored");
}
Require(!Hd2dWorldGroundCoverField.CutsShore(tile,ab,2,[[a0,b0,c0,d0]]),"shared full-water tile border is not a shoreline");
var surface=new Hd2dWorldGroundCoverField(w.Terrain);
var sample=MeadowV1.Generate(seed,1,1,560,380,surface);
Require(!sample.SequenceEqual(MeadowV1.Generate(seed+1,1,1,560,380,surface)),"cosmetic seed changes recipe with same physical field");
var spots=sample.Where(s=>!s.Water).Select(s=>s.Position).ToArray();
Require(spots.Select(p=>(p.X%20,p.Y%20)).Distinct().Count()>60,"no alignment to a repeating plot-centre lattice");
var p0=new Vector2(560,380);float seam=Math.Abs(MeadowV1.MeadowWeight(seed,p0-new Vector2(.01f,0))-MeadowV1.MeadowWeight(seed,p0+new Vector2(.01f,0)));
Require(seam<.001f,"continuous meadow colour/density field across actual chunk border");
Console.WriteLine($"FRONGLET_MEADOW_RULES_OK checks={checks} bothSyntheticSplitMasksTested=true");

#endif
