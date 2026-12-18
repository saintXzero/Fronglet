using System.Numerics;

namespace Fronglet.Simulation;

/// <summary>A real polygon edge facing dry ground, in the same XY units used by movement.</summary>
public readonly record struct ShoreEdge(Vector2 A, Vector2 B, Vector2 LandwardNormal);
/// <summary>Wet distances are negative. Fetch measures uninterrupted wetted footprint, not simulated depth.</summary>
public readonly record struct ShoreSample(bool HasShore,float SignedDistance,Vector2 LandwardNormal,float Fetch);

public sealed partial class PlotTerrain
{
    public const int NaturalWaterVersion=3;
    public const float ShoreSearchRadius=3*Size, MaxFetch=8*Size;
    private readonly Dictionary<Plot,float> _naturalSamples=[];
    private readonly Dictionary<Plot,ShoreEdge[]> _shoreEdges=[];

    // A watershed patch has dry margins. Within it a sinuous feeder joins a small spring
    // basin to a lobed lake. Everything is a function of global lattice position and seed:
    // neither loaded neighbors nor their generation order choose shoreline positions.
    private float NaturalCorner(Plot grid)
    {
        if(_naturalSamples.TryGetValue(grid,out float saved))return saved;
        const int W=76,H=54;
        int rx=(int)MathF.Floor(grid.X/(float)W), ry=(int)MathF.Floor(grid.Y/(float)H);
        int sx=rx*W,sy=ry*H;
        uint key=Hash(unchecked(seed^0x314621B),rx,ry);
        float Pick(int n)=>(Hash(unchecked((int)key),n,127)&65535)/65535f;
        Vector2 p=new(grid.X-sx,grid.Y-sy);
        // Keep the 1-chunk starter pond visible; variation in other patches need not
        // reproduce the same compass direction or the same horizontal basin aspect.
        if(ry!=0 && (key&1)!=0)p.Y=H-p.Y;
        if(rx!=0 && (key&2)!=0)p.X=W-p.X;
        Vector2 spring=new(13+5*Pick(1),10+4*Pick(2));
        Vector2 lake=new(52+6*Pick(3),27+7*Pick(4));
        float angle=(Pick(5)-.5f)*.85f,c=MathF.Cos(angle),s=MathF.Sin(angle);
        Vector2 q=p-lake;
        Vector2 l=new(c*q.X+s*q.Y,-s*q.X+c*q.Y);
        float Basin(Vector2 v,float a,float b)=>((v.X*v.X/(a*a)+v.Y*v.Y/(b*b))-1)*Math.Min(a,b)*.5f;
        float rxLake=7.8f+4.4f*Pick(6), ryLake=5.1f+2.7f*Pick(7);
        float bank=SmoothNoise(grid.X*.21f+13,grid.Y*.21f-11)*.85f+SmoothNoise(grid.X*.077f,grid.Y*.077f)*1.25f;
        float main=Basin(l,rxLake,ryLake);
        float lobe=Basin(l-new Vector2(rxLake*.49f,-ryLake*.47f),rxLake*.69f,ryLake*.76f);
        float pond=Basin(p-spring,3.8f+Pick(8)*1.6f,2.4f+Pick(9)*1.4f);
        // One guaranteed contiguous path from spring to lake: the local axis is monotonic.
        float t=Math.Clamp((p.X-spring.X)/(lake.X-spring.X),0,1);
        float bend=MathF.Sin(MathF.Tau*t)*(2.4f+4*Pick(10))+MathF.Sin(MathF.PI*t)*(Pick(11)-.5f)*5;
        float riverY=spring.Y+(lake.Y-spring.Y)*t+bend;
        Vector2 target=new(spring.X+(lake.X-spring.X)*t,riverY);
        float channel=Vector2.Distance(p,target)-(1.2f+.38f*t+.32f*MathF.Sin(3.1f*t+Pick(12)*3));
        float value=Math.Min(Math.Min(main,lobe)+bank,Math.Min(pond+bank*.37f,channel+bank*.18f));
        _naturalSamples[grid]=value;
        return value;
    }

    private Vector2 NaturalCross(Vector2 a,Vector2 b)
    {
        // Canonical endpoint order, including for tiles visited in reverse. Quantize to
        // exact binary world units to keep both meshes bit-identical along shared edges.
        if(a.X>b.X || a.X==b.X && a.Y>b.Y)(a,b)=(b,a);
        float fa=NaturalCorner(At(a)),fb=NaturalCorner(At(b));
        float k=Math.Clamp(MathF.Round(256f*fa/(fa-fb)),1f,255f)/256f;
        return a+(b-a)*k;
    }

    /// <summary>Only true shores, never the outline of a wet plot or a chunk seam.
    /// No PRNG, no allocation on cached cell reads. Geometry remains valid across expansion.</summary>
    public IReadOnlyList<ShoreEdge> ShoreEdges(Plot tile)
    {
        if(!Plots.Contains(tile))return Array.Empty<ShoreEdge>();
        if(_shoreEdges.TryGetValue(tile,out var edges))return edges;
        List<ShoreEdge>? found=null;
        foreach(var poly in WaterPolygons(tile))
        for(int i=0;i<poly.Length;i++)
        {
            Vector2 a=poly[i],b=poly[(i+1)%poly.Length],v=b-a;
            if(v.LengthSquared()<1e-8f || a.X==b.X&&(a.X==tile.X*Size||a.X==(tile.X+1)*Size)
                || a.Y==b.Y&&(a.Y==tile.Y*Size||a.Y==(tile.Y+1)*Size))continue;
            Vector2 landward=Vector2.Normalize(new Vector2(v.Y,-v.X));
            (found??=[]).Add(new(a,b,landward));
        }
        return _shoreEdges[tile]=found?.ToArray()??[];
    }

    /// <summary>Bounded setup-time query for scenery and wave anchors; do not call per-fragment.
    /// Off-map points have no shore. At distances beyond the search band the distance saturates.</summary>
    public ShoreSample SampleShore(Vector2 p)
    {
        if(!float.IsFinite(p.X)||!float.IsFinite(p.Y))return new(false,ShoreSearchRadius,default,0);
        Plot origin=At(p);
        if(!Plots.Contains(origin))return new(false,ShoreSearchRadius,default,0);
        bool wet=IsWater(p);
        float nearest=ShoreSearchRadius*ShoreSearchRadius;
        Vector2 normal=default,anchor=default;
        for(int y=-3;y<=3;y++)for(int x=-3;x<=3;x++)
        foreach(var e in ShoreEdges(new(origin.X+x,origin.Y+y)))
        {
            Vector2 d=e.B-e.A;
            Vector2 point=e.A+d*Math.Clamp(Vector2.Dot(p-e.A,d)/d.LengthSquared(),0,1);
            float ds=Vector2.DistanceSquared(p,point);
            if(ds>=nearest)continue;
            nearest=ds;normal=e.LandwardNormal;anchor=point;
        }
        float signed=(wet?-1:1)*MathF.Sqrt(nearest);
        if(normal==default)return new(false,signed,default,0);
        // Three waterward rays estimate usable breadth. A long narrow channel should
        // not become a breaking-wave lake just because a ray can see far downstream.
        float Reach(Vector2 dir)
        {
            float last=0;
            for(float travel=2;travel<=MaxFetch;travel+=4)
            {
                Vector2 v=anchor+dir*travel;
                if(!Plots.Contains(At(v))||!IsWater(v))return last;
                last=travel;
            }
            return MaxFetch;
        }
        Vector2 inward=-normal,side=new(-inward.Y,inward.X);
        float fetch=Math.Min(Reach(inward),Math.Min(Reach(.8660254f*inward+.5f*side),Reach(.8660254f*inward-.5f*side)));
        return new(true,signed,normal,fetch);
    }
}
