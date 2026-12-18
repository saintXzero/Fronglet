using System.Numerics;
using System.Text.Json;
using Fronglet.Props.GroundCover;

// A vertical shore, diagonal shore and void are three different physical fixtures.
var dry=new Probe(false);var coast=new Probe(true);int checks=0;
void Need(bool valid,string name){if(!valid)throw new Exception(name);checks++;}
int seed=4317;
var one=SwardV2.Generate(seed,0,0,560,380,dry);
Need(one.SequenceEqual(SwardV2.Generate(seed,0,0,560,380,dry)),"same source");
Need(!one.SequenceEqual(SwardV2.Generate(4318,0,0,560,380,dry)),"different seed");
Need(!one.Any(s=>s.Water||SwardV2.Type(s)==SwardV2.Habit.Bank),"ordinary ground is not damp-bank grass");
var sorted=one.OrderBy(s=>SwardV2.Score(s)).ThenBy(s=>s.Z4).ThenBy(s=>s.X4);
Need(one.SequenceEqual(sorted),"LOD is ordered independently of terrain upload sequence");
Need(one.TakeWhile(s=>SwardV2.KeepFar(s)).SequenceEqual(one.Where(s=>SwardV2.KeepFar(s))),"low LOD is an exact prefix");
var dense=new List<int>();var counts=new int[4];int sparse=0,lush=0;
for(int ix=-2;ix<=2;ix++)for(int iy=-2;iy<=2;iy++){
    var chunk=SwardV2.Generate(seed,ix,iy,560,380,dry);
    Need(chunk.Length<=SwardV2.MaxPerStandardChunk,"chunk cap");Need(chunk.Select(s=>(s.X4,s.Z4)).Distinct().Count()==chunk.Length,"no duplicates");
    Need(chunk.All(s=>s.Position.X>=ix*560&&s.Position.X<(ix+1)*560&&s.Position.Y>=iy*380&&s.Position.Y<(iy+1)*380),"root ownership");
    int left=ix*560,top=iy*380;
    var a=SwardV2.Window(seed,left,top,279,380,dry);
    var b=SwardV2.Window(seed,left+279,top,281,380,dry);
    Need(chunk.ToHashSet().SetEquals(a.Concat(b)),"split/negative coordinates invariant");
    var c=SwardV2.Window(seed,left,top,560,177,dry);var d=SwardV2.Window(seed,left,top+177,560,203,dry);
    Need(chunk.ToHashSet().SetEquals(c.Concat(d)),"vertical uneven partition invariant");
    foreach(var s in chunk){counts[(int)SwardV2.Type(s)]++;Need(s.Tint<8&&s.Scale100>=74&&s.Scale100<=126,"range");}
    for(int y=0;y<4;y++)for(int x=0;x<4;x++)dense.Add(chunk.Count(s=>s.Position.X>=left+x*140&&s.Position.X<left+(x+1)*140&&s.Position.Y>=top+y*95&&s.Position.Y<top+(y+1)*95));
}
foreach(var s in SwardV2.Generate(seed,0,0,560,380,coast)){
    Need(coast.Supports(s.Position,SwardV2.Clearance(s),false),"footprint not on water or in void");
    if(SwardV2.Type(s)==SwardV2.Habit.Bank){counts[3]++;Need(s.Position.X<350,"east void edge incorrectly labelled bank");}
}
Need(counts.All(n=>n>0),"all four climate habits reached");
dense.Sort();sparse=dense[dense.Count/10];lush=dense[dense.Count*9/10];Need(lush>=sparse*2+2,"meadow cells are not spatially uniform");
var old=MeadowV1.Generate(seed,0,0,560,380,dry);
Need(old.SequenceEqual(MeadowV1.Generate(seed,0,0,560,380,dry)),"v1 remains separately callable");
Console.WriteLine(JsonSerializer.Serialize(new{checks,standardCap=SwardV2.MaxPerStandardChunk,controlTufts=old.Length,testTufts=one.Length,farTufts=one.Count(s=>SwardV2.KeepFar(s)),quadratP10=sparse,quadratP90=lush,habitCounts=counts,scope="25 chunks of dry test terrain plus shore and void fixtures"}));
sealed class Probe(bool coast):IMeadowSurface{
    public bool Supports(Vector2 p,float r,bool water){
        if(!coast)return !water;
        if(p.X+r>=530)return false; // a void beyond x=530, not water
        float d=(p.X+.27f*p.Y-290)/MathF.Sqrt(1+.27f*.27f);
        return water?d < -r:d>=r;
    }
}
