using Godot;
using Fronglet.Landscape;
using Fronglet.Simulation;
using Fronglet.World;
using System.Security.Cryptography;
using System.Text.Json;

namespace Fronglet.Tools;
// Opt-in compile target; no live endpoints or owner data. Drive the actual game view from a fixed
// world snapshot, changing only saved clock time to compare solar states and prove rollback.
public partial class NativeSunProbe : Node
{
    public override async void _Ready()
    {
        try{await Run();GetTree().Quit();}catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }
    private async Task Run()
    {
        int n=0;void Check(bool ok,string s){if(!ok)throw new InvalidOperationException(s);n++;}
        var args=OS.GetCmdlineUserArgs();
        bool candidate=args.Contains("--landscape-next"), mesh=args.Contains("--hd2d-world-next");
        bool pixels=args.Contains("--sun-capture");
        if(pixels&&DisplayServer.GetName()=="headless")throw new InvalidOperationException("pixel proof requires native display");
        if(mesh && (RenderingServer.GetCurrentRenderingMethod().ToString()!="forward_plus"||!pixels))
            throw new InvalidOperationException("mesh proof requires a real Forward+ capture");
        string folder=ProjectSettings.GlobalizePath("res://work/landscape-sun/"+Guid.NewGuid().ToString("N"));
        if(pixels)Directory.CreateDirectory(folder);
        var original=WorldSnapshots.Capture(new SimulationWorld(new(){Seed=4317,Mode="mock",StartWithEgg=false,InitialPopulation=2,ReducedMotion=true,DayLengthSeconds=360,AutosaveEnabled=false}));
        var cam=new Camera2D{Enabled=true,Zoom=new(1.42f,1.42f)};AddChild(cam);
        var first=WorldSnapshots.Restore(original); var anchor=first.Creatures[0].Position;
        cam.Position=PixelWorld.ToScreen(new(anchor.X,anchor.Y));cam.MakeCurrent();
        var view=new PixelWorld{World=first,Animate=false,ReducedMotion=true};AddChild(view);view.SetProcess(false);
        if(mesh)view.ConfigureHd2dPreview("sun-test-world",true);
        var rows=new List<object>();var digests=new Dictionary<string,string>();
        foreach(var pair in new[]{("morning",.32),("noon",.5),("evening",.68),("night",.96),("morning-reload",.32)})
        {
            double phase=pair.Item2;
            double seconds=(phase + 1 - 1d/3)%1 * original.Settings.DayLengthSeconds;
            view.World=WorldSnapshots.Restore(original with{Time=seconds});
            byte[] baseline=JsonSerializer.SerializeToUtf8Bytes(WorldSnapshots.Capture(view.World));
            view._Process(0);var grade=view.Modulate;var expected=view.SolarFor(view.World);
            Check(view.Hd2dActive==mesh,"unexpected presentation fallback: "+view.Hd2dStatus);
            Check(Math.Abs(view.World.DayPhase-phase)<1e-10,"game clock phase");
            if(candidate)Check(view.Modulate.IsEqualApprox(PixelWorld.LandscapeCanvasTint(expected)),"actual world modulation");
            if(mesh && candidate){
                var root=view.Hd2dScene!.Camera.GetParent();var lights=root.GetChildren().OfType<DirectionalLight3D>().ToArray();
                var dir=new Vector3(expected.Towards.X,expected.Towards.Y,expected.Towards.Z);
                Check(lights.Length==1 && lights[0].GlobalBasis.Z.Dot(dir)>.999f && Math.Abs(lights[0].LightEnergy-expected.DirectEnergy)<1e-5 && lights[0].ShadowEnabled,"actual sole shadow light is not current sun");
                Check(Math.Abs(root.GetChildren().OfType<WorldEnvironment>().Single().Environment.AmbientLightEnergy-expected.AmbientEnergy)<1e-5,"actual sky fill");
            }
            for(int i=0;i<3;i++){await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);view._Process(0);}
            Check(view.SolarFor(view.World)==expected && grade==view.Modulate,"paused clock did not freeze");
            Check(baseline.SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(WorldSnapshots.Capture(view.World))),"solar renderer mutated simulation");
            string? digest=null;
            if(pixels){
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var image=GetViewport().GetTexture().GetImage();
                if(image==null||image.IsEmpty())throw new IOException("empty frame");
                var colors=new HashSet<uint>();for(int y=0;y<image.GetHeight();y+=4)for(int x=0;x<image.GetWidth();x+=4)colors.Add(image.GetPixel(x,y).ToRgba32());
                Check(colors.Count>30,"blank/flat native image");
                Check(image.SavePng(Path.Combine(folder,pair.Item1+".png"))==Error.Ok,"could not save native frame");
                digest=Convert.ToHexStringLower(SHA256.HashData(image.GetData()));digests.Add(pair.Item1,digest);
            }
            rows.Add(new{stage=pair.Item1,phase,shaderCover=expected.Cover,sunEast=expected.Towards.X,sunUp=expected.Towards.Y,sunSouth=expected.Towards.Z,direct=expected.DirectEnergy,ambient=expected.AmbientEnergy,frame=digest});
        }
        if(pixels){
            Check(digests["noon"]!=digests["night"],"no day/night visual change");
            if(candidate)Check(digests["morning"]!=digests["evening"]&&digests.Values.Distinct().Count()>=3,"candidate failed to rotate between morning and evening");
            Check(digests["morning"]==digests["morning-reload"],"restored same-time frame is not identical");
        }
        view.Free();cam.Free();
        string result=JsonSerializer.Serialize(new{candidate,mesh,pixels,renderer=RenderingServer.GetCurrentRenderingMethod().ToString(),display=DisplayServer.GetName(),checks=n,rows},new JsonSerializerOptions{WriteIndented=true});
        if(pixels){File.WriteAllText(Path.Combine(folder,"receipt.json"),result);GD.Print("LANDSCAPE_SUN_FRAMES "+folder);}
        GD.Print("LANDSCAPE_SUN_NATIVE_OK "+JsonSerializer.Serialize(new{candidate,mesh,pixels,checks=n}));
    }
}
