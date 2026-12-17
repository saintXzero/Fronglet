using System.Numerics;
using System.Text.Json;
using Fronglet.Simulation;
using L=Fronglet.World.Hd2dWorldLightingRules;
int checks=0,edges=0,endpoints=0,axisFalse=0;
void Need(bool v,string why){if(!v)throw new Exception(why);checks++;}
var world=new SimulationWorld(new(){Seed=4317,Mode="mock",StartWithEgg=false,InitialPopulation=2});
foreach(int version in new[]{1,2}){
    world.Terrain.AlgorithmVersion=version;
    var before=JsonSerializer.SerializeToUtf8Bytes(WorldSnapshots.Capture(world));var seed=world.RandomState;
    var cache=new Dictionary<Vector2,float>();
    foreach(var tile in world.Terrain.Plots)
    foreach(var poly in world.Terrain.WaterPolygons(tile))for(int i=0;i<poly.Length;i++){
        var a=poly[i];var b=poly[(i+1)%poly.Length];var mid=(a+b)*.5f;
        if(!L.IsShoreEdge(tile,a,b)){
            if(a!=b)axisFalse++;
            continue;
        }
        edges++;Need(L.Shore(world.Terrain,mid)>.999f,"actual clipped water-land line reaches wet shore");
        foreach(var p in new[]{a,b}){
            var val=L.Shore(world.Terrain,p);Need(val is >=0 and <=1,"finite shoreline blend");
            if(cache.TryGetValue(p,out float prior)){Need(prior==val,"shared endpoint has identical blend across neighbors");endpoints++;}
            cache[p]=val;
        }
    }
    Need(seed==world.RandomState&&before.SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(WorldSnapshots.Capture(world))),"visual sampling did not change v"+version+" simulation/RNG");
}
Need(edges>20&&endpoints>20&&axisFalse>50,"exercise actual coast and interior tessellation across both terrain algorithms");
Need(L.Daylight(0)==0&&L.Daylight(.5)==1&&L.Daylight(1)==0,"day/night extremes");
Need(L.ContactStrength(0)==1&&L.ContactStrength(12)==.5f&&L.ContactStrength(24)==0&&L.ContactStrength(90)==0&&L.ContactStrength(float.NaN)==0,"height-limited local contact");
var ray=Vector3.Normalize(new Vector3(1,-.42f,.12f));
bool Pane(Vector3 c,Vector3 n,Vector3 r,out Vector3 ctr,out Vector3 x,out Vector3 z)=>
    L.ProjectPane(c,n,new(.03f,.025f),r,.0028f,Vector2.Zero,new(.6f,.6f),out ctr,out x,out z);
Need(Pane(new(0,.09f,.30f),-Vector3.UnitX,ray,out var ctr,out var x,out var z),"actual inward daylight hits inside room");
Need(MathF.Abs(ctr.Y-.0028f)<1e-5f&&ctr.X>0&&x.LengthSquared()>0&&z.LengthSquared()>0,"quad lies on receiver and has positive area");
Need(!Pane(new(0,.09f,.3f),Vector3.UnitX,ray,out _,out _,out _),"back-facing window dark");
Need(!Pane(new(0,.09f,.3f),-Vector3.UnitX,Vector3.UnitX,out _,out _,out _),"grazing/horizontal ray rejected");
Need(!Pane(new(0,.09f,.6f),-Vector3.UnitX,ray,out _,out _,out _),"spill beyond footprint rejected");
Need(!Pane(new(float.NaN,.09f,.3f),-Vector3.UnitX,ray,out _,out _,out _),"invalid evidence suppressed");
Need(!L.IsShoreEdge(new(0,0),new(0,2),new(0,15))&&L.IsShoreEdge(new(0,0),new(10,0),new(10,20)),"shared outer boundary ≠ centered axial shoreline");
Console.WriteLine($"FRONGLET_LIGHT_RULES_OK checks={checks} true_shore_edges={edges} shared_endpoints={endpoints} ignored_cell_edges={axisFalse}");
int startChecks=checks;
var options=Fronglet.World.Hd2dEffectsOptions.FromArgs([]);
Need(options.Label=="balanced"&&options.ContactLimit==40&&options.WindowLimit==16&&options.ShaftLimit==6&&options.FogCap<.05f,"budget chosen explicitly, no model/pixel parameters");
var simple=Fronglet.World.Hd2dEffectsOptions.FromArgs(["--hd2d-light-quality=simple"]);
Need(simple.ContactLimit+simple.WindowLimit+simple.ShaftLimit==0&&simple.FogCap==0,"simple carries no soft-effect batches");
var plus=Fronglet.World.Hd2dEffectsOptions.FromArgs(["--hd2d-light-quality=enhanced","--hd2d-light-disable=contact,depth"]);
Need(plus.ContactLimit==0&&plus.WindowLimit==24&&plus.ShaftLimit==12&&plus.FogCap==0,"disable mask independent");
foreach(string[] bad in new string[][]{["--hd2d-light-quality=auto"],["--hd2d-light-quality="],["--hd2d-light-quality=simple","--hd2d-light-quality=balanced"],
    ["--hd2d-light-disable=contact,contact"],["--hd2d-light-disable=depth","--hd2d-light-disable=window"],["--hd2d-light-disable=model"]}){
    bool rejected=false;try{Fronglet.World.Hd2dEffectsOptions.FromArgs(bad);}catch(FormatException){rejected=true;}Need(rejected,"ambiguous or unknown settings rejected");
}
var src=new Vector3(0,.14f,.30f);var normal=-Vector3.UnitX;Vector2 clear=new(.028f,.039f);
bool Pass(Vector3 n,Vector2 h,float depth,Vector3 r,out Fronglet.World.Hd2dApertureLight next)=>
    Fronglet.World.Hd2dWorldEffectsMath.Project(src,n,h,depth,r,.0029f,Vector2.Zero,new(.6f,.6f),out next);
Need(Pass(normal,clear,.03f,ray,out var beam),"through both external + internal reveal of a west pane");
Need(MathF.Abs(beam.Start.X-.03f)<1e-5f&&MathF.Abs(beam.End.Y-.0029f)<1e-5f,"starts at actual interior wall face; ends on receiver");
Need(Pass(normal,clear,.02f,ray,out var thinner)&&thinner.Across.Length()>beam.Across.Length()&&thinner.Spread.Length()>beam.Spread.Length(),"increased reveal removes rays near their jamb and sill");
foreach(var incoming in new[]{ray,Vector3.Normalize(new(.78f,-.5f,-.32f)),Vector3.Normalize(new(.8f,-.54f,.27f))}){
    Need(Pass(normal,clear,.03f,incoming,out var target),"oblique opening remains to sample");
    // Inverse-cast all four floor corners through BOTH faces of the actual hole.
    foreach(int side in new[]{-1,1})foreach(int corner in new[]{-1,1})foreach(float wall in new[]{0f,.03f}){
        var pt=target.End+side*target.Across+corner*target.Spread;
        var hit=pt+incoming*((wall-pt.X)/incoming.X);
        Need(MathF.Abs(hit.Z-src.Z)<=clear.X+1e-6f&&MathF.Abs(hit.Y-src.Y)<=clear.Y+1e-6f,"actual reverse ray clears aperture at both planes");
    }
}
foreach(var tuple in new[]{(normal,clear,0f,ray),(normal,clear,float.NaN,ray),(normal,clear,.03f,Vector3.Normalize(new(-1,-1,.1f))),
    (normal,new Vector2(.0001f,.01f),.03f,ray),(normal,clear,.03f,ray*2),(Vector3.UnitY,clear,.03f,ray),
    (normal,new Vector2(.01f,.0009f),.03f,ray),(normal,clear,.15f,Vector3.Normalize(new(.25f,-.25f,.9f)))}){
    Need(!Pass(tuple.Item1,tuple.Item2,tuple.Item3,tuple.Item4,out _),"missing/grazing/opaque/degenerate evidence rejected");
}
Console.WriteLine($"FRONGLET_APERTURE_REVEAL_RULES_OK checks={checks-startChecks}");
