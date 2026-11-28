using Godot;
using Fronglet.Simulation;
using System.Diagnostics;

namespace Fronglet.World;

/// <summary>Retains canvas commands for unchanged chunks. Expansion redraws only changed chunks and their shared edges.</summary>
public partial class PlotGround : Node2D
{
    public bool Grid {get;private set;}
    public int LastRebuiltChunks {get;private set;}
    public int ChunkCount=>_chunks.Count;
    public double LastRefreshMilliseconds {get;private set;}
    public double LastDrawMilliseconds {get;private set;}
    private SimulationWorld? _world;
    private int _algorithm;
    private int _plotCount;
    private readonly Dictionary<ChunkCoordinate,PlotChunkGround> _chunks=[];
    private readonly Dictionary<ChunkCoordinate,int> _revisions=[];
    public void Sync(SimulationWorld world,bool grid)
    {
        long start=Stopwatch.GetTimestamp();
        bool reset=_world!=world || Grid!=grid || _algorithm!=world.Terrain.AlgorithmVersion;
        bool unknownChange=!reset && _plotCount!=world.Terrain.Plots.Count && world.Chunks.All(c=>_revisions.GetValueOrDefault(c,-1)==world.Terrain.ChunkRevisions.GetValueOrDefault(c));
        _world=world;Grid=grid;_algorithm=world.Terrain.AlgorithmVersion;LastRebuiltChunks=0;LastDrawMilliseconds=0;
        var dirty=new HashSet<ChunkCoordinate>();
        foreach(var c in world.Chunks)
        {
            if(reset || unknownChange || !_chunks.ContainsKey(c) || _revisions.GetValueOrDefault(c,-1)!=world.Terrain.ChunkRevisions.GetValueOrDefault(c))
            {
                dirty.Add(c);
            }
        }
        foreach(var c in _chunks.Keys.Where(c=>!world.Chunks.Contains(c)).ToArray()){_chunks[c].QueueFree();_chunks.Remove(c);_revisions.Remove(c);}
        int columns=SimulationWorld.ChunkWidth/PlotTerrain.Size,rows=SimulationWorld.ChunkHeight/PlotTerrain.Size;
        foreach(var c in dirty)
        {
            if(!_chunks.TryGetValue(c,out var node)){node=new PlotChunkGround();_chunks[c]=node;AddChild(node);}
            var tiles=new List<Plot>(columns*rows);
            for(int y=0;y<rows;y++)for(int x=0;x<columns;x++){Plot p=new(c.X*columns+x,c.Y*rows+y);if(world.Terrain.Plots.Contains(p))tiles.Add(p);}
            tiles.Sort((a,b)=>(a.X+a.Y).CompareTo(b.X+b.Y));node.Configure(world,tiles,grid,ms=>LastDrawMilliseconds+=ms);
            _revisions[c]=world.Terrain.ChunkRevisions.GetValueOrDefault(c);LastRebuiltChunks++;
        }
        _plotCount=world.Terrain.Plots.Count;LastRefreshMilliseconds=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }
}

public partial class PlotChunkGround : Node2D
{
    private SimulationWorld _world=null!;
    private List<Plot> _tiles=[];
    private bool _grid;
    private Action<double>? _recordDraw;
    private static readonly Color GrassDark=new("#60864d"),GrassLight=new("#86a75f");
    private static float Patch(int seed,float x,float y,int scale)
    {
        int xx=(int)MathF.Floor(x/scale),yy=(int)MathF.Floor(y/scale);float fx=x/scale-xx,fy=y/scale-yy;
        fx=fx*fx*(3-2*fx);fy=fy*fy*(3-2*fy);
        float Value(int a,int b)=>(PlotTerrain.Hash(seed,a,b)%1000)/999f;
        return Mathf.Lerp(Mathf.Lerp(Value(xx,yy),Value(xx+1,yy),fx),Mathf.Lerp(Value(xx,yy+1),Value(xx+1,yy+1),fx),fy);
    }
    public void Configure(SimulationWorld world,List<Plot> tiles,bool grid,Action<double> recordDraw)
    {_world=world;_tiles=tiles;_grid=grid;_recordDraw=recordDraw;QueueRedraw();}
    public override void _Draw()
    {
        long start=Stopwatch.GetTimestamp();
        foreach(var tile in _tiles)
        {
            Vector2 a=new(tile.X*20,tile.Y*20);Vector2[] ground=[a,a+new Vector2(20,0),a+new Vector2(20,20),a+new Vector2(0,20)];
            var corners=ground.Select(PixelWorld.ToScreen).ToArray();
            if(!_world.Terrain.Plots.Contains(new(tile.X+1,tile.Y)))
            {DrawColoredPolygon([corners[1],corners[2],corners[2]+new Vector2(0,11),corners[1]+new Vector2(0,11)],new Color("#4c5940"));DrawLine(corners[1]+new Vector2(0,4),corners[2]+new Vector2(0,4),new Color("#6d7150"),2);}
            if(!_world.Terrain.Plots.Contains(new(tile.X,tile.Y+1)))
            {DrawColoredPolygon([corners[2],corners[3],corners[3]+new Vector2(0,11),corners[2]+new Vector2(0,11)],new Color("#85784e"));DrawLine(corners[2]+new Vector2(0,5),corners[3]+new Vector2(0,5),new Color("#a08b59"));}
            uint hash=PlotTerrain.Hash(_world.Settings.Seed,tile.X,tile.Y);
            float patch=Patch(_world.Settings.Seed,tile.X,tile.Y,7)*.65f+Patch(_world.Settings.Seed+19,tile.X,tile.Y,3)*.35f;
            Color GroundColor(int x,int y)=>GrassDark.Lerp(GrassLight,Patch(_world.Settings.Seed,x,y,7)*.65f+Patch(_world.Settings.Seed+19,x,y,3)*.35f);
            Color grass=GroundColor(tile.X,tile.Y);
            DrawPolygon(corners,[grass,GroundColor(tile.X+1,tile.Y),GroundColor(tile.X+1,tile.Y+1),GroundColor(tile.X,tile.Y+1)]);
            var polygons=_world.Terrain.WaterPolygons(tile);
            foreach(var polygon in polygons)
            {
                Vector2[] water=polygon.Select(p=>PixelWorld.ToScreen(new(p.X,p.Y))).ToArray();if(water.Length<3)continue;
                DrawColoredPolygon(water,new Color("#397e8a").Lerp(new Color("#58999e"),Patch(91,tile.X,tile.Y,8)));
                for(int i=0;i<polygon.Length;i++)
                {
                    var p=polygon[i];var q=polygon[(i+1)%polygon.Length];
                    bool tileEdge=(p.X==q.X && (p.X==a.X || p.X==a.X+20)) || (p.Y==q.Y && (p.Y==a.Y || p.Y==a.Y+20));
                    if(!tileEdge)
                    {
                        DrawLine(water[i]+new Vector2(0,1),water[(i+1)%water.Length]+new Vector2(0,1),new Color("#315f59"),2);
                        DrawLine(water[i],water[(i+1)%water.Length],new Color("#bab986"),2);
                        DrawLine(water[i]-new Vector2(0,1),water[(i+1)%water.Length]-new Vector2(0,1),new Color("#8eab70"));
                    }
                }
            }
            if(polygons.Length==0 && hash%4==0)
            {
                Vector2 tuft=PixelWorld.ToScreen(a+new Vector2(4+hash%11,5+(hash/7)%9));
                Color blade=grass.Lightened(.09f);DrawLine(tuft,tuft+new Vector2(0,-2),blade);DrawLine(tuft+new Vector2(2,0),tuft+new Vector2(3,-2),blade);
                DrawRect(new(tuft+new Vector2(-4,2),new(3,1)),grass.Darkened(.04f));
                if(patch>.55f&&hash%11==0)
                {Color flower=hash%3==0?new("#cfab8c"):new("#e8d59a");DrawRect(new(tuft+new Vector2(0,-3),new(2,2)),flower);DrawRect(new(tuft+new Vector2(5,0),new(1,1)),flower);}
            }
            if(polygons.Length>0&&polygons.Length<3&&_world.Terrain.CanWalk(tile.Center)&&hash%5==0)
            {
                Vector2 reed=PixelWorld.ToScreen(new(tile.Center.X,tile.Center.Y));
                DrawLine(reed,reed+new Vector2(-2,-6),new Color("#506b3d"));DrawLine(reed+new Vector2(2,0),reed+new Vector2(3,-5),new Color("#82904e"));DrawRect(new(reed+new Vector2(-3,-7),new(2,2)),new Color("#ad8e54"));
            }
            if(_grid){Color edge=new(1,1,.8f,.2f);DrawLine(corners[0],corners[1],edge);DrawLine(corners[0],corners[3],edge);}
        }
        _recordDraw?.Invoke(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }
}
