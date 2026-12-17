using System.Numerics;
using Fronglet.Simulation;

namespace Fronglet.World;

// Pure presentation math, all positions in authoritative world units. Never writes physics or consumes the world PRNG.
internal static class Hd2dWorldLightingRules
{
    internal const float ShoreWidth=13f;
    internal const int ContactCapacity=96, WindowCapacity=32, RoomQueryLimit=128;
    internal static float Daylight(double phase)
        =>Math.Clamp((MathF.Cos(((float)phase-.5f)*MathF.Tau)+.2f)/1.2f,0f,1f);
    internal static float ContactStrength(float lift) => float.IsFinite(lift)?Math.Clamp(1-lift/24f,0f,1f):0f;

    // Cell border segments are shared tessellation, NOT shores. For v1 this samples the exact clipped lakes,
    // for v2 the actual connected polygons (including the disjoint saddle cases).
    internal static bool IsShoreEdge(Plot tile, Vector2 a,Vector2 b)
    {
        int n=PlotTerrain.Size;
        return a!=b&&!(a.X==b.X&&(a.X==tile.X*n || a.X==(tile.X+1)*n))
            &&!(a.Y==b.Y&&(a.Y==tile.Y*n || a.Y==(tile.Y+1)*n));
    }
    internal static float Shore(PlotTerrain terrain, Vector2 p)
    {
        Plot centre=PlotTerrain.At(p);
        float squared=ShoreWidth*ShoreWidth;
        for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++){
            Plot tile=new(centre.X+x,centre.Y+z);
            if(!terrain.Plots.Contains(tile))continue;
            foreach(var poly in terrain.WaterPolygons(tile))for(int i=0;i<poly.Length;i++){
                var a=poly[i];var b=poly[(i+1)%poly.Length];if(!IsShoreEdge(tile,a,b))continue;
                var d=b-a;float k=Math.Clamp(Vector2.Dot(p-a,d)/d.LengthSquared(),0,1);
                squared=Math.Min(squared,Vector2.DistanceSquared(p,a+k*d));
            }
        }
        float t=1-MathF.Sqrt(squared)/ShoreWidth;return t*t*(3-2*t);
    }

    // Half-vectors define a projected parallelogram on XZ. Insets reject an aperture that would project
    // outside the actual receiver; never paint an adjacent room or spill outside its footprint.
    internal static bool ProjectPane(Vector3 c,Vector3 n,Vector2 half,Vector3 incoming,float floorY,
        Vector2 roomMin,Vector2 roomMax,out Vector3 centre,out Vector3 ax,out Vector3 az)
    {
        centre=ax=az=default;
        if(!float.IsFinite(c.X+c.Y+c.Z+n.X+n.Y+n.Z+incoming.X+incoming.Y+incoming.Z+half.X+half.Y+
            floorY+roomMin.X+roomMin.Y+roomMax.X+roomMax.Y)||half.X<=0||half.Y<=0||c.Y-half.Y<=floorY||
            incoming.Y>=-.08f||Vector3.Dot(n,incoming)>=-.1f)return false;
        Vector3 tangent=Vector3.Cross(Vector3.UnitY,n);
        if(tangent.LengthSquared()<.95f)return false;
        centre=c+incoming*((floorY-c.Y)/incoming.Y);
        ax=Vector3.Normalize(tangent)*(half.X*.92f);
        az=new Vector3(-incoming.X/incoming.Y*half.Y,0,-incoming.Z/incoming.Y*half.Y)*.92f;
        if(Vector3.Cross(ax,az).LengthSquared()<1e-10f)return false;
        for(int i=0;i<4;i++){var pt=centre+((i&1)==0?-ax:ax)+((i&2)==0?-az:az);
            if(pt.X<roomMin.X+.021f||pt.X>roomMax.X-.021f||pt.Z<roomMin.Y+.021f||pt.Z>roomMax.Y-.021f)return false;}
        return true;
    }
}
