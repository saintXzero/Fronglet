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
