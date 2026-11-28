using System.Numerics;

namespace Fronglet.Simulation;

public readonly record struct Plot(int X, int Y)
{
    public Vector2 Center => new((X + .5f) * PlotTerrain.Size, (Y + .5f) * PlotTerrain.Size);
}

/// <summary>Square logical plots; diagonal shore textures are sampled from the same straight shoreline as physics.</summary>
public sealed class PlotTerrain(int seed)
{
    public const int Size = 20;
    public HashSet<Plot> Plots { get; } = [];
    public static Plot At(Vector2 point) => new((int)MathF.Floor(point.X / Size), (int)MathF.Floor(point.Y / Size));
    public static uint Hash(int seed, int x, int y)
    {
        uint h = unchecked((uint)seed ^ (uint)x * 374761393u ^ (uint)y * 668265263u);
        h = (h ^ (h >> 13)) * 1274126177u; return h ^ (h >> 16);
    }
    public bool IsWater(Vector2 p)
    {
        float offset = seed % 7 * Size;
        // Deliberately straight diamond-edged ponds, never curved rivers or bridges.
        return MathF.Abs(p.X - (1120 + offset)) + MathF.Abs(p.Y - (560 + seed%3*Size)) < 140
            || MathF.Abs(p.X - (420 + seed%4*Size)) + MathF.Abs(p.Y - (860 + seed%3*Size)) < 80;
    }
    public bool CanWalk(Vector2 p) => float.IsFinite(p.X) && float.IsFinite(p.Y) && Plots.Contains(At(p)) && !IsWater(p);
    public int WaterMask(Plot tile)
    {
        Vector2 origin = new(tile.X * Size, tile.Y * Size);
        Vector2[] corners = [origin, origin + new Vector2(Size,0), origin + new Vector2(Size,Size), origin + new Vector2(0,Size)];
        int mask = 0; for(int i=0;i<4;i++) if(IsWater(corners[i])) mask |= 1 << i; return mask;
    }
    public void GenerateChunk(ChunkCoordinate chunk, ISet<ChunkCoordinate> active)
    {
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
            Plots.Add(new(gx,gy));
        }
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
