using Godot;
using Fronglet.Simulation;
using NVector=System.Numerics.Vector2;

namespace Fronglet.World;

public partial class PixelWorld : Node2D
{
    public SimulationWorld World {get;set;}=null!;
    public Guid? Selected {get;set;}
    public Guid? SelectedBuilding {get;set;}
    public string? BuildingPreviewKind {get;set;}
    public bool FoodTool {get;set;}
    public bool TranslationEnabled {get;set;}
    public bool ShowGrid {get;set;}
    public float InterpolationAlpha {get;set;}=1;
    public bool Animate {get;set;}=true;
    public double LastTerrainRefreshMilliseconds=>_floor?.LastRefreshMilliseconds??0;
    public double LastTerrainDrawMilliseconds=>_floor?.LastDrawMilliseconds??0;
    public int LastRebuiltChunks=>_floor?.LastRebuiltChunks??0;
    public int TerrainChunkCount=>_floor?.ChunkCount??0;
    private static readonly Transform2D Projection=new(new Vector2(.85f,.42f),new Vector2(-.85f,.42f),new Vector2(650,10));
    public static Vector2 ToScreen(Vector2 point)=>Projection*point;
    public static Vector2 ToGround(Vector2 point)=>Projection.AffineInverse()*point;
    private readonly Dictionary<string,Texture2D> _art=[];
    private readonly Dictionary<Guid,Pose> _poses=[];
    private readonly List<RenderItem> _entities=[];
    private readonly StyleBoxFlat _bubble=new(){BgColor=new("#fff2c9"),BorderColor=new("#6b7152"),BorderWidthLeft=1,BorderWidthRight=1,BorderWidthTop=1,BorderWidthBottom=1,CornerRadiusTopLeft=3,CornerRadiusTopRight=3,CornerRadiusBottomLeft=3,CornerRadiusBottomRight=3};
    private PlotGround _floor=null!;
    private SimulationWorld? _renderedWorld;
    private long _terrainRevision=-1;
    private int _plots;
    private Guid? _held;
    private readonly record struct RenderItem(float Depth,Guid Id,Frong? Creature=null,WorldProp? Prop=null,BuildingState? Building=null);
    private sealed class Pose(NVector position)
    {
        public NVector Position=position;
        public float Walk,PeakHeight;
        public bool Moving,PendingStoneImpact;
        public int Direction=2;
        public PickupMotion? Lift;
    }
    public override void _Ready()
    {
        TextureFilter=TextureFilterEnum.Nearest;
        foreach(var art in PixelArt.Create())_art[art.Key]=art.Value;
        _floor=new PlotGround{ZIndex=-1};AddChild(_floor);Refresh();
    }
    public override void _ExitTree(){foreach(var texture in _art.Values.Distinct())texture.Dispose();_art.Clear();_bubble.Dispose();}
    private void Refresh()
    {
        if(_renderedWorld!=World){_poses.Clear();_held=null;_renderedWorld=World;}
        _floor.Sync(World,ShowGrid);
        _plots=World.Terrain.Plots.Count;_terrainRevision=World.Terrain.Revision;
    }
    public override void _Process(double delta)
    {
        if(_renderedWorld!=World || _plots!=World.Terrain.Plots.Count || _terrainRevision!=World.Terrain.Revision || _floor.Grid!=ShowGrid)Refresh();
        foreach(var f in World.Creatures)
        {
            if(!_poses.TryGetValue(f.Id,out var pose))_poses[f.Id]=pose=new(f.Position);
            UpdatePose(f.Id,pose,NVector.Lerp(f.PreviousPosition,f.Position,InterpolationAlpha),(float)delta,f.Held);
            if(f.IsDead)pose.Moving=false;
            else if(f.FaceTarget is {} target && pose.Lift==null)pose.Direction=Direction(target-pose.Position);
        }
        foreach(var prop in World.Props)
        {
            if(!_poses.TryGetValue(prop.Id,out var pose))_poses[prop.Id]=pose=new(prop.Position);
            UpdatePose(prop.Id,pose,prop.Position,(float)delta,prop.Held);
        }
        float sun=Math.Clamp(MathF.Cos(((float)World.DayPhase-.5f)*Mathf.Tau),-.7f,.7f);
        float night=Math.Clamp((-sun+.1f)/.8f,0,1);
        Modulate=new Color(1-.27f*night,1-.22f*night,1-.06f*night);
        QueueRedraw();
    }
    private static int Direction(NVector delta)
    {
        Vector2 screen=ToScreen(new(delta.X,delta.Y))-ToScreen(Vector2.Zero);
        return ((int)MathF.Round(MathF.Atan2(screen.Y,screen.X)/(MathF.PI/4))+8)%8;
    }
    private void UpdatePose(Guid id,Pose pose,NVector ground,float dt,bool held)
    {
        var old=pose.Position;
        if(pose.Lift!=null)
        {
            pose.Lift.Step(dt);pose.Position=pose.Lift.Position;pose.Moving=false;
            pose.PeakHeight=Math.Max(pose.PeakHeight,pose.Lift.Height);
            if(pose.PendingStoneImpact && !pose.Lift.Held && pose.Lift.Height<=.01f)
            {
                pose.PendingStoneImpact=false;World.ResolveStoneImpact(id,pose.PeakHeight);
            }
            if(pose.Lift.Settled)pose.Lift=null;
            return;
        }
        pose.Position=ground;NVector distance=ground-old;
        pose.Moving=Animate && distance.LengthSquared()>.00005f && !held;
        if(pose.Moving){pose.Walk+=distance.Length()*.32f;pose.Direction=Direction(distance);}
    }
    public Guid? Hit(Vector2 screen)
    {
        Guid? closest=null;float distance=225;
        foreach(var f in World.Creatures)
        {
            if(f.IsDead)continue;
            float d=BodyPoint(f.Id,f.Position).DistanceSquaredTo(screen);
            if(d<distance){distance=d;closest=f.Id;}
        }
        if(closest!=null)return closest;
        foreach(var prop in World.Props)
        {
            if(prop.Kind!="rock")continue;
            Vector2 anchor=BodyPoint(prop.Id,prop.Position)+new Vector2(0,9);
            if(!new Rect2(anchor-new Vector2(9.5f,13),new Vector2(19,13)).HasPoint(screen))continue;
            float d=BodyPoint(prop.Id,prop.Position).DistanceSquaredTo(screen);
            if(d<distance){distance=d;closest=prop.Id;}
        }
        if(closest!=null)return closest;
        foreach(var f in World.Creatures)
        {
            if(!f.IsDead)continue;
            Vector2 anchor=BodyPoint(f.Id,f.Position)+new Vector2(0,9);Vector2 size=f.DeathCause=="crushed"?new(25,7):new(24,12);
            if(new Rect2(anchor-new Vector2(size.X/2,size.Y),size+new Vector2(0,2)).HasPoint(screen))return f.Id;
        }
        return closest;
    }
    public Guid? HitTree(Vector2 screen)
    {
        Guid? result=null;float depth=float.MinValue;
        foreach(var p in World.Props)
        {
            if(p.Kind!="tree")continue;
            Vector2 anchor=ToScreen(new(p.Position.X,p.Position.Y));
            if(new Rect2(anchor-new Vector2(21,55),new Vector2(42,56)).HasPoint(screen) && p.Position.X+p.Position.Y>depth){result=p.Id;depth=p.Position.X+p.Position.Y;}
        }
        return result;
    }
    public Guid? HitBuilding(Vector2 screen)
    {
        Vector2 point=ToGround(screen);Guid? result=null;float depth=float.MinValue;
        foreach(var b in World.Buildings)
        {
            if(new Rect2(new(b.Position.X-10,b.Position.Y-10),new(b.WidthPlots*20,b.HeightPlots*20)).HasPoint(point) && b.Position.X+b.Position.Y>depth){result=b.Id;depth=b.Position.X+b.Position.Y;}
        }
        return result;
    }
    private Vector2 BodyPoint(Guid id,NVector fallback)
    {
        if(!_poses.TryGetValue(id,out var pose))return ToScreen(new(fallback.X,fallback.Y))-new Vector2(0,9);
        return ToScreen(new(pose.Position.X,pose.Position.Y))-new Vector2(0,9+(pose.Lift?.Height??0));
    }
    public bool StartPickup(Guid id)
    {
        if(World.Creatures.Find(f=>f.Id==id)?.IsDead==true || !World.BeginPickup(id))return false;
        NVector ground=World.Creatures.Find(f=>f.Id==id)?.Position??World.Props.Find(p=>p.Id==id)!.Position;
        if(!_poses.TryGetValue(id,out var pose))_poses[id]=pose=new(ground);
        pose.Lift=new(pose.Position,pose.Lift?.Height??0);pose.PeakHeight=pose.Lift.Height;pose.PendingStoneImpact=false;pose.Direction=2;_held=id;return true;
    }
    public void MovePickup(Vector2 ground)
    {
        if(_held is {} id && _poses.TryGetValue(id,out var pose) && pose.Lift!=null)pose.Lift.Target=new(ground.X,ground.Y);
    }
    public void DropPickup(Vector2 ground)
    {
        if(_held is not {} id)return;
        var target=World.ReleasePickup(id,new(ground.X,ground.Y));
        if(_poses.TryGetValue(id,out var pose))
        {
            pose.Lift?.Release(target);pose.PendingStoneImpact=World.Props.Find(p=>p.Id==id)?.Kind=="rock";
        }
        _held=null;
    }
    public override void _Draw()
    {
        if(_art.Count==0)return;
        foreach(var mark in World.BloodMarks)
        {
            Vector2 p=ToScreen(new(mark.Position.X,mark.Position.Y));
            DrawRect(new(p-new Vector2(3,1),new(3,2)),new Color("#995b51"));DrawRect(new(p+new Vector2(2,0),new(2,1)),new Color("#a56556"));
        }
        foreach(var food in World.Foods)
        {
            if(food.Portions<=0)continue;
            Vector2 p=ToScreen(new(food.Position.X,food.Position.Y));Shadow(p,new(5,2),.17f);
            var art=_art.GetValueOrDefault(food.Kind,_art["food"]);
            DrawTextureRect(art,new(p+new Vector2(-5,-8),new Vector2(10,8)),false);
        }
        _entities.Clear();
        foreach(var p in World.Props)if(_poses.TryGetValue(p.Id,out var pose))_entities.Add(new(pose.Lift?.Held==true?float.MaxValue:pose.Position.X+pose.Position.Y,p.Id,Prop:p));
        foreach(var f in World.Creatures)if(_poses.TryGetValue(f.Id,out var pose))_entities.Add(new(pose.Lift?.Held==true?float.MaxValue:pose.Position.X+pose.Position.Y-(f.IsDead?.1f:0),f.Id,Creature:f));
        foreach(var b in World.Buildings)_entities.Add(new(b.Position.X+b.Position.Y,b.Id,Building:b));
        _entities.Sort((a,b)=>a.Depth.CompareTo(b.Depth));
        foreach(var entity in _entities)
        {
            if(entity.Building is {} building){DrawBuilding(building);continue;}
            var pose=_poses[entity.Id];Vector2 anchor=ToScreen(new(pose.Position.X,pose.Position.Y));float height=pose.Lift?.Height??0;
            if(entity.Creature is {} f)DrawFrong(f,pose,anchor,height);else DrawProp(entity.Prop!,anchor,height);
        }
        if(BuildingPreviewKind!=null)
        {
            Vector2 ground=ToGround(GetGlobalMousePosition());var tile=PlotTerrain.At(new(ground.X,ground.Y));
            Vector2 origin=new(tile.X*20,tile.Y*20);bool valid=World.CanPlaceBuilding(BuildingPreviewKind,new(ground.X,ground.Y));
            var polygon=Footprint(origin,60,60);DrawColoredPolygon(polygon,valid?new Color(.9f,.86f,.55f,.35f):new Color(.9f,.35f,.25f,.35f));
            DrawClosed(polygon,valid?new Color("#eddfa1"):new Color("#d78062"));
        }
        else if(FoodTool)
        {
            var p=GetGlobalMousePosition();var ground=ToGround(p);
            DrawArc(p,8,0,Mathf.Tau,24,World.CanWalk(new(ground.X,ground.Y))?new Color("#fff0ae"):new Color("#e78a6c"),1);
        }
    }
    private void DrawProp(WorldProp prop,Vector2 anchor,float height)
    {
        Shadow(anchor,prop.Kind=="tree"?new(18,7):new(8,3),height>0?.1f:.17f);
        if(prop.Kind=="tree")
        {
            var tile=PlotTerrain.At(prop.Position);Vector2 top=new(tile.X*20,tile.Y*20);
            var basePlot=Footprint(top,20,20);DrawColoredPolygon(basePlot,new Color("#76975b"));
            if(World.DesignatedTrees.Contains(prop.Id))DrawClosed(basePlot,new Color("#f7c276"),2);
        }
        Vector2 size=prop.Kind=="tree"?new(44,57):prop.Kind=="rock"?new(19,13):new(17,12);
        DrawTextureRect(_art[prop.Kind],new(anchor-new Vector2(size.X/2,size.Y+height),size),false);
        if(prop.Kind=="tree" && World.DesignatedTrees.Contains(prop.Id))
        {
            DrawLine(anchor+new Vector2(8,-15),anchor+new Vector2(14,-23),new Color("#f0ca8f"),2);DrawRect(new(anchor+new Vector2(8,-24),new(7,4)),new Color("#d6dbc2"));
        }
    }
    private void DrawFrong(Frong f,Pose pose,Vector2 anchor,float height)
    {
        Shadow(anchor,new(7,2.7f),height>0?.13f:.2f);
        if(Selected==f.Id)DrawArc(anchor,11,0,Mathf.Tau,32,new Color("#f3df95"),1);
        if(f.IsDead)DrawCorpse(f,anchor);
        else
        {
            int frame=pose.Moving?1+(int)(pose.Walk/MathF.PI)%2:0;Vector2 size=f.Action=="sleep"?new(20,13):new(19,21);
            DrawTextureRect(_art[$"{f.Species}:{pose.Direction}:{frame}"],new(anchor-new Vector2(size.X/2,size.Y+height),size),false);
            if(f.Bleeding>0){DrawLine(anchor+new Vector2(2,-8-height),anchor+new Vector2(4,-5-height),new Color("#a94e48"),2);DrawRect(new(anchor+new Vector2(3,-3-height),new(2,2)),new Color("#b9584b"));}
            if(f.Action=="sleep")DrawString(ThemeDB.FallbackFont,anchor+new Vector2(7,-18-height),"z",HorizontalAlignment.Left,-1,10,new Color("#fff0bd"));
            if(f.SpeechUntil>World.Time && !string.IsNullOrWhiteSpace(f.LastSpeech))DrawBubble(anchor-new Vector2(0,29+height),TranslationEnabled?f.LastSpeech:"mrr-iaow?",TranslationEnabled);
        }
        if(Selected==f.Id)DrawString(ThemeDB.FallbackFont,anchor+new Vector2(-42,18),f.Name,HorizontalAlignment.Center,84,11,new Color("#fff0bd"));
    }
    private void DrawCorpse(Frong f,Vector2 anchor)
    {
        bool crushed=f.DeathCause=="crushed";Vector2 size=crushed?new(25,7):new(24,12);
        DrawTextureRect(_art[$"{f.Species}:2:0"],new(anchor-new Vector2(size.X/2,size.Y),size),false,new Color("#d1c6a6"));Color wound=new("#a24f46");
        if(crushed)
        {
            DrawRect(new(anchor+new Vector2(-11,-1),new(4,2)),wound);DrawRect(new(anchor+new Vector2(9,0),new(3,1)),wound);
            DrawLine(anchor+new Vector2(-5,-5),anchor+new Vector2(-2,-2),new Color("#675c42"));DrawLine(anchor+new Vector2(-5,-2),anchor+new Vector2(-2,-5),new Color("#675c42"));
        }
        else
        {
            DrawLine(anchor+new Vector2(1,-7),anchor+new Vector2(4,-3),wound,2);DrawLine(anchor+new Vector2(6,-6),anchor+new Vector2(8,-3),wound);
            DrawRect(new(anchor+new Vector2(4,0),new(4,1)),wound);
        }
    }
    private static Vector2[] Footprint(Vector2 origin,float width,float height)=>[ToScreen(origin),ToScreen(origin+new Vector2(width,0)),ToScreen(origin+new Vector2(width,height)),ToScreen(origin+new Vector2(0,height))];
    private void DrawClosed(Vector2[] points,Color color,float width=1)
    {for(int i=0;i<points.Length;i++)DrawLine(points[i],points[(i+1)%points.Length],color,width);}
    private void DrawBuilding(BuildingState building)
    {
        Vector2 origin=new(building.Position.X-10,building.Position.Y-10);float w=building.WidthPlots*20,h=building.HeightPlots*20;
        Vector2[] floor=Footprint(origin,w,h);Vector2 up=new(0,-22);
        DrawColoredPolygon([floor[0],floor[1],floor[1]+up,floor[0]+up],new Color("#bcb38a"));
        DrawColoredPolygon([floor[0],floor[3],floor[3]+up,floor[0]+up],new Color("#d3c49b"));
        DrawColoredPolygon(floor,new Color(building.Kind=="restaurant"?"#c4b285":"#b5a374"));
        for(int i=1;i<building.HeightPlots*3;i++)
        {
            float offset=i*h/(building.HeightPlots*3);DrawLine(ToScreen(origin+new Vector2(0,offset)),ToScreen(origin+new Vector2(w,offset)),new Color("#a8976b"));
        }
        DrawLine(floor[1]+up,floor[0]+up,new Color("#89724d"),3);DrawLine(floor[0]+up,floor[3]+up,new Color("#ab9164"),3);
        Vector2 center=origin+new Vector2(w*.5f,h*.5f);
        if(building.Kind=="house")
        {
            Furniture(origin+new Vector2(8,8),30,17,7,new Color("#8d704b"));DrawColoredPolygon(Footprint(origin+new Vector2(9,9),28,15),new Color("#77998a"));
            DrawColoredPolygon(Footprint(origin+new Vector2(10,10),7,13),new Color("#e8dcb4"));Furniture(origin+new Vector2(w-15,h-17),10,10,10,new Color("#a78050"));
        }
        else if(building.Kind=="workshop")
        {
            Furniture(origin+new Vector2(7,9),w-14,13,11,new Color("#8d6843"));Vector2 anvil=ToScreen(center+new Vector2(8,6));
            DrawRect(new(anvil-new Vector2(6,9),new(12,5)),new Color("#626b60"));DrawRect(new(anvil-new Vector2(3,5),new(6,5)),new Color("#4c594e"));
            Vector2 tools=ToScreen(origin+new Vector2(24,14))-new Vector2(0,13);DrawLine(tools,tools+new Vector2(9,2),new Color("#ddc598"),2);DrawRect(new(tools-new Vector2(1,3),new(4,5)),new Color("#c2c8b2"));
            Furniture(origin+new Vector2(8,h-18),12,11,7,new Color("#9b794c"));
        }
        else
        {
            Furniture(origin+new Vector2(7,8),24,13,13,new Color("#7e8370"));Vector2 stove=ToScreen(origin+new Vector2(19,14))-new Vector2(0,14);DrawCircle(stove,3,new Color("#424d43"));
            Furniture(center+new Vector2(1,5),20,17,8,new Color("#ae8655"));Vector2 plate=ToScreen(center+new Vector2(10,13))-new Vector2(0,9);
            DrawRect(new(plate-new Vector2(3,1),new(6,2)),new Color("#ecdfb4"));Furniture(origin+new Vector2(w-14,9),8,9,7,new Color("#947146"));
        }
        DrawLine(floor[1],floor[1].Lerp(floor[2],.7f),new Color("#9d825b"),3);DrawLine(floor[3],floor[3].Lerp(floor[2],.7f),new Color("#b49a6e"),3);
        if(SelectedBuilding==building.Id)DrawClosed(floor,new Color("#f3df95"),2);
        Vector2 sign=(floor[1]+floor[0])*.5f+new Vector2(0,-25);DrawString(ThemeDB.FallbackFont,sign-new Vector2(30,0),building.Kind,HorizontalAlignment.Center,60,9,new Color("#fff0bd"));
    }
    private void Furniture(Vector2 origin,float width,float height,float rise,Color top)
    {
        var p=Footprint(origin,width,height);Vector2 up=new(0,-rise);
        DrawColoredPolygon([p[1],p[2],p[2]+up,p[1]+up],top.Darkened(.25f));DrawColoredPolygon([p[2],p[3],p[3]+up,p[2]+up],top.Darkened(.12f));
        DrawColoredPolygon([p[0]+up,p[1]+up,p[2]+up,p[3]+up],top);
    }
    private void DrawBubble(Vector2 p,string text,bool translated)
    {
        var lines=Wrap(text,translated?25:16,translated?3:1);float width=translated?142:74,height=lines.Length*13+10;
        DrawStyleBox(_bubble,new(p-new Vector2(width/2,height),new(width,height)));DrawColoredPolygon([p+new Vector2(-4,0),p+new Vector2(3,0),p+new Vector2(0,5)],new Color("#fff2c9"));
        for(int i=0;i<lines.Length;i++)DrawString(ThemeDB.FallbackFont,p+new Vector2(-width/2+7,-height+15+i*13),lines[i],HorizontalAlignment.Left,width-12,10,new Color("#354a37"));
    }
    private static string[] Wrap(string text,int columns,int maxLines)
    {
        var lines=new List<string>();string line="";
        foreach(var word in text.Replace('\n',' ').Split(' ',StringSplitOptions.RemoveEmptyEntries))
        {
            if(line.Length>0 && line.Length+word.Length+1>columns){lines.Add(line);line="";if(lines.Count==maxLines)break;}line+=(line.Length==0?"":" ")+word;
        }
        if(lines.Count<maxLines && line.Length>0)lines.Add(line);return lines.ToArray();
    }
    private void Shadow(Vector2 p,Vector2 radius,float opacity)
    {
        var points=new Vector2[12];for(int i=0;i<points.Length;i++)points[i]=p+new Vector2(MathF.Cos(i*Mathf.Tau/points.Length)*radius.X,MathF.Sin(i*Mathf.Tau/points.Length)*radius.Y);
        DrawColoredPolygon(points,new Color(.04f,.12f,.08f,opacity));
    }
}
