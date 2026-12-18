using System.Numerics;
using Fronglet.Props.GroundCover;
using Fronglet.Simulation;
namespace Fronglet.World;

// Classifies a whole decorative footprint against physical geometry, not a second coastline function.
internal sealed class Hd2dWorldGroundCoverField(PlotTerrain terrain) : IMeadowSurface
{
    public bool Supports(Vector2 p,float radius,bool water)
    {
        Plot c=PlotTerrain.At(p);
        if(!terrain.Plots.Contains(c)||terrain.IsWater(p)!=water)return false;
        int n=PlotTerrain.Size;float r2=radius*radius;
        for(int z=(int)MathF.Floor((p.Y-radius)/n);z<=(int)MathF.Floor((p.Y+radius)/n);z++)
        for(int x=(int)MathF.Floor((p.X-radius)/n);x<=(int)MathF.Floor((p.X+radius)/n);x++){
            Plot t=new(x,z);
            if(!terrain.Plots.Contains(t)){
                Vector2 nearest=Vector2.Clamp(p,new(x*n,z*n),new((x+1)*n,(z+1)*n));
                if(Vector2.DistanceSquared(p,nearest)<=r2)return false;continue;
            }
            if(CutsShore(t,p,r2,terrain.WaterPolygons(t)))return false;
        }
        return true;
    }
    // Consume every actual clipped polygon; opposite water corners are two independent triangles.
    internal static bool CutsShore(Plot tile,Vector2 p,float radiusSquared,Vector2[][] polygons)
    {
        foreach(var poly in polygons)for(int i=0;i<poly.Length;i++){
            Vector2 a=poly[i],b=poly[(i+1)%poly.Length];
            if(!Hd2dWorldLightingRules.IsShoreEdge(tile,a,b))continue;
            Vector2 d=b-a;float k=Math.Clamp(Vector2.Dot(p-a,d)/d.LengthSquared(),0,1);
            if(Vector2.DistanceSquared(p,a+k*d)<=radiusSquared)return true;
        }
        return false;
    }
}
