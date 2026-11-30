using Godot;
using Fronglet.Inference;
using Fronglet.Simulation;
using NVector=System.Numerics.Vector2;

namespace Fronglet.World;

public partial class FrongletApp
{
    // Opt-in mock fixture, using captured and validated decisions, not a live adoption result.
    private async Task CaptureSettlementAsync()
    {
        _paused=true;_menu.Visible=false;_world.CancelCognition();_voices.Volume=0;
        var w=SettlementFixture.CreateWithHallGoal(_settings);
        await OpenSessionAsync(new Fronglet.Persistence.WorldSession(_entry!,w,_profiles));_paused=true;_menu.Visible=false;_world.CancelCognition();
        var site=w.ConstructionSites.Single();
        void SelectSite()
        {
            _selected=null;_view.Selected=null;_selectedBuilding=site.Id;_view.SelectedBuilding=site.Id;RebuildInspector();
            _camera.Position=PixelWorld.ToScreen(new(site.Position.X+20,site.Position.Y+20));_camera.ResetSmoothing();_targetZoom=2.2f;_camera.Zoom=Vector2.One*_targetZoom;
        }
        void Until(Func<bool> done,string label){for(int i=0;i<3600&&!done();i++)w.Step(.05f);InteractionAssert(done(),label);}
        SelectSite();await InteractionWait(.25);await CaptureVisualAsync("01-reserved-site");
        Until(()=>w.ConstructionSites.Single().Delivered>0,"P5 fixture first actual delivery");SelectSite();await InteractionWait(.2);await CaptureVisualAsync("02-delivered-timber");
        Until(()=>w.ConstructionSites.Single().Work>=5,"P5 fixture timed work");SelectSite();await InteractionWait(.2);await CaptureVisualAsync("03-construction-progress");
        InteractionAssert(await SaveCurrentAsync(),"P5 fixture checkpoint save");var before=w.TimberTotals();var savedSite=w.ConstructionSites.Single();
        await OpenSessionAsync(_library.Load(_entry!.Id));_paused=true;_menu.Visible=false;w=_world;InteractionAssert(w.TimberTotals()==before&&w.ConstructionSites.Single()==savedSite&&w.SettlementGoals.Count>0,"P5 persisted goal and escrow");
        Until(()=>w.Buildings.Any(b=>b.Id==site.Id),"P5 fixture saved construction completes");var hall=w.Buildings.Single(b=>b.Id==site.Id);
        InteractionAssert(hall.SleepingSlots.Length==3&&hall.ConsumedTimber==20,"P5 hall cost and three beds");
        foreach(var f in w.Creatures.Take(3))InteractionAssert(w.AssignHouse(hall.Id,f.Id),"P5 fixture free bed");
        InteractionAssert(!w.AssignHouse(hall.Id,w.Creatures[3].Id),"P5 fixture rejects fourth bed");
        var donor=w.Creatures[0];InteractionAssert(w.BeginPickup(donor.Id),"P5 fixture player pickup");w.ReleasePickup(donor.Id,hall.Center);InteractionAssert(w.PlayerGiveItem(donor.Id,"berries",2)&&w.DepositItem(donor.Id,hall.Id,"berries",2),"P5 fixture finite food donation");
        SelectSite();await InteractionWait(.2);await CaptureVisualAsync("04-completed-hall-inspector");
        InteractionAssert(_view.HitBuilding(PixelWorld.ToScreen(new(hall.Center.X,hall.Center.Y)))==hall.Id,"P5 normal hit testing selects hall");
        _world.CancelCognition();GD.Print("FRONGLET_P5_CAPTURE_OK mock=True no_live_adoption=True");GetTree().Quit();
    }
}
