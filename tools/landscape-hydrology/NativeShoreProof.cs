using Godot;
using Fronglet.World;
using Fronglet.Simulation;
namespace Fronglet.ReedwaterProof;

// QA-only. All drawing is actual production PlotGround, not a reconstruction.
public partial class NativeShoreProof:Node2D
{
    public override async void _Ready()
    {
        try {
            var args=OS.GetCmdlineUserArgs();
            if(DisplayServer.GetName()=="headless")throw new InvalidOperationException("Needs a real offscreen driver/display.");
            int version=args.Contains("--shore-v2")?2:3;
            int seed=int.Parse(args.Single(a=>a.StartsWith("--shore-seed="))[13..]);
            string file=args.Single(a=>a.StartsWith("--shore-output="))[15..];
            var w=new SimulationWorld(new(){Seed=seed},version);int absFails=0,localFails=0,polygons=0;
            foreach(var tile in w.Terrain.Plots)
            foreach(var poly in w.Terrain.WaterPolygons(tile)){
                var absolute=poly.Select(p=>PixelWorld.ToScreen(new(p.X,p.Y))).ToArray();
                var local=absolute.Select(p=>p-absolute[0]).ToArray();
                if(Geometry2D.TriangulatePolygon(absolute).Length!=(poly.Length-2)*3)absFails++;
                if(Geometry2D.TriangulatePolygon(local).Length!=(poly.Length-2)*3)localFails++;
                polygons++;
            }
            if(localFails!=0)throw new InvalidOperationException($"Local space still rejected {localFails} production water polygons.");
            if(seed==130228936 && version==3 && absFails==0)throw new InvalidOperationException("Negative control failed to expose known absolute-coordinate sliver.");
            GetWindow().ContentScaleMode=Window.ContentScaleModeEnum.Disabled;
            var size=GetViewportRect().Size;
            var camera=new Camera2D{Position=PixelWorld.ToScreen(new(840,570)),Zoom=Vector2.One*(size.X/2640f)};
            AddChild(camera);camera.MakeCurrent();
            var ground=new PlotGround();AddChild(ground);ground.Sync(w,false);
            for(int i=0;i<3;i++){await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);}
            using var image=GetViewport().GetTexture().GetImage();
            if(image==null||image.GetWidth()!=(int)MathF.Round(size.X)||image.GetHeight()!=(int)MathF.Round(size.Y)||image.SavePng(file)!=Error.Ok)throw new IOException("Real viewport failed.");
            GD.Print($"REEDWATER_NATIVE seed={seed} v={version} polygons={polygons} oldAbsoluteFailures={absFails} localFailures={localFails} chunks={ground.ChunkCount} size={image.GetWidth()}x{image.GetHeight()}");
            GetTree().Quit();
        }catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }
}
