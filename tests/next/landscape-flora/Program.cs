using Fronglet.Props.LandscapeFlora;
using Fronglet.Props.Catalogue;
using Fronglet.Simulation;
using System.Security.Cryptography;
using System.Numerics;

int checks=0;
void Need(bool yes,string msg){if(!yes)throw new InvalidDataException(msg);checks++;}
var signatures=new HashSet<string>();var stamps=new Dictionary<FloraKey,FloraStamp>();
int min=10000,max=0,allBytes=0;
for(int id=0;id<FloraKey.Capacity;id++){
 var key=new FloraKey((FloraFamily)(id/4),id%4);
 var plant=FloraGenerator.Build(key);var tile=FloraStamp.Bake(plant);stamps[key]=tile;
 Need(plant.Surfaces.Length==4&&plant.Materials.Length==4,"material slots");
 Need(plant.TriangleCount is >60 and <=512, "triangle cap: "+plant.TriangleCount);
 foreach(var s in plant.Surfaces){
  Need(s.Positions.Length==s.Indices.Length && s.Positions.Length==s.Normals.Length,"packed topology");
  for(int j=0;j<s.Indices.Length;j+=3){var a=s.Positions[s.Indices[j]];var b=s.Positions[s.Indices[j+1]];var c=s.Positions[s.Indices[j+2]];
   var n=Vector3.Cross(b-a,c-a);if(!float.IsFinite(n.LengthSquared())||Vector3.Dot(n,s.Normals[s.Indices[j]])<=1e-10f)throw new Exception("inverted/degenerate face");}
 }
 Need(tile.Rgba.Where((b,i)=>i%4==3&&b!=0).Count()>120,"empty footprint");
 Need(!Enumerable.Range(0,tile.Width).Any(x=>tile.Contains(x,0)||tile.Contains(x,tile.Height-1)),"top/bottom clipping");
 Need(!Enumerable.Range(0,tile.Height).Any(y=>tile.Contains(0,y)||tile.Contains(tile.Width-1,y)),"side clipping");
 Need(tile.Rgba.SequenceEqual(FloraStamp.Bake(FloraGenerator.Build(key)).Rgba),"nondeterministic stamp");
 Need(signatures.Add(Convert.ToHexString(SHA256.HashData(tile.Rgba))),"duplicate sibling or family");
 Need(plant.Bounds.Min.Y>-.006f && plant.Bounds.Max.Y<(key.Tree?.53f:.19f),"root or scale bounds");
 var origin=plant.Bounds.Min;Need(origin.X<0&&origin.Z<0,"root outside plant");
 min=Math.Min(min,plant.TriangleCount);max=Math.Max(max,plant.TriangleCount);allBytes+=tile.Rgba.Length;
}
// Different kinds are not recolored clones: compare binary silhouettes, independent of RGB.
var masks=stamps.ToDictionary(k=>k.Key,v=>v.Value.Rgba.Where((_,i)=>i%4==3).Select(a=>a!=0).ToArray());
double worst=0;
for(int f=0;f<6;f++)for(int g=f+1;g<6;g++)if(f/3==g/3){
 var a=masks[new((FloraFamily)f,0)];var b=masks[new((FloraFamily)g,0)];
 double iou=a.Zip(b).Count(p=>p.First&&p.Second)/(double)a.Zip(b).Count(p=>p.First||p.Second);
 worst=Math.Max(worst,iou);Need(iou<.84,"near-identical cross-species silhouette "+f+"/"+g+": "+iou);
}
int wetAlder=0,dryAlder=0;
for(uint i=0;i<1000;i++){
  uint val=unchecked(i*2654435761u);
  if(FloraGenerator.Choose(true,val,true,(int)i,0,4317).Family==FloraFamily.SilverAlder)wetAlder++;
  if(FloraGenerator.Choose(true,val,false,(int)i,0,4317).Family==FloraFamily.SilverAlder)dryAlder++;
}
Need(wetAlder>dryAlder+300,"habitat control");
var world=new SimulationWorld(new(){Seed=4317,Mode="mock",StartWithEgg=false,InitialPopulation=2,AutosaveEnabled=false});
var plants=world.Props.Where(p=>p.Kind is "tree" or "bush").ToArray();
foreach(var p in plants){
  var h=FloraGenerator.Identity(4317,p.Id,out var x,out var y,out var generated);
  Need(generated && new Plot(x,y).Center==p.Position,"canonical birth position");
  var h2=FloraGenerator.Identity(4317,new Guid(p.Id.ToByteArray()),out int x2,out int y2,out bool generated2);
  Need(h==h2&&x2==x&&y2==y&&generated2,"identity replay");
}
Need(plants.Length>=80,"real fixture population");
Console.WriteLine($"FLORA_MODEL_OK checks={checks} variants={signatures.Count} triangles={min}..{max} rgbaBytes={allBytes} maxSilhouetteIoU={worst:0.000} realPlants={plants.Length} wetAlder={wetAlder} dryAlder={dryAlder}");
