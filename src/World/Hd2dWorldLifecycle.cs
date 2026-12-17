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
    internal bool Hd2dWorldNext { get; private set; }
    private bool _hd2dMechanicsOnly;
    internal bool Hd2dRequested=>_hd2dRequested;
    internal bool Hd2dActive=>_hd2d!=null;
    internal Hd2dWorldScene? Hd2dScene=>_hd2d;
    internal string Hd2dStatus {get;private set;}="";
    internal double PreviewAmbienceClock=>_ambienceTime;

    internal void ConfigureHd2dPreview(string worldKey,bool requested)
    {
        var args=OS.GetCmdlineUserArgs();
        bool next=requested&&args.Contains("--hd2d-world-next");
        if(_hd2dRequested==requested&&_hd2dWorldKey==worldKey&&Hd2dWorldNext==next)return;
        Hd2dWorldNext=next;
        _hd2dMechanicsOnly=next&&args.Contains("--hd2d-next-mechanics-proof");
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

    internal const int PreviewActorLimit=64, PreviewEggLimit=64;
    partial void CheckBuildingExtension(SimulationWorld world, ref bool supported);
    internal bool RoomsSupported(SimulationWorld world)
    {
        bool supported=false;CheckBuildingExtension(world,ref supported);return supported;
    }
    internal string? PreviewContentUnsupported()
    {
        if((World.Buildings.Count!=0||World.ConstructionSites.Any(s=>s.Status=="active"))&&!RoomsSupported(World))return "rooms or construction";
        if(World.Creatures.Count>PreviewActorLimit||World.Eggs.Count>PreviewEggLimit||World.BloodMarks.Count>256)return "actor, egg or mark budget";
        foreach(var f in World.Creatures)
            if(f.LifeStage is not ("adult" or "juvenile")||f.Species is not ("ground" or "sun"))return "unsupported life stage or species";
        foreach(var e in World.Eggs)if(e.Species is not ("ground" or "sun"))return "unsupported egg species";
        if(World.Props.Count>30000||World.Terrain.Plots.Count>40000||World.Foods.Count+World.DroppedItems.Count>4096)return "preview scene budget";
        return null;
    }
    private string? PreviewUnsupported()
    {
        bool mechanicsOnly=_hd2dMechanicsOnly&&DisplayServer.GetName()=="headless"&&World.Settings.Mode=="mock"
            &&GetTree().CurrentScene?.Name=="VisualCheckpointProofWorld";
        if(!mechanicsOnly&&(DisplayServer.GetName()=="headless"||RenderingServer.GetCurrentRenderingMethod().ToString()!="forward_plus"))
            return "requires the Forward+ graphics launcher";
        if(string.IsNullOrWhiteSpace(_hd2dWorldKey))return "missing world identity";
        return PreviewContentUnsupported();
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
            _hd2d.Sync(World);
            _floor.Visible=false;
            Hd2dStatus=Hd2dWorldNext?
                (_hd2dMechanicsOnly&&DisplayServer.GetName()=="headless"?"HD2D next mechanics only · no rendered proof":"HD2D next preview · F8 original view"):
                "HD2D preview · F8 original view";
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
            if(f.IsDead||!TryActorFrame(f,out var frame))continue;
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
