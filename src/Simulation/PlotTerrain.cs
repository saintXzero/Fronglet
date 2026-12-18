using System.Numerics;

namespace Fronglet.Simulation;

public readonly record struct Plot(int X, int Y)
{
    public Vector2 Center => new((X + .5f) * PlotTerrain.Size, (Y + .5f) * PlotTerrain.Size);
}

/// <summary>Square logical plots. The persisted terrain version selects the shoreline used by both rendering and physics.</summary>
public sealed partial class PlotTerrain(int seed)
{
    public const int Size = 20;
    public HashSet<Plot> Plots { get; } = [];
    private int _algorithmVersion=2;
    private readonly Dictionary<Plot,int> _waterMasks=[];
    private readonly Dictionary<Plot,Vector2[][]> _waterPolygons=[];
    public Dictionary<ChunkCoordinate,int> ChunkRevisions {get;}=[];
    public long Revision {get;private set;}
    public int AlgorithmVersion
    {
        get=>_algorithmVersion;
        set
        {
            if(value is <1 or >NaturalWaterVersion)throw new InvalidDataException("Unsupported terrain algorithm version.");
            if(value==_algorithmVersion)return;
            _algorithmVersion=value;_waterMasks.Clear();_waterPolygons.Clear();_naturalSamples.Clear();_shoreEdges.Clear();Revision++;
        }
    }
    public static Plot At(Vector2 point) => new((int)MathF.Floor(point.X / Size), (int)MathF.Floor(point.Y / Size));
    public static uint Hash(int seed, int x, int y)
    {
        uint h = unchecked((uint)seed ^ (uint)x * 374761393u ^ (uint)y * 668265263u);
        h = (h ^ (h >> 13)) * 1274126177u; return h ^ (h >> 16);
    }
    public bool IsWater(Vector2 p)
    {
        if(!float.IsFinite(p.X)||!float.IsFinite(p.Y))return false;
        if(AlgorithmVersion==1)return LegacyWater(p);
        Plot tile=At(p);int mask=WaterMask(tile);
        if(mask==0)return false;if(mask==15)return true;
        foreach(var polygon in WaterPolygons(tile))if(Contains(polygon,p))return true;
        return false;
    }
    private bool LegacyWater(Vector2 p)=>MathF.Abs(p.X-(1120+seed%7*Size))+MathF.Abs(p.Y-(560+seed%3*Size))<140
        ||MathF.Abs(p.X-(420+seed%4*Size))+MathF.Abs(p.Y-(860+seed%3*Size))<80;
    public bool CanWalk(Vector2 p) => float.IsFinite(p.X) && float.IsFinite(p.Y) && Plots.Contains(At(p)) && !IsWater(p);
    public int WaterMask(Plot tile)
    {
        if(_waterMasks.TryGetValue(tile,out int cached))return cached;
        Vector2 origin = new(tile.X * Size, tile.Y * Size);
        Vector2[] corners = [origin, origin + new Vector2(Size,0), origin + new Vector2(Size,Size), origin + new Vector2(0,Size)];
        int mask = 0; for(int i=0;i<4;i++) if(AlgorithmVersion==NaturalWaterVersion?NaturalCorner(At(corners[i]))<0:AlgorithmVersion==1?LegacyWater(corners[i]):WetCorner(corners[i]/Size)) mask |= 1 << i;
        _waterMasks[tile]=mask;return mask;
    }
    public Vector2[][] WaterPolygons(Plot tile)
    {
        if(_waterPolygons.TryGetValue(tile,out var cached))return cached;
        Vector2 origin=new(tile.X*Size,tile.Y*Size);
        Vector2[] corners=[origin,origin+new Vector2(Size,0),origin+new Vector2(Size,Size),origin+new Vector2(0,Size)];
        Vector2[][] polygons;
        if(AlgorithmVersion==1)
        {
            var lakes=new List<Vector2[]>();
            foreach(var lake in new[]{(Center:new Vector2(1120+seed%7*Size,560+seed%3*Size),Radius:140f),(Center:new Vector2(420+seed%4*Size,860+seed%3*Size),Radius:80f)})
            {
                Vector2 c=lake.Center;float r=lake.Radius;
                var clipped=ClipRectangle([c+new Vector2(0,-r),c+new Vector2(r,0),c+new Vector2(0,r),c+new Vector2(-r,0)],origin,origin+new Vector2(Size,Size));
                float twiceArea=0;for(int i=0;i<clipped.Length;i++){var a=clipped[i];var b=clipped[(i+1)%clipped.Length];twiceArea+=a.X*b.Y-a.Y*b.X;}
                if(clipped.Length>=3 && MathF.Abs(twiceArea)>.01f)lakes.Add(clipped);
            }
            polygons=lakes.ToArray();
        }
        else
        {
            int mask=WaterMask(tile);
            Vector2 Edge(int i,int j)=>AlgorithmVersion==NaturalWaterVersion?NaturalCross(corners[i],corners[j]):(corners[i]+corners[j])*.5f;
            if(mask==0)polygons=[];
            else if(mask==15)polygons=[corners];
            else if(mask is 5 or 10)
            {
                var separated=new List<Vector2[]>();
                for(int i=0;i<4;i++)if((mask&(1<<i))!=0)separated.Add([corners[i],Edge(i,(i+1)%4),Edge(i,(i+3)%4)]);
                polygons=separated.ToArray();
            }
            else
            {
                var boundary=new List<Vector2>();
                for(int i=0;i<4;i++)
                {
                    int next=(i+1)%4;bool wet=(mask&(1<<i))!=0,nextWet=(mask&(1<<next))!=0;
                    if(wet)boundary.Add(corners[i]);
                    if(wet!=nextWet)boundary.Add(Edge(i,next));
                }
                polygons=[boundary.ToArray()];
            }
        }
        _waterPolygons[tile]=polygons;return polygons;
    }
    private bool WetCorner(Vector2 p)
    {
        float shift=seed%7;
        static float Ellipse(Vector2 p,float x,float y,float rx,float ry)
            =>(p.X-x)*(p.X-x)/(rx*rx)+(p.Y-y)*(p.Y-y)/(ry*ry)-1;
        float lakeA=Math.Min(Ellipse(p,57+shift,27+seed%3,8.2f,5.7f),Ellipse(p,63+shift,30+seed%3,5.1f,4.5f));
        lakeA=Math.Min(lakeA,Ellipse(p,56+shift,32+seed%3,4.0f,3.5f));
        float lakeB=Math.Min(Ellipse(p,21+seed%4,43+seed%3,5.4f,3.2f),Ellipse(p,25+seed%4,41+seed%3,3.4f,3.9f));
        float ripple=SmoothNoise(p.X/3,p.Y/3)*.19f+SmoothNoise(p.X/7+31,p.Y/7-17)*.16f;
        return Math.Min(lakeA,lakeB)+ripple<0;
    }
    private float SmoothNoise(float x,float y)
    {
        int ix=(int)MathF.Floor(x),iy=(int)MathF.Floor(y);float tx=x-ix,ty=y-iy;
        tx=tx*tx*(3-2*tx);ty=ty*ty*(3-2*ty);
        float H(int a,int b)=>(Hash(seed,a,b)&0xffff)/32767.5f-1;
        return (H(ix,iy)*(1-tx)+H(ix+1,iy)*tx)*(1-ty)+(H(ix,iy+1)*(1-tx)+H(ix+1,iy+1)*tx)*ty;
    }
    private static bool Contains(Vector2[] polygon,Vector2 point)
    {
        bool inside=false;
        for(int i=0,j=polygon.Length-1;i<polygon.Length;j=i++)
        {
            var a=polygon[i];var b=polygon[j];
            if((a.Y>point.Y)!=(b.Y>point.Y)&&point.X<(b.X-a.X)*(point.Y-a.Y)/(b.Y-a.Y)+a.X)inside=!inside;
        }
        return inside;
    }
    private static Vector2[] ClipRectangle(Vector2[] polygon,Vector2 min,Vector2 max)
    {
        var points=polygon.ToList();
        for(int edge=0;edge<4;edge++)
        {
            var source=points;points=[];if(source.Count==0)break;
            bool Inside(Vector2 p)=>edge switch{0=>p.X>=min.X,1=>p.X<=max.X,2=>p.Y>=min.Y,_=>p.Y<=max.Y};
            Vector2 Intersect(Vector2 a,Vector2 b)
            {
                float t=edge switch{0=>(min.X-a.X)/(b.X-a.X),1=>(max.X-a.X)/(b.X-a.X),2=>(min.Y-a.Y)/(b.Y-a.Y),_=>(max.Y-a.Y)/(b.Y-a.Y)};
                return Vector2.Lerp(a,b,t);
            }
            for(int i=0;i<source.Count;i++)
            {
                Vector2 a=source[i],b=source[(i+1)%source.Count];bool first=Inside(a),second=Inside(b);
                if(first)points.Add(a);if(first!=second)points.Add(Intersect(a,b));
            }
        }
        return points.ToArray();
    }
    public void GenerateChunk(ChunkCoordinate chunk, ISet<ChunkCoordinate> active)
    {
        bool changed=false;
        int columns = SimulationWorld.ChunkWidth / Size, rows = SimulationWorld.ChunkHeight / Size;
        for(int y=0;y<rows;y++) for(int x=0;x<columns;x++)
        {
            int gx=chunk.X*columns+x, gy=chunk.Y*rows+y;
            int west=1+(int)(Hash(seed,gy/3,17)%3), north=1+(int)(Hash(seed,23,gx/3)%3);
            int east=1+(int)(Hash(seed,gy/4,31)%3), south=1+(int)(Hash(seed,41,gx/4)%3);
            if(!active.Contains(new(chunk.X-1,chunk.Y)) && x<west) continue;
            if(!active.Contains(new(chunk.X+1,chunk.Y)) && x>=columns-east) continue;
            if(!active.Contains(new(chunk.X,chunk.Y-1)) && y<north) continue;
            if(!active.Contains(new(chunk.X,chunk.Y+1)) && y>=rows-south) continue;
            if(chunk.X==0 && chunk.Y==0 && x+y<8) continue;
            changed|=Plots.Add(new(gx,gy));
        }
        if(changed){Revision++;ChunkRevisions[chunk]=ChunkRevisions.GetValueOrDefault(chunk)+1;}
    }
}

public sealed class WorldProp(Guid id, string kind, Plot plot)
{
    public Guid Id { get; } = id;
    public string Kind { get; } = kind;
    public Vector2 Position { get; internal set; } = plot.Center;
    public bool Held { get; internal set; }
}

/// <summary>Render-time lift with spring pickup and acceleration under gravity on release.</summary>
public sealed class PickupMotion(Vector2 position,float initialHeight=0)
{
    public Vector2 Position { get; private set; } = position;
    public Vector2 Target { get; set; } = position;
    public float Height { get; private set; }=Math.Clamp(initialHeight,0,100);
    public float VerticalVelocity { get; private set; }
    public bool Held { get; private set; } = true;
    private bool _finishLiftBeforeDrop;
    public bool Settled => !Held && Height <= .01f && Vector2.DistanceSquared(Position, Target) < .04f;
    public void Release(Vector2 ground)
    {
        Target=ground;
        if(Height<14){_finishLiftBeforeDrop=true;return;}
        Held=false;VerticalVelocity=Math.Min(0,VerticalVelocity);
    }
    public void Step(float dt)
    {
        dt=Math.Clamp(dt,0,.05f);
        Position=Vector2.Lerp(Position,Target,1-MathF.Exp(-dt*18));
        if(Held)
        {
            float acceleration=(38-Height)*150-VerticalVelocity*24;
            VerticalVelocity+=acceleration*dt; Height+=VerticalVelocity*dt;
            if(_finishLiftBeforeDrop && Height>=32){Held=false;VerticalVelocity=0;_finishLiftBeforeDrop=false;}
        }
        else
        {
            VerticalVelocity-=420*dt; Height+=VerticalVelocity*dt;
            if(Height<0) { Height=0; VerticalVelocity=0; }
        }
    }
}
