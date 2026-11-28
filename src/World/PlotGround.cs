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
    private static readonly Color[] Greens=[new("#749c59"),new("#78a15d"),new("#7ba360"),new("#729b59")];
    public void Configure(SimulationWorld world,List<Plot> tiles,bool grid,Action<double> recordDraw)
    {_world=world;_tiles=tiles;_grid=grid;_recordDraw=recordDraw;QueueRedraw();}
    public override void _Draw()
    {
        long start=Stopwatch.GetTimestamp();
        foreach(var tile in _tiles)
        {
            Vector2 a=new(tile.X*20,tile.Y*20);Vector2[] ground=[a,a+new Vector2(20,0),a+new Vector2(20,20),a+new Vector2(0,20)];
            var corners=ground.Select(PixelWorld.ToScreen).ToArray();
            if(!_world.Terrain.Plots.Contains(new(tile.X+1,tile.Y)))DrawColoredPolygon([corners[1],corners[2],corners[2]+new Vector2(0,9),corners[1]+new Vector2(0,9)],new Color("#6c6649"));
            if(!_world.Terrain.Plots.Contains(new(tile.X,tile.Y+1)))DrawColoredPolygon([corners[2],corners[3],corners[3]+new Vector2(0,9),corners[2]+new Vector2(0,9)],new Color("#8d7c50"));
            uint hash=PlotTerrain.Hash(_world.Settings.Seed,tile.X,tile.Y);DrawColoredPolygon(corners,Greens[hash%4]);
            var polygons=_world.Terrain.WaterPolygons(tile);
            foreach(var polygon in polygons)
            {
                Vector2[] water=polygon.Select(p=>PixelWorld.ToScreen(new(p.X,p.Y))).ToArray();if(water.Length<3)continue;
                DrawColoredPolygon(water,new Color("#5d99a3"));
                for(int i=0;i<polygon.Length;i++)
                {
                    var p=polygon[i];var q=polygon[(i+1)%polygon.Length];
                    bool tileEdge=(p.X==q.X && (p.X==a.X || p.X==a.X+20)) || (p.Y==q.Y && (p.Y==a.Y || p.Y==a.Y+20));
                    if(!tileEdge)DrawLine(water[i],water[(i+1)%water.Length],new Color("#a6bd9a"));
                }
            }
            if(_world.Terrain.WaterMask(tile)==15 && hash%4==0)DrawLine(PixelWorld.ToScreen(a+new Vector2(5,9)),PixelWorld.ToScreen(a+new Vector2(12,9)),new Color("#87b5b5"));
            else if(polygons.Length==0 && hash%9==0)
            {
                Vector2 tuft=PixelWorld.ToScreen(a+new Vector2(7,9));DrawLine(tuft,tuft+new Vector2(1,-2),new Color("#9aba76"));DrawLine(tuft+new Vector2(3,1),tuft+new Vector2(3,-2),new Color("#9aba76"));
                if(hash%13==0)DrawRect(new(tuft+new Vector2(1,-3),new(2,2)),new Color("#e9dba2"));
            }
            Color edge=new(1,1,.8f,_grid?.16f:.018f);DrawLine(corners[0],corners[1],edge);DrawLine(corners[0],corners[3],edge);
        }
        _recordDraw?.Invoke(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }
}
