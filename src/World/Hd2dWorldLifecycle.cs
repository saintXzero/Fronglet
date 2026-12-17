using Godot;
using Fronglet.Simulation;

namespace Fronglet.World;

public partial class PixelWorld
{
    private Hd2dWorldScene? _hd2d;
    private SimulationWorld? _hd2dWorld;
    private string? _hd2dFailure;
    private string _hd2dWorldKey="";
    private bool _hd2dRequested;
    internal bool Hd2dRequested=>_hd2dRequested;
    internal bool Hd2dActive=>_hd2d!=null;
    internal Hd2dWorldScene? Hd2dScene=>_hd2d;
    internal string Hd2dStatus {get;private set;}="";
    internal double PreviewAmbienceClock=>_ambienceTime;

    internal void ConfigureHd2dPreview(string worldKey,bool requested)
    {
        if(_hd2dRequested==requested&&_hd2dWorldKey==worldKey)return;
        ReleaseHd2dPreview();
        _hd2dRequested=requested;_hd2dWorldKey=worldKey;_hd2dFailure=null;
    }

    internal void ReleaseHd2dPreview()
    {
        if(_hd2d!=null){_hd2d.Dispose();_hd2d=null;}
        _hd2dWorld=null;
        if(GodotObject.IsInstanceValid(_floor))_floor.Visible=true;
        Hd2dStatus="";
        QueueRedraw();
    }

    private void ExitHd2dPreview(){_hd2d?.ReleaseAfterOwnerExit();_hd2d=null;_hd2dWorld=null;}

    private string? PreviewUnsupported()
    {
        if(DisplayServer.GetName()=="headless"||RenderingServer.GetCurrentRenderingMethod().ToString()!="forward_plus")
            return "requires the Forward+ graphics launcher";
        if(string.IsNullOrWhiteSpace(_hd2dWorldKey))return "missing world identity";
        if(World.Buildings.Count!=0||World.ConstructionSites.Any(s=>s.Status=="active"))return "rooms or construction";
        if(World.Eggs.Count!=0)return "egg care";
        if(World.BloodMarks.Count!=0||World.Creatures.Any(f=>f.IsDead))return "corpse or blood presentation";
        if(World.Creatures.Count is <1 or >2||World.Creatures.Any(f=>f.LifeStage!="adult"||f.Species is not ("ground" or "sun")))
            return "requires one or two living adult Frongs";
        if(World.Props.Count>30000||World.Terrain.Plots.Count>40000)return "preview scene budget";
        return null;
    }

    private void SyncHd2dPreview()
    {
        if(!_hd2dRequested)return; // ordinary game path never opens the catalogue or a 3D viewport
        if(_hd2dWorld!=null&&!ReferenceEquals(_hd2dWorld,World)){ReleaseHd2dPreview();_hd2dFailure=null;}
        string? reason=_hd2dFailure??PreviewUnsupported();
        if(reason!=null)
        {
            if(_hd2d!=null)ReleaseHd2dPreview();
            Hd2dStatus="Original view · HD2D unavailable: "+reason;
            return;
        }
        try
        {
            if(_hd2d==null)
            {
                _hd2d=new(this,_hd2dWorldKey);
                _hd2dWorld=World;
                _hd2d.Initialize();
            }
            foreach(var f in World.Creatures)if(_poses.TryGetValue(f.Id,out var pose))pose.RoomOffset=Vector2.Zero;
            _hd2d.Sync(World);
            _floor.Visible=false;
            Hd2dStatus="HD2D preview · F8 original view";
        }
        catch(Exception ex)
        {
            // Do not repeatedly rebuild a failed graphics path. F8 or a new world retries explicitly.
            GD.PushWarning("HD2D preview fallback: "+ex.Message);
            ReleaseHd2dPreview();_hd2dFailure="graphics or catalogue initialization failed";
            Hd2dStatus="Original view · HD2D unavailable: "+_hd2dFailure;
        }
    }

    private void DrawHd2dAnnotations()
    {
        // Original ground/selection/tool marks remain interactive *annotations*, not body sprites.
        DrawConversationGround();
        if(ShowGrid)
        {
            var canvas=GetCanvasTransform();var viewport=GetViewportRect().Grow(40);
            foreach(var tile in World.Terrain.Plots)
            {
                Vector2 a=new(tile.X*20,tile.Y*20);
                if(!viewport.HasPoint(canvas*ToScreen(a)))continue;
                var corners=Footprint(a,20,20);Color edge=new(1,1,.8f,.2f);
                DrawLine(corners[0],corners[1],edge);DrawLine(corners[0],corners[3],edge);
            }
        }
        foreach(var prop in World.Props)
        {
            if(prop.Kind!="tree"||!World.DesignatedTrees.Contains(prop.Id))continue;
            var tile=PlotTerrain.At(prop.Position);
            DrawClosed(Footprint(new(tile.X*20,tile.Y*20),20,20),new Color("#f7c276"),2);
            var anchor=ToScreen(new(prop.Position.X,prop.Position.Y));
            DrawLine(anchor+new Vector2(8,-15),anchor+new Vector2(14,-23),new Color("#f0ca8f"),2);
            DrawRect(new(anchor+new Vector2(8,-24),new(7,4)),new Color("#d6dbc2"));
        }
        foreach(var f in World.Creatures)
        {
            if(!TryActorFrame(f,out var frame))continue;
            var a=ToScreen(new(frame.Ground.X,frame.Ground.Y));
            if(frame.Action=="sleep")DrawString(ThemeDB.FallbackFont,a+new Vector2(7,-21-frame.LiftPixels-frame.SleepRise),"z",
                HorizontalAlignment.Left,-1,10,new Color("#fff0bd"));
            if(frame.Action=="meditate")DrawPolyline(Enumerable.Range(0,25).Select(i=>a+new Vector2(Mathf.Cos(i*Mathf.Tau/24)*12,Mathf.Sin(i*Mathf.Tau/24)*4)).ToArray(),new Color(.85f,.8f,.55f,.65f),1,true);
        }
    }

    private void DrawPreviewStatus()
    {
        if(!_hd2dRequested||string.IsNullOrEmpty(Hd2dStatus))return;
        var canvas=GetCanvasTransform();
        float inv=1/Math.Max(.1f,canvas.X.Length());
        var point=canvas.AffineInverse()*(GetViewportRect().Position+new Vector2(18,70));
        var width=ThemeDB.FallbackFont.GetStringSize(Hd2dStatus,fontSize:13).X;
        DrawSetTransform(point,0,Vector2.One*inv);
        DrawRect(new Rect2(-5,-15,width+10,21),new Color("#17352ee8"));
        DrawString(ThemeDB.FallbackFont,Vector2.Zero,Hd2dStatus,HorizontalAlignment.Left,-1,13,new Color("#fff0bd"));
        DrawSetTransform(Vector2.Zero);
    }
}
