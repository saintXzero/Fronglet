using Fronglet.Landscape;
using Fronglet.Simulation;
using Godot;
using System.IO;
using System.Text.Json;

namespace Fronglet.World;

// Explicitly compiled only by Proof.targets, never a global/autoload or a live sensor.
public partial class WindNativeProbe:Node2D
{
    private int checks;
    public override async void _Ready()
    {
        try{await Run();GetTree().Quit();}catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }
    private void Check(bool success,string label){checks++;if(!success)throw new InvalidOperationException(label);}
    private async Task Run()
    {
        var argv=OS.GetCmdlineUserArgs();
        bool candidate=Array.IndexOf(argv,"--landscape-next")>=0;
        var path=Array.Find(argv,s=>s.StartsWith("--wind-out=",StringComparison.Ordinal));
        var folder=path is null?null:Path.GetFullPath(path["--wind-out=".Length..]);
        if(folder!=null)Directory.CreateDirectory(folder);
        Check(DisplayServer.GetName()!="headless","Requires genuine rendered viewport; not a headless raster test");
        var win=GetWindow();
        win.ContentScaleMode=Window.ContentScaleModeEnum.Disabled;
        var s=new WorldSettings{Seed=4317,Mode="mock",InitialPopulation=2,InitialChunkColumns=3,InitialChunkRows=3};
        var world=new SimulationWorld(s);
        var room=new BuildingState(Guid.Parse("00000000-0000-0000-0000-00000000ba21"),"restaurant",world.FindLand(new(745,480)));
        world.Buildings.Add(room);
        var snapshot=WorldSnapshots.Capture(world);
        var atA=WorldSnapshots.Restore(snapshot with{Time=78.875});
        var atB=WorldSnapshots.Restore(snapshot with{Time=189.75});
        var view=new PixelWorld{World=atA,Animate=false};AddChild(view);
        var source=PixelWorld.ToScreen(new(room.Position.X+9,room.Position.Y+4))-new Vector2(0,15);
        var camera=new Camera2D{Position=source+new Vector2(5,-16),Zoom=new(2,2),PositionSmoothingEnabled=false};
        AddChild(camera);camera.MakeCurrent();
        Check(view.LandscapeWindEffectsEnabled==candidate,"wrong mode");
        async Task<Image> Shot(string name)
        {
            for(int i=0;i<3;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var whole=win.GetTexture().GetImage();
            Check(whole!=null&&!whole.IsEmpty(),"missing viewport texture");
            var extent=win.GetVisibleRect().Size;
            var ratio=(Vector2)whole!.GetSize()/extent;
            var before=(Vector2I)(((view.GetGlobalTransformWithCanvas()*(source+new Vector2(-30,-39)))*ratio).Floor());
            var after=(Vector2I)(((view.GetGlobalTransformWithCanvas()*(source+new Vector2(30,-7)))*ratio).Ceil());
            var box=new Rect2I(before,after-before);
            Check(new Rect2I(Vector2I.Zero,whole.GetSize()).Encloses(box),"plume crop outside viewport");
            var crop=whole.GetRegion(box);
            if(folder!=null){Check(whole.SavePng(Path.Combine(folder,name+".png"))==Error.Ok,"frame not saved");Check(crop.SavePng(Path.Combine(folder,name+"-plume.png"))==Error.Ok,"crop not saved");}
            return crop;
        }
        static int Changed(Image a,Image b)
        {
            int amount=0;
            for(int y=0;y<a.GetHeight();y++)for(int x=0;x<a.GetWidth();x++)
                if(a.GetPixel(x,y).ToRgba32()!=b.GetPixel(x,y).ToRgba32())amount++;
            return amount;
        }
        ulong rng=atA.RandomState;
        var refWind=LandscapeWind.Sample(s.Seed,atA.Time,room.Position.X,room.Position.Y);
        using var a=await Shot("a-normal");
        int emitted=view.LastLandscapeMotesDrawn,visits=view.LastLandscapeMotesConsidered;
        if(candidate){Check(visits==3*world.Chunks.Count&&emitted>0&&emitted<=visits,"bounded active emitters");}
        else Check(visits==0&&emitted==0,"opt-in wind ran on control");
        view.ReducedMotion=true;using var still=await Shot("a-reduced");using var stillHeld=await Shot("a-reduced-held");
        int frozenDiff=Changed(still,stillHeld);Check(frozenDiff==0,"reduced held plume moves");
        if(candidate)Check(view.LastLandscapeMotesDrawn==0&&view.LastLandscapeMotesConsidered==0,"opt-out of particles");
        int movingVsQuiet=Changed(a,still);
        view.ReducedMotion=false;view.World=atB;
        using var b=await Shot("b-turn");
        view.World=atA;using var replay=await Shot("a-restored");
        var repWind=LandscapeWind.Sample(s.Seed,view.World.Time,room.Position.X,room.Position.Y);
        var bWind=LandscapeWind.Sample(s.Seed,atB.Time,room.Position.X,room.Position.Y);
        int replayDiff=Changed(a,replay);int differentAtB=Changed(a,b);
        Check(view.World.RandomState==rng&&repWind==refWind,"world-bound sample or random state changed");
        if(candidate){
            Check(movingVsQuiet>=4,"plume not visible at 2x in the true world capture");
            Check(replayDiff==0,"restored snapshot did not exactly reproduce original crop");
        }
        var result=new {checks,candidate,runtime=Engine.GetVersionInfo()["string"].AsString(),display=DisplayServer.GetName(),
            renderer=RenderingServer.GetCurrentRenderingMethod(),sampleA=refWind,sampleB=bWind,worldTimeA=atA.Time,
            worldTimeB=atB.Time,motesConsideredA=visits,motesDrawnA=emitted,plumeCrop=new[]{a.GetWidth(),a.GetHeight()},
            changedNormalVsReducedPlume=movingVsQuiet,changedHeldReducedPlume=frozenDiff,changedBetweenWorldTimes=differentAtB,
            changedRestorePlume=replayDiff,source="isolated mock world, actual existing PixelWorld._Draw and real viewport, no model service; not hardware FPS"};
        string json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});
        if(folder!=null)File.WriteAllText(Path.Combine(folder,"receipt.json"),json+"\n");
        GD.Print("FRONGLET_WIND_NATIVE_OK checks="+checks+" candidate="+candidate);
    }
}
