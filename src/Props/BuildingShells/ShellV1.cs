using System.Collections.Immutable;
using System.Numerics;
using Fronglet.Props.Catalogue;

namespace Fronglet.Props.BuildingShells;

// Distinct, original optional shell, never a reinterpretation of a frozen catalogue recipe.
// Positions are source logical X/Z + projected rise, matching Registry.Local.
public enum ShellFace { North, East, South, West }
public readonly record struct Solid(float X,float Z,float Width,float Depth,
    float BottomL,float BottomR,float TopL,float TopR,string Paint);
public sealed record ShellGroup(string Role, ShellFace? Face, bool IsRoof, ImmutableArray<Solid> Solids);
public readonly record struct Aperture(ShellFace Face,float Along,float Width,float Bottom,float Top,string Kind);
public static class ShellV1
{
    public const string Revision="fronglet.shell.four-facades.v1";
    public const float Sill=2, Height=22, Ridge=32;
    public static bool Supports(string kind)=>kind is "house" or "town_hall" or "workshop" or "restaurant";
    // The west opening retains the original catalogue's two window-centre lines.
    public static readonly ImmutableArray<Aperture> Openings=[
        new(ShellFace.West,30,16,7,18,"window"),new(ShellFace.East,13,12,8,17,"window"),
        new(ShellFace.North,25,11,8,17,"window"),new(ShellFace.South,24,14,0,18,"door")];

    public static ImmutableArray<ShellGroup> Create(string kind)
    {
        if(!Supports(kind))throw new ArgumentOutOfRangeException(nameof(kind));
        string wood=kind switch{"town_hall"=>"#876744","restaurant"=>"#60483b",_=>"#694f3d"};
        string plaster=kind switch{"workshop"=>"#95a098","restaurant"=>"#cfbda3",_=>"#d5c9ab"};
        string slate=kind switch{"town_hall"=>"#566e67","workshop"=>"#556772","restaurant"=>"#936751",_=>"#817363"};
        var groups=ImmutableArray.CreateBuilder<ShellGroup>();
        var sole=ImmutableArray.CreateBuilder<Solid>();
        var jamb=ImmutableArray.CreateBuilder<Solid>();
        foreach(var ap in Openings)
        {
            var a=ImmutableArray.CreateBuilder<Solid>();
            void Bar(ImmutableArray<Solid>.Builder target,float along,float width,float low,float high,string paint)
            {
                (float x,float z,float w,float d)=ap.Face switch {
                    ShellFace.North=>(along,0f,width,2f),ShellFace.South=>(along,58f,width,2f),
                    ShellFace.West=>(0f,along,2f,width),_=>(58f,along,2f,width)};
                target.Add(new(x,z,w,d,low,low,high,high,paint));
            }
            // N/S own the four corners; side faces occupy only [2,58].
            float start=ap.Face is ShellFace.North or ShellFace.South?0:2, end=60-start;
            float left=ap.Along,right=ap.Along+ap.Width;
            Bar(sole,start,left-start-1,0,Sill,wood);
            Bar(ap.Kind=="door"?jamb:sole,left-1,1,0,Sill,"#d4ad72");        // jamb position remains legible at sill
            Bar(sole,left,ap.Width,0,ap.Kind=="door"?.5f:Sill,ap.Kind=="door"?"#a67f58":"#a6beb2");
            Bar(ap.Kind=="door"?jamb:sole,right,1,0,Sill,"#d4ad72");
            Bar(sole,right+1,end-right-1,0,Sill,wood);
            Bar(a,start,2,Sill,Height,wood);
            Bar(a,start+2,left-1-start-2,Sill,Height-2,plaster);
            Bar(a,left-1,1,Sill,Height-2,wood);
            Bar(a,right,1,Sill,Height-2,wood);
            Bar(a,right+1,end-2-right-1,Sill,Height-2,plaster);
            Bar(a,end-2,2,Sill,Height,wood);
            if(ap.Kind=="window") {
                Bar(a,left,ap.Width,Sill,ap.Bottom-1,plaster);
                Bar(a,left,ap.Width,ap.Bottom-1,ap.Bottom,wood);
                Bar(a,left+ap.Width*.5f-.55f,1.1f,ap.Bottom,ap.Top,wood);
            }
            Bar(a,left,ap.Width,ap.Top,ap.Top+1,wood);
            if(ap.Top+1<Height-2)Bar(a,left,ap.Width,ap.Top+1,Height-2,plaster);
            Bar(a,start+2,end-start-4,Height-2,Height,wood);
            if(ap.Face is ShellFace.North or ShellFace.South){
                float z=ap.Face==ShellFace.North?0:58;
                a.Add(new(0,z,30,2,Height,Height,Height,Ridge,plaster));
                a.Add(new(30,z,30,2,Height,Height,Ridge,Height,plaster));
            }
            groups.Add(new("wall."+ap.Face,ap.Face,false,a.ToImmutable()));
        }
        groups.Add(new("sills",null,false,sole.ToImmutable()));
        groups.Add(new("door-mark",null,false,jamb.ToImmutable()));
        // Opaque pitched sections with eaves no farther than 1.5 units past the footprint.
        foreach(bool left in new[]{true,false}){
            float x=left?-1.5f:30,lo=left?Height-.5f:Ridge,hi=left?Ridge:Height-.5f;
            groups.Add(new(left?"roof.left":"roof.right",null,true,
                [new(x,-1.5f,31.5f,63,lo,hi,lo+2,hi+2,slate)]));
        }
        return groups.ToImmutable();
    }

    public static bool TryBed(string kind,int index,Vector2 position,out Vector2 ground,out float rise)
    {
        ground=default;rise=0;
        if(!((kind=="house" && index==0)||(kind=="town_hall" && index is >=0 and <3)))return false;
        var pieces=(kind=="house"?Registry.Rooms[0]:Registry.Rooms[1]).Pieces;
        var p=pieces[index];ground=position+new Vector2(-10+p.Rect.X+p.Rect.Width*.5f,-10+p.Rect.Z+p.Rect.Depth*.5f);
        rise=p.Rise;return true;
    }
}
// Hysteresis in both camera range and angular tests. No camera state leaks into gameplay.
public sealed class CutawayV1
{
    public bool Inspecting { get; private set; }
    public float RoofOpen { get; private set; }
    readonly bool[] near=new bool[4]; readonly float[] amount=new float[4];
    public float Open(ShellFace face)=>amount[(int)face];
    public void Advance(float zoom,float distance,Vector2 cameraBack,float dt,bool reducedMotion)
    {
        bool eligible=float.IsFinite(zoom)&&float.IsFinite(distance)&&distance>=0;
        Inspecting=eligible&&(Inspecting?zoom>=1.13f&&distance<=1.65f:zoom>=1.32f&&distance<=1.40f);
        float smoothing=reducedMotion?1:1-MathF.Exp(-12*Math.Clamp(float.IsFinite(dt)?dt:0,0,.15f));
        float filter(float current,bool on){float target=on?1:0;float r=current+(target-current)*smoothing;return MathF.Abs(r-target)<.005f?target:r;}
        RoofOpen=filter(RoofOpen,Inspecting);
        if(cameraBack.LengthSquared()>1e-8f)cameraBack=Vector2.Normalize(cameraBack);else cameraBack=Vector2.Zero;
        for(int i=0;i<4;i++) {
            float dot=(ShellFace)i switch {ShellFace.North=>-cameraBack.Y,ShellFace.East=>cameraBack.X,
                ShellFace.South=>cameraBack.Y,_=>-cameraBack.X};
            near[i]=Inspecting&&dot>(near[i]?.10f:.20f);
            amount[i]=filter(amount[i],near[i]);
        }
    }
}
