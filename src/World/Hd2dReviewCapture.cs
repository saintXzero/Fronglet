using Godot;
using Fronglet.Simulation;
using Fronglet.Persistence;
using System.Text.Json;
using NVector=System.Numerics.Vector2;
namespace Fronglet.World;

public partial class FrongletApp
{
    // Opt-in camera evidence only: disposable mock saves, unchanged production art.
    private async Task CaptureHd2dReviewAsync()
    {
        var settings=new WorldSettings{Seed=4317,Mode="mock",StartWithEgg=false,InitialPopulation=6,PopulationCap=40,ReducedMotion=true,AutosaveEnabled=false};
        await OpenSessionAsync(_library.Create("Vivi HD2D review",settings,_profiles));
        _paused=true;_menu.Visible=false;_voices.Volume=0;_world.CancelCognition();_view.ReducedMotion=true;
        var frames=new List<object>();
        async Task Shot(string name,NVector point,float zoom,string purpose)
        {
            _camera.Position=PixelWorld.ToScreen(new(point.X,point.Y))-new Vector2(0,20);_camera.ResetSmoothing();_targetZoom=zoom;_camera.Zoom=Vector2.One*zoom;
            await InteractionWait(.25);await CaptureVisualAsync(name);
            frames.Add(new{File=name+".png",World=point.ToString(),ProjectedCamera=_camera.Position.ToString(),Zoom=zoom,SimulationTime=_world.Time,Purpose=purpose});
        }
        var center=_world.FindLand(new NVector(790,490));
        await Shot("01-terrain-normal",center,1.45f,"Natural generated terrain at gameplay zoom, before test buildings.");
        await Shot("02-ground-close",center,3.8f,"Unmodified grass texture, trees and small props at close zoom.");
        var shore=_world.Terrain.Plots.Where(p=>_world.Terrain.WaterMask(p) is >0 and <15).OrderBy(p=>NVector.DistanceSquared(p.Center,center)).First();
        await Shot("03-shoreline-close",shore.Center,3.3f,"Shared land/water edge and underlying square plots.");
        var placed=new List<BuildingState>();
        foreach(string kind in SimulationWorld.BuildingKinds)
        {
            var desired=center+new NVector(placed.Count*100-100,placed.Count==1?100:0);
            var anchor=_world.Terrain.Plots.OrderBy(p=>NVector.DistanceSquared(p.Center,desired)).First(p=>_world.CanPlaceBuilding(kind,p.Center));
            var building=_world.PlaceBuilding(kind,anchor.Center)??throw new InvalidOperationException("Review building placement failed.");placed.Add(building);
        }
        var house=placed.Single(b=>b.Kind=="house");var resident=_world.Creatures[0];
        InteractionAssert(_world.AssignHouse(house.Id,resident.Id),"HD2D house resident");
        InteractionAssert(_world.BeginPickup(resident.Id),"HD2D resident placement");_world.ReleasePickup(resident.Id,house.Center);
        await Shot("04-buildings-in-world",center,1.7f,"Observer-placed house, workshop and restaurant in generated terrain.");
        foreach(var b in placed)
        {
            await Shot(b.Kind+"-normal",b.Center,1.45f,"Actual "+b.Kind+" at gameplay zoom; no selected-building overlay.");
            await Shot(b.Kind+"-close",b.Center,4f,"Actual "+b.Kind+" geometry, walls, floor and furniture, no added post-processing.");
        }
        var hallWorld=SettlementFixture.CreateWithHallGoal(settings with{InitialPopulation=4});
        for(int i=0;i<7200&&!hallWorld.Buildings.Any(b=>b.Kind=="town_hall");i++)hallWorld.Step(.05f);
        var hall=hallWorld.Buildings.Single(b=>b.Kind=="town_hall");
        foreach(var f in hallWorld.Creatures.Take(3))InteractionAssert(hallWorld.AssignHouse(hall.Id,f.Id),"HD2D hall occupancy");
        SettlementFixture.SleepHallReview(hallWorld,hall);
        await OpenSessionAsync(new WorldSession(_entry!,hallWorld,_profiles));_paused=true;_menu.Visible=false;_voices.Volume=0;_world.CancelCognition();_view.ReducedMotion=true;
        await Shot("town-hall-occupied",hall.Center,3.8f,"Funded test-fixture town hall with all three sleepers. Most props cleared by the construction fixture.");
        var size=DisplayServer.WindowGetSize();string folder=ProjectSettings.GlobalizePath($"res://reports/visuals/overhaul/hd2d-review-2026-12-03-{size.X}x{size.Y}");
        File.WriteAllText(Path.Combine(folder,"capture-manifest.json"),JsonSerializer.Serialize(new{GameVersion=ProjectSettings.GetSetting("application/config/version").AsString(),Seed=4317,Viewport=size.ToString(),Mode="mock",Source="actual native Godot renders; unchanged production art; staged building/occupant fixtures, no real-model or owner-save use",LogicalPlotSize=PlotTerrain.Size,FrongSourcePixels="23x26",TreeSourcePixels="48x64",BuildingArt="Canvas polygons and room pieces, not an existing sprite atlas",Frames=frames},new JsonSerializerOptions{WriteIndented=true}));
        GD.Print("FRONGLET_HD2D_REVIEW_OK normal=True close=True buildings=4 resident=True full_hall=True no_model_calls=True");GetTree().Quit();
    }
}
