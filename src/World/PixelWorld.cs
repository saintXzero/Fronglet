using Godot;
using Fronglet.Simulation;
using NVector=System.Numerics.Vector2;

namespace Fronglet.World;

public partial class PixelWorld : Node2D
{
    public SimulationWorld World { get; set; }=null!;
    public Guid? Selected {get;set;}
    public bool FoodTool {get;set;}
    public bool TranslationEnabled {get;set;}
    public bool ShowGrid {get;set;}
    public float InterpolationAlpha {get;set;}=1;
    public bool Animate {get;set;}=true;
    private static readonly Transform2D Projection=new(new Vector2(.85f,.42f),new Vector2(-.85f,.42f),new Vector2(650,10));
    public static Vector2 ToScreen(Vector2 point)=>Projection*point;
    public static Vector2 ToGround(Vector2 point)=>Projection.AffineInverse()*point;
    private readonly Dictionary<string,Texture2D> _art=[];
    private readonly Dictionary<Guid,Pose> _poses=[];
    private PlotGround _floor=null!;
    private SimulationWorld? _renderedWorld;
    private int _plots;
    private Guid? _held;
    private sealed class Pose(NVector position)
    {
        public NVector Position=position;
        public float Walk;
        public bool Moving;
        public int Direction=2;
        public PickupMotion? Lift;
    }
    public override void _Ready()
    {
        TextureFilter=TextureFilterEnum.Nearest;
        foreach(var art in PixelArt.Create())_art[art.Key]=art.Value;
        _floor=new PlotGround{ZIndex=-1};AddChild(_floor);Refresh();
    }
    private void Refresh()
    {
        if(_renderedWorld!=World){_poses.Clear();_held=null;_renderedWorld=World;}
        _plots=World.Terrain.Plots.Count;_floor.World=World;_floor.Grid=ShowGrid;_floor.QueueRedraw();
    }
    public override void _Process(double delta)
    {
        if(_renderedWorld!=World || _plots!=World.Terrain.Plots.Count || _floor.Grid!=ShowGrid)Refresh();
        foreach(var f in World.Creatures)
        {
            if(!_poses.TryGetValue(f.Id,out var pose))_poses[f.Id]=pose=new(f.Position);
            UpdatePose(pose,NVector.Lerp(f.PreviousPosition,f.Position,InterpolationAlpha),(float)delta,f.Held);
        }
        foreach(var prop in World.Props)
        {
            if(!_poses.TryGetValue(prop.Id,out var pose))_poses[prop.Id]=pose=new(prop.Position);
            UpdatePose(pose,prop.Position,(float)delta,prop.Held);
        }
        QueueRedraw();
    }
    private void UpdatePose(Pose pose,NVector ground,float dt,bool held)
    {
        var old=pose.Position;
        if(pose.Lift!=null)
        {
            pose.Lift.Step(dt);pose.Position=pose.Lift.Position;pose.Moving=false;
            if(pose.Lift.Settled)pose.Lift=null;return;
        }
        pose.Position=ground;NVector distance=ground-old;
        pose.Moving=Animate && distance.LengthSquared()>.00005f && !held;
        if(pose.Moving)
        {
            pose.Walk+=distance.Length()*.32f;
            Vector2 direction=ToScreen(new(distance.X,distance.Y))-ToScreen(Vector2.Zero);
            pose.Direction=((int)MathF.Round(MathF.Atan2(direction.Y,direction.X)/(MathF.PI/4))+8)%8;
        }
    }
    public Guid? Hit(Vector2 screen)
    {
        var creature=World.Creatures.OrderBy(f=>BodyPoint(f.Id,f.Position).DistanceSquaredTo(screen)).FirstOrDefault();
        if(creature!=null && BodyPoint(creature.Id,creature.Position).DistanceTo(screen)<15)return creature.Id;
        var stone=World.Props.Where(p=>p.Kind=="rock").OrderBy(p=>BodyPoint(p.Id,p.Position).DistanceSquaredTo(screen)).FirstOrDefault();
        return stone!=null && BodyPoint(stone.Id,stone.Position).DistanceTo(screen)<15?stone.Id:null;
    }
    private Vector2 BodyPoint(Guid id,NVector fallback)
    {
        if(!_poses.TryGetValue(id,out var pose))return ToScreen(new(fallback.X,fallback.Y))-new Vector2(0,9);
        return ToScreen(new(pose.Position.X,pose.Position.Y))-new Vector2(0,9+(pose.Lift?.Height??0));
    }
    public bool StartPickup(Guid id)
    {
        if(!World.BeginPickup(id))return false;
        NVector ground=World.Creatures.Find(f=>f.Id==id)?.Position??World.Props.Find(p=>p.Id==id)!.Position;
        if(!_poses.TryGetValue(id,out var pose))_poses[id]=pose=new(ground);
        pose.Lift=new(pose.Position,pose.Lift?.Height??0);pose.Direction=2;_held=id;return true;
    }
    public void MovePickup(Vector2 ground)
    {
        if(_held is {} id && _poses.TryGetValue(id,out var pose) && pose.Lift!=null)pose.Lift.Target=new(ground.X,ground.Y);
    }
    public void DropPickup(Vector2 ground)
    {
        if(_held is not {} id)return;
        var target=World.ReleasePickup(id,new(ground.X,ground.Y));
        if(_poses.TryGetValue(id,out var pose))pose.Lift?.Release(target);_held=null;
    }
    public override void _Draw()
    {
        if(_art.Count==0)return;
        foreach(var food in World.Foods.Where(f=>f.Portions>0))
        {
            Vector2 p=ToScreen(new(food.Position.X,food.Position.Y));Shadow(p,new(5,2),.17f);
            DrawTextureRect(_art["food"],new(p+new Vector2(-4,-8),new Vector2(8,9)),false);
        }
        var entities=World.Props.Select(p=>(Id:p.Id,Creature:(Frong?)null,Prop:(WorldProp?)p)).Concat(World.Creatures.Select(f=>(Id:f.Id,Creature:(Frong?)f,Prop:(WorldProp?)null)))
            .OrderBy(item=>_poses.TryGetValue(item.Id,out var pose)?pose.Lift?.Held==true?float.MaxValue:pose.Position.X+pose.Position.Y:0);
        foreach(var entity in entities)
        {
            if(!_poses.TryGetValue(entity.Id,out var pose))continue;
            Vector2 anchor=ToScreen(new(pose.Position.X,pose.Position.Y));float height=pose.Lift?.Height??0;
            if(entity.Creature is {} f)DrawFrong(f,pose,anchor,height);else DrawProp(entity.Prop!,anchor,height);
        }
        if(FoodTool)
        {
            var p=GetGlobalMousePosition();var ground=ToGround(p);
            DrawArc(p,8,0,Mathf.Tau,24,World.CanWalk(new(ground.X,ground.Y))?new Color("#fff0ae"):new Color("#e78a6c"),1);
        }
    }
    private void DrawProp(WorldProp prop,Vector2 anchor,float height)
    {
        Shadow(anchor,prop.Kind=="tree"?new(17,7):new(8,3),height>0?.1f:.17f);
        if(prop.Kind=="tree")
        {
            var tile=PlotTerrain.At(prop.Position);Vector2 top=new(tile.X*PlotTerrain.Size,tile.Y*PlotTerrain.Size);
            DrawColoredPolygon([ToScreen(top),ToScreen(top+new Vector2(20,0)),ToScreen(top+new Vector2(20,20)),ToScreen(top+new Vector2(0,20))],new Color("#6b8d51"));
        }
        Vector2 size=prop.Kind=="tree"?new(40,49):prop.Kind=="rock"?new(19,13):new(17,12);
        DrawTextureRect(_art[prop.Kind],new(anchor-new Vector2(size.X/2,size.Y+height),size),false);
    }
    private void DrawFrong(Frong f,Pose pose,Vector2 anchor,float height)
    {
        Shadow(anchor,new(7,2.7f),height>0?.13f:.2f);
        if(Selected==f.Id)DrawArc(anchor,11,0,Mathf.Tau,32,new Color("#f3df95"),1);
        int frame=pose.Moving?1+(int)(pose.Walk/MathF.PI)%2:0;
        Vector2 size=f.Action=="sleep"?new(20,13):new(19,21);
        DrawTextureRect(_art[$"{f.Species}:{pose.Direction}:{frame}"],new(anchor-new Vector2(size.X/2,size.Y+height),size),false);
        if(f.Action=="sleep")DrawString(ThemeDB.FallbackFont,anchor+new Vector2(7,-18-height),"z",HorizontalAlignment.Left,-1,10,new Color("#fff0bd"));
        if(f.SpeechUntil>World.Time && !string.IsNullOrWhiteSpace(f.LastSpeech))DrawBubble(anchor-new Vector2(0,29+height),TranslationEnabled?f.LastSpeech:"mrr-iaow?",TranslationEnabled);
        if(Selected==f.Id)DrawString(ThemeDB.FallbackFont,anchor+new Vector2(-42,18),f.Name,HorizontalAlignment.Center,84,11,new Color("#fff0bd"));
    }
    private void DrawBubble(Vector2 p,string text,bool translated)
    {
        var lines=Wrap(text,translated?25:16,translated?3:1);float width=translated?142:74,height=lines.Length*13+10;
        var box=new StyleBoxFlat{BgColor=new("#fff2c9"),BorderColor=new("#6b7152"),BorderWidthLeft=1,BorderWidthRight=1,BorderWidthTop=1,BorderWidthBottom=1,CornerRadiusTopLeft=4,CornerRadiusTopRight=4,CornerRadiusBottomLeft=4,CornerRadiusBottomRight=4};
        DrawStyleBox(box,new(p-new Vector2(width/2,height),new(width,height)));
        DrawColoredPolygon([p+new Vector2(-4,0),p+new Vector2(3,0),p+new Vector2(0,5)],new Color("#fff2c9"));
        for(int i=0;i<lines.Length;i++)DrawString(ThemeDB.FallbackFont,p+new Vector2(-width/2+7,-height+15+i*13),lines[i],HorizontalAlignment.Left,width-12,10,new Color("#354a37"));
    }
    private static string[] Wrap(string text,int columns,int maxLines)
    {
        var lines=new List<string>();string line="";
        foreach(var word in text.Replace('\n',' ').Split(' ',StringSplitOptions.RemoveEmptyEntries))
        {
            if(line.Length>0 && line.Length+word.Length+1>columns){lines.Add(line);line="";if(lines.Count==maxLines)break;}
            line+=(line.Length==0?"":" ")+word;
        }
        if(lines.Count<maxLines && line.Length>0)lines.Add(line);return lines.ToArray();
    }
    private void Shadow(Vector2 p,Vector2 radius,float opacity)
    {
        var points=Enumerable.Range(0,16).Select(i=>p+new Vector2(MathF.Cos(i*Mathf.Tau/16),MathF.Sin(i*Mathf.Tau/16))*radius).ToArray();
        DrawColoredPolygon(points,new Color(.04f,.12f,.08f,opacity));
    }
}

public partial class PlotGround : Node2D
{
    public SimulationWorld World {get;set;}=null!;
    public bool Grid {get;set;}
    public override void _Draw()
    {
        Color[] greens=[new("#659b53"),new("#6ba258"),new("#70a65a"),new("#689e55")];
        foreach(var tile in World.Terrain.Plots.OrderBy(p=>p.X+p.Y))
        {
            Vector2 a=new(tile.X*20,tile.Y*20);Vector2[] ground=[a,a+new Vector2(20,0),a+new Vector2(20,20),a+new Vector2(0,20)];
            var corners=ground.Select(PixelWorld.ToScreen).ToArray();
            if(!World.Terrain.Plots.Contains(new(tile.X+1,tile.Y)))DrawColoredPolygon([corners[1],corners[2],corners[2]+new Vector2(0,9),corners[1]+new Vector2(0,9)],new Color("#6a6347"));
            if(!World.Terrain.Plots.Contains(new(tile.X,tile.Y+1)))DrawColoredPolygon([corners[2],corners[3],corners[3]+new Vector2(0,9),corners[2]+new Vector2(0,9)],new Color("#82764e"));
            uint hash=PlotTerrain.Hash(World.Settings.Seed,tile.X,tile.Y);DrawColoredPolygon(corners,greens[hash%4]);
            int mask=World.Terrain.WaterMask(tile);
            if(mask!=0)
            {
                var wet=new List<Vector2>();
                for(int i=0;i<4;i++)
                {
                    int j=(i+1)%4;bool from=(mask&(1<<i))!=0,to=(mask&(1<<j))!=0;if(from)wet.Add(corners[i]);
                    if(from!=to)
                    {
                        Vector2 lo=ground[i],hi=ground[j];for(int k=0;k<9;k++){var mid=(lo+hi)*.5f;if(World.Terrain.IsWater(new(mid.X,mid.Y))==from)lo=mid;else hi=mid;}
                        wet.Add(PixelWorld.ToScreen((lo+hi)*.5f));
                    }
                }
                if(wet.Count>=3)DrawColoredPolygon(wet.ToArray(),mask==15?new Color("#438da7"):new Color("#6ca7b2"));
                if(mask==15 && hash%3==0)DrawLine(PixelWorld.ToScreen(a+new Vector2(4,9)),PixelWorld.ToScreen(a+new Vector2(11,9)),new Color("#71b3bf"),1);
            }
            else if(hash%7==0)
            {
                Vector2 tuft=PixelWorld.ToScreen(a+new Vector2(7,9));DrawLine(tuft,tuft+new Vector2(2,-2),new Color("#87b66b"),1);DrawLine(tuft+new Vector2(3,1),tuft+new Vector2(3,-2),new Color("#87b66b"),1);
                if(hash%11==0)DrawRect(new(tuft+new Vector2(1,-3),new(2,2)),new Color("#e9dba2"));
            }
            Color edge=new(1,1,.8f,Grid?.14f:.025f);DrawLine(corners[0],corners[1],edge,1);DrawLine(corners[0],corners[3],edge,1);
        }
    }
}
