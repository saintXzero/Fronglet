using Godot;
using Fronglet.Simulation;
using Fronglet.Persistence;
using System.Text.Json;
using NVector=System.Numerics.Vector2;
namespace Fronglet.World;

public partial class FrongletApp
{
    // Explicit, disposable rendering fixture. No personal saves, RNG changes or model calls.
    private async Task CaptureViviReviewAsync()
    {
        var settings=new WorldSettings{Seed=4317,Mode="mock",StartWithEgg=false,InitialPopulation=16,PopulationCap=40,ReducedMotion=true,AutosaveEnabled=false};
        await OpenSessionAsync(_library.Create("Vivi rendering fixture",settings,_profiles));
        _paused=true;_menu.Visible=false;_voices.Volume=0;_world.CancelCognition();_view.ReducedMotion=true;
        var center=_world.FindLand(new NVector(790,490));
        void Camera(NVector at,float zoom){_camera.Position=PixelWorld.ToScreen(new(at.X,at.Y));_camera.ResetSmoothing();_targetZoom=zoom;_camera.Zoom=Vector2.One*zoom;}
        Camera(center,1.45f);await InteractionWait(.25);await CaptureVisualAsync("terrain-and-island");
        var draws=new List<double>();var bytes=new List<long>();_view.MeasureDrawing=true;
        for(int frame=0;frame<130;frame++){await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);if(frame>=10){draws.Add(_view.LastEntityDrawMilliseconds);bytes.Add(_view.LastEntityDrawAllocatedBytes);}}
        _view.MeasureDrawing=false;draws.Sort();bytes.Sort();
        string prefix=OS.GetCmdlineUserArgs().Contains("--vivi-before")?"before":"after";
        string report=ProjectSettings.GlobalizePath("res://work/vivi-2026-12-01/render-"+prefix+"-"+DisplayServer.WindowGetSize().X+".json");
        Directory.CreateDirectory(Path.GetDirectoryName(report)!);
        File.WriteAllText(report,JsonSerializer.Serialize(new{Seed=4317,Viewport=DisplayServer.WindowGetSize().ToString(),Camera=center.ToString(),Zoom=1.45,Frames=draws.Count,MedianCpuCanvasMs=draws[draws.Count/2],P95CpuCanvasMs=draws[(int)(draws.Count*.95)],MedianManagedBytes=bytes[bytes.Count/2],TerrainRebuiltChunks=_view.LastRebuiltChunks,TerrainCpuCanvasMs=_view.LastTerrainDrawMilliseconds,TerrainRefreshMs=_view.LastTerrainRefreshMilliseconds,Interpretation="Local native renderer CPU command recording and managed allocation sample; not GPU time or whole-frame FPS. Disposable matching seed/camera/world."},new JsonSerializerOptions{WriteIndented=true}));
        _world.Props.RemoveAll(p=>NVector.DistanceSquared(p.Position,center)<190*190);
        SettlementFixture.ArrangeFacingReview(_world,center);
        _view.VerifyVisualOverhaul();_view.Selected=_world.Creatures[0].Id;Camera(center,2.4f);await InteractionWait(.2);await CaptureVisualAsync("eight-facing-directions");
        SettlementFixture.ArrangeCrowdedReview(_world,center);_view.ReviewCursorProjected=PixelWorld.ToScreen(new(center.X,center.Y));_view.TranslationEnabled=true;Camera(center,2.4f);await InteractionWait(.3);await CaptureVisualAsync("crowded-conversation");
        // A real funded, completed hall with its three valid residents, saved and reloaded.
        var hallWorld=SettlementFixture.CreateWithHallGoal(settings with{InitialPopulation=4});
        for(int i=0;i<7200&&!hallWorld.Buildings.Any(b=>b.Kind=="town_hall");i++)hallWorld.Step(.05f);
        var hall=hallWorld.Buildings.Single(b=>b.Kind=="town_hall");foreach(var f in hallWorld.Creatures.Take(3))InteractionAssert(hallWorld.AssignHouse(hall.Id,f.Id),"Vivi hall bed assignment");
        InteractionAssert(!hallWorld.AssignHouse(hall.Id,hallWorld.Creatures[3].Id),"Vivi full hall capacity");
        for(int i=0;i<3;i++){var f=hallWorld.Creatures[i];hallWorld.BeginPickup(f.Id);hallWorld.ReleasePickup(f.Id,hall.Position+new NVector(0,i*18));}
        await OpenSessionAsync(new WorldSession(_entry!,hallWorld,_profiles));_paused=true;_menu.Visible=false;_view.SelectedBuilding=hall.Id;_selectedBuilding=hall.Id;RebuildInspector();Camera(hall.Center,3.2f);
        await InteractionWait(.2);await CaptureVisualAsync("full-town-hall");
        InteractionAssert(await SaveCurrentAsync(),"Vivi fixture checkpoint");var identity=_world.Creatures.Select(f=>f.Id).ToArray();await OpenSessionAsync(_library.Load(_entry!.Id));_paused=true;_menu.Visible=false;Camera(hall.Center,3.2f);
        InteractionAssert(_world.Creatures.Select(f=>f.Id).SequenceEqual(identity)&&_world.Buildings.Single(b=>b.Id==hall.Id).SleepingSlots.Count(id=>id!=null)==3,"Vivi saved occupancy and identity");
        await CaptureVisualAsync("hall-after-reload");
        SettlementFixture.SleepHallReview(_world,_world.Buildings.Single(b=>b.Id==hall.Id));_view.SelectedBuilding=hall.Id;await InteractionWait(.2);await CaptureVisualAsync("sleeping-town-hall");
        GD.Print("FRONGLET_VIVI_REVIEW_OK directions=8 full_hall=3 saved=True seed=4317 CPU_report="+report);GetTree().Quit();
    }
}
