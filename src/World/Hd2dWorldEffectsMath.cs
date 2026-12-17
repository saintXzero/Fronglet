using System.Numerics;

namespace Fronglet.World;

[Flags]
internal enum Hd2dEffectLayer { None=0,Contact=1,Window=2,Shafts=4,Depth=8,All=15 }
internal enum Hd2dEffectQuality { Simple,Balanced,Enhanced }

internal readonly record struct Hd2dEffectsOptions(Hd2dEffectQuality Quality,Hd2dEffectLayer Layers)
{
    internal static Hd2dEffectsOptions FromArgs(IEnumerable<string> args)
    {
        const string q="--hd2d-light-quality=",e="--hd2d-light-disable=";
        Hd2dEffectQuality quality=Hd2dEffectQuality.Balanced;
        Hd2dEffectLayer disabled=0;bool gotQ=false,gotE=false;
        foreach(var arg in args){
            if(arg.StartsWith(q,StringComparison.Ordinal)){
                if(gotQ)throw new FormatException("Duplicate HD2D light quality.");
                gotQ=true;quality=arg[q.Length..] switch{"simple"=>Hd2dEffectQuality.Simple,"balanced"=>Hd2dEffectQuality.Balanced,"enhanced"=>Hd2dEffectQuality.Enhanced,_=>throw new FormatException("HD2D light quality must be simple, balanced or enhanced.")};
            }
            if(arg.StartsWith(e,StringComparison.Ordinal)){
                if(gotE)throw new FormatException("Duplicate HD2D effect mask.");
                gotE=true;foreach(string part in arg[e.Length..].Split(',')){
                    var layer=part switch{"contact"=>Hd2dEffectLayer.Contact,"window"=>Hd2dEffectLayer.Window,"shafts"=>Hd2dEffectLayer.Shafts,"depth"=>Hd2dEffectLayer.Depth,_=>throw new FormatException("Unknown HD2D layer: "+part)};
                    if((disabled&layer)!=0)throw new FormatException("Duplicate HD2D layer.");
                    disabled|=layer;
                }
            }
        }
        return new(quality,Hd2dEffectLayer.All&~disabled);
    }
    internal bool Has(Hd2dEffectLayer layer)=>(Layers&layer)!=0;
    internal string Label=>Quality switch{Hd2dEffectQuality.Simple=>"simple",Hd2dEffectQuality.Balanced=>"balanced",Hd2dEffectQuality.Enhanced=>"enhanced",_=>throw new ArgumentOutOfRangeException(nameof(Quality))};
    internal int ContactLimit=>!Has(Hd2dEffectLayer.Contact)?0:Quality switch{Hd2dEffectQuality.Simple=>0,Hd2dEffectQuality.Balanced=>40,_=>64};
    internal int WindowLimit=>!Has(Hd2dEffectLayer.Window)?0:Quality switch{Hd2dEffectQuality.Simple=>0,Hd2dEffectQuality.Balanced=>16,_=>24};
    internal int ShaftLimit=>!Has(Hd2dEffectLayer.Shafts)?0:Quality switch{Hd2dEffectQuality.Simple=>0,Hd2dEffectQuality.Balanced=>6,_=>12};
    internal float FogCap=>!Has(Hd2dEffectLayer.Depth)?0:Quality switch{Hd2dEffectQuality.Simple=>0,Hd2dEffectQuality.Balanced=>.045f,_=>.075f};
}

internal readonly record struct Hd2dApertureLight(Vector3 Start,Vector3 End,Vector3 Across,Vector3 Spread,float HalfHeight);

internal static class Hd2dWorldEffectsMath
{
    // Metres. A beam must clear both parallel faces of the same hole. A late cut to a visible wall
    // is not a new hole: this reader consumes the immutable physical, mullion-excluded aperture.
    internal static bool Project(Vector3 outer,Vector3 outward,Vector2 half,float wallDepth,Vector3 incoming,
        float floorY,Vector2 low,Vector2 high,out Hd2dApertureLight beam)
    {
        beam=default;
        if(!float.IsFinite(outer.X+outer.Y+outer.Z+outward.X+outward.Y+outward.Z+incoming.X+incoming.Y+incoming.Z+
            half.X+half.Y+wallDepth+floorY+low.X+low.Y+high.X+high.Y)||Math.Abs(outward.Y)>.001f||
            !float.IsFinite(incoming.LengthSquared())||!float.IsFinite(outward.LengthSquared())||
            Math.Abs(outward.LengthSquared()-1)>.003f||Math.Abs(incoming.LengthSquared()-1)>.003f||
            half.X<=.001f||half.Y<=.001f||half.X>.31f||half.Y>.31f||wallDepth is <.001f or >.15f||
            incoming.Y>=-.08f||low.X>=high.X||low.Y>=high.Y)return false;
        float inc=-Vector3.Dot(incoming,outward);
        if(inc<.12f)return false;
        var along=Vector3.Normalize(Vector3.Cross(Vector3.UnitY,outward));var travel=incoming*(wallDepth/inc);
        float dx=Vector3.Dot(travel,along),dy=travel.Y;
        // Intersect the actual inner pane bounds with its outer opening translated along the ray.
        float x0=Math.Max(-half.X,-half.X+dx),x1=Math.Min(half.X,half.X+dx),
              y0=Math.Max(-half.Y,-half.Y+dy),y1=Math.Min(half.Y,half.Y+dy);
        if(x1-x0<.003f||y1-y0<.003f)return false;
        // Small symmetric inset belongs to the visual patch, not a change to the architectural data.
        var start=outer-outward*wallDepth+along*((x0+x1)*.5f)+Vector3.UnitY*((y0+y1)*.5f);
        float hy=(y1-y0)*.46f;
        if(start.Y-hy<=floorY+.001f)return false;
        var end=start+incoming*((floorY-start.Y)/incoming.Y);
        var across=along*((x1-x0)*.46f);
        var spread=new Vector3(-incoming.X/incoming.Y*hy,0,-incoming.Z/incoming.Y*hy);
        if(Vector3.Cross(across,spread).LengthSquared()<1e-10f)return false;
        for(int i=0;i<4;i++){var p=end+((i&1)==0?-across:across)+((i&2)==0?-spread:spread);
            if(p.X<low.X+.021f||p.X>high.X-.021f||p.Z<low.Y+.021f||p.Z>high.Y-.021f)return false;}
        beam=new(start,end,across,spread,hy);return true;
    }
    internal static float SoftDay(double phase)
    {
        if(!double.IsFinite(phase))return 0;
        var d=Hd2dWorldLightingRules.Daylight(phase);return d*d*(3-2*d);
    }
}
