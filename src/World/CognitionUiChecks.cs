using Godot;
using Fronglet.Inference;
using Fronglet.UI;
namespace Fronglet.World;
public partial class FrongletApp
{
    // Opt-in engine fixture: no model calls and no owner world is opened.
    private async Task CheckCognitionUiAsync(bool capture=false)
    {
        _menu.Visible=false;var person=_world.Creatures.First(f=>!f.IsDead);_selected=person.Id;_view.Selected=person.Id;
        _inspectorTab="relationships";RebuildInspector();
        InteractionAssert(_inspectorContents.FindChildren("*","Tree",true,false).Count==1,"Bonds omitted the personal influence tree");
        if(capture)await CaptureVisualAsync("cognition-personal-bonds");
        _world.PlayerGiveItem(person.Id,"apple",1);_world.CareFrong(person.Id,"play");_inspectorTab="journal";RebuildInspector();
        InteractionAssert(_inspectorContents.FindChildren("*","Label",true,false).Cast<Label>().Any(l=>l.Text.StartsWith("REMEMBERED EVENTS")),"Events omitted the persistent observation journal");
        if(capture)await CaptureVisualAsync("cognition-events");
        ShowMindLimits();await InteractionWait(.03);var limits=GetChildren().OfType<Window>().Single(w=>w.Title=="Inference permits and reflection");
        var fields=limits.FindChildren("*","SpinBox",true,false).Cast<SpinBox>().ToArray();fields[0].Value=3;fields[1].Value=10;fields[2].Value=90;
        limits.FindChildren("*","Button",true,false).Cast<Button>().Single(b=>b.Text=="Apply & save").EmitSignal(Button.SignalName.Pressed);
        for(int i=0;i<150&&!limits.FindChildren("*","Label",true,false).Cast<Label>().Any(l=>l.Text=="Saved for this world.");i++)await InteractionWait(.02);
        var saved=_library.Load(_entry!.Id).World.Settings.Minds;
        InteractionAssert(saved.InferencePermits==3&&saved.ActiveTalkers==10&&saved.MeditationInterval==90,"mind limits failed to reach the saved world");
        if(capture)await CaptureVisualAsync("cognition-permit-settings");limits.QueueFree();await InteractionWait(.03);_menu.Visible=false;
        var window=new PlayCalibrationWindow();AddChild(window);int applies=0;bool hidden=false;
        window.Initialize(_profiles,40,ProjectSettings.GlobalizePath("res://work/mock-calibration"),_=>{applies++;hidden=!window.Visible;return Task.CompletedTask;},_lifetime.Token);GameUi.Popup(window,new(960,750));
        var turns=Enumerable.Range(0,2).Select(i=>new CalibrationTurn(Guid.NewGuid(),Guid.NewGuid(),_profiles[0].RegistryId,i,true,0,10,"Mock reply",null)).ToArray();
        var trial=new CalibrationTrial("normal",2,2,1,1,.1,turns,20,10,0,0,[],1);
        var good=new PlayPreset("normal","Mock UI fixture · no hardware measurement",true,"Mock success",new(),_profiles,[trial]);var bad=good with{Name="slow",Verified=false,Status="Mock failure"};
        window.ShowReport(new(DateTimeOffset.UtcNow,2,new("Mock CPU · not measured",1,null,null,"UI fixture"),[],[],[],[good,bad],false,"Mock UI report only."),"Mock fixture · no file written");
        var buttons=window.FindChildren("*","Button",true,false).Cast<Button>().ToArray();var use=buttons.Single(b=>b.Text=="Use normal");
        InteractionAssert(!use.Disabled&&buttons.Single(b=>b.Text=="Use slow").Disabled&&applies==0,"calibration applied automatically or enabled a failed preset");
        if(capture)await CaptureVisualAsync("cognition-calibration-controls");use.EmitSignal(Button.SignalName.Pressed);await InteractionWait(.04);
        InteractionAssert(applies==1&&hidden&&window.Visible,"preset callback did not hide its window before startup and restore it afterward");
        buttons.Single(b=>b.Text=="Close").EmitSignal(Button.SignalName.Pressed);await InteractionWait(.03);_inspectorTab="overview";RebuildInspector();
        GD.Print("FRONGLET_COGNITION_UI_OK personal_tree=True journal=True permits_saved=True explicit_preset=True failed_preset_disabled=True hidden_during_apply=True mock_report=True");
    }
    private async Task CaptureMeditationAsync()
    {
        var fixture=new Fronglet.Simulation.SimulationWorld(new(){InitialPopulation=2});var snapshot=Fronglet.Simulation.WorldSnapshots.Capture(fixture);
        fixture=Fronglet.Simulation.WorldSnapshots.Restore(snapshot with{Gameplay=snapshot.Gameplay! with{SelfReviews=snapshot.Gameplay!.SelfReviews!.Select(s=>s with{Next=.01}).ToList()}});fixture.Step(.05f);
        await using var scheduler=new CognitionScheduler(new PendingReviewFixture(),2,2,10);fixture.QueueDecisions(scheduler);
        InteractionAssert(fixture.Creatures.Any(f=>f.Action=="meditate"),"due Frong did not enter the sitting meditation pose");
        var camera=_camera.Position;var zoom=_camera.Zoom;bool ui=_gameUi.Visible;_gameUi.Visible=false;_view.World=fixture;_view.Selected=fixture.Creatures[0].Id;_camera.Position=PixelWorld.ToScreen(new(fixture.Creatures[0].Position.X,fixture.Creatures[0].Position.Y));_camera.ResetSmoothing();_camera.Zoom=Vector2.One*3;
        try{await InteractionWait(.2);await CaptureVisualAsync("cognition-sitting-review");}
        finally{_view.World=_world;_view.Selected=_selected;_camera.Position=camera;_camera.Zoom=zoom;_camera.ResetSmoothing();_gameUi.Visible=ui;}
    }
    private sealed class PendingReviewFixture:IInferenceProvider
    {
        public string Label=>"MOCK visual fixture · no model requests";
        public async Task<Decision> DecideAsync(DecisionContext context,CancellationToken token){await Task.Delay(Timeout.Infinite,token);throw new OperationCanceledException(token);}
    }
}
