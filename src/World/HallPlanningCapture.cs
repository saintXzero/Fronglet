using Godot;
using Fronglet.Persistence;
using Fronglet.Simulation;

namespace Fronglet.World;

public partial class FrongletApp
{
    // Disposable, mock-only acceptance fixture. Never opens an owner save or requests a real model.
    private async Task CaptureHallPlanningAsync()
    {
        _paused=true;_menu.Visible=false;_world.CancelCognition();_voices.Volume=0;
        var w=SettlementFixture.CreateLivingHall();var donor=w.Creatures[0].Id;var hallId=w.Buildings.Single().Id;
        await OpenSessionAsync(new WorldSession(_entry!,w,_profiles),false);
        _paused=true;_menu.Visible=false;_world.CancelCognition();
        HallProvisionPlan Plan()=>w.HallProvisionFor(donor)??throw new InvalidOperationException("Missing hall provisioning plan.");
        void Until(Func<bool> done,string label){for(int i=0;i<4000&&!done();i++)w.Step(.05f);InteractionAssert(done(),label);}
        async Task Inspect(string name,string status,string phase,string quantities)
        {
            await P6Until(()=>!IsInstanceValid(_boot)||!_boot!.IsVisibleInTree(),"Loading transition still covers the Planning inspector.",5);
            var actor=w.Creatures.Single(f=>f.Id==donor);
            _selected=donor;_view.Selected=donor;_selectedBuilding=null;_view.SelectedBuilding=null;_inspectorTab="planning";RebuildInspector();
            _camera.Position=PixelWorld.ToScreen(new(actor.Position.X,actor.Position.Y));_camera.ResetSmoothing();_targetZoom=1.6f;_camera.Zoom=Vector2.One*_targetZoom;
            await InteractionWait(.15);
            var labels=_inspectorContents.FindChildren("*","Label",true,false).OfType<Label>().Select(l=>l.Text).ToArray();
            InteractionAssert(_inspector.Visible&&labels.Contains("Hall food delivery: "+status)&&labels.Contains(phase)&&labels.Contains(quantities),"Planning inspector omitted actual hall task state: "+name);
            await CaptureVisualAsync(name);
        }
        async Task Reload(string label)
        {
            var prior=Plan();var stock=w.Buildings.Single(b=>b.Id==hallId).Stock.ToDictionary(x=>x.Key,x=>x.Value);
            InteractionAssert(await SaveCurrentAsync(),label+" save");
            await OpenSessionAsync(_library.Load(_entry!.Id),false);_paused=true;_menu.Visible=false;w=_world;w.CancelCognition();
            InteractionAssert(Plan()==prior&&stock.OrderBy(x=>x.Key).SequenceEqual(w.Buildings.Single(b=>b.Id==hallId).Stock.OrderBy(x=>x.Key)),label+" reload preserves task and actual stock");
        }
        InteractionAssert(SettlementFixture.ChooseLivingHallFixtureAction(w,donor,"provision_hall"),"mock fixture selected the captured provisioning choice");
        await Inspect("01-gather","active","-> Gather actual food","Gathered 0 / retained for meals 0 / deposited 0");
        Until(()=>Plan().Phase=="return","physically collected food");
        await Inspect("02-return","active","-> Return to the hall","Gathered 2 / retained for meals 0 / deposited 0");
        await Reload("carrying two portions");
        // Explicit survival stimulus in this mock-only native fixture, followed by ordinary rest.
        SettlementFixture.ExhaustLivingHallContributor(w,donor);w.Step(.05f);
        InteractionAssert(Plan().Status=="paused","delivery paused for exhaustion");
        await Inspect("03-paused","paused","-> Return to the hall","Gathered 2 / retained for meals 0 / deposited 0");
        await Reload("paused delivery");
        InteractionAssert(SettlementFixture.ChooseLivingHallFixtureAction(w,donor,"sleep"),"ordinary sleep action accepted");
        Until(()=>Plan().Phase=="deposit","rest and return resume delivery");
        await Inspect("04-deposit","active","-> Deposit owned portions","Gathered 2 / retained for meals 0 / deposited 0");
        Until(()=>Plan().Status=="completed","finite deposit completes");
        await Inspect("05-completed","completed","- Deposit owned portions","Gathered 2 / retained for meals 0 / deposited 2");
        await Reload("completed delivery");for(int i=0;i<50;i++)w.Step(.05f);
        InteractionAssert(Plan().Deposited==2&&w.Buildings.Single(b=>b.Id==hallId).Stock.GetValueOrDefault("mushroom")==2,"completed reload never deposits twice");
        await Inspect("06-completed-reload","completed","- Deposit owned portions","Gathered 2 / retained for meals 0 / deposited 2");
        var size=DisplayServer.WindowGetSize();GD.Print($"FRONGLET_HALL_PLANNING_OK mock=True size={size.X}x{size.Y} no_live_adoption=True");GetTree().Quit();
    }
}
