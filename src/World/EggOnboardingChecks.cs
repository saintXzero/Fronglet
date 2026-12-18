using Fronglet.Simulation;
using Fronglet.UI;
using Godot;
namespace Fronglet.World;
public partial class FrongletApp
{
    // Run with --interaction-smoke --egg-onboarding-check. The clock is explicit; UI refresh uses real engine frames.
    private async Task CheckEggOnboardingAsync()
    {
        var settings=_settings with{StartWithEgg=true,Seed=4317,InitialPopulation=1,PopulationCap=2,GroundPopulationCap=2,AutosaveEnabled=false};
        var create=new CreateWorldWindow();AddChild(create);create.Initialize(settings,_profiles,_=>Task.CompletedTask,_lifetime.Token);
        GameUi.Popup(create,new(960,640));await InteractionWait(.1);
        CheckBox Option(string text)=>create.FindChildren("*","CheckBox",true,false).OfType<CheckBox>().Single(b=>b.Text==text);
        var eggOption=Option("Start with one egg");var visitorOption=Option("Allow one Ground visitor");
        InteractionAssert(!visitorOption.ButtonPressed&&!create.ReadDraft().Settings.AllowEggVisitor,"visitor not opt-in");
        visitorOption.ButtonPressed=true;eggOption.ButtonPressed=false;
        InteractionAssert(visitorOption.Disabled&&!create.ReadDraft().Settings.AllowEggVisitor,"adult start accepted visitor preview");
        eggOption.ButtonPressed=true;var draft=create.ReadDraft();
        InteractionAssert(draft.Settings.StartWithEgg&&draft.Settings.AllowEggVisitor,"native new-world checkbox did not reach settings");
        create.Hide();create.QueueFree();await InteractionWait(.1);
        var session=await Task.Run(()=>_library.Create("Onboarding check",draft.Settings with{Mode="mock",AutosaveEnabled=false},draft.Profiles));
        await OpenSessionAsync(session);StartWorld();_paused=true;_menu.Visible=false;
        var egg=_world.Eggs.Single();
        _selectedEgg=egg.Id;_view.SelectedEgg=egg.Id;_inspectorTab="overview";RebuildInspector();await InteractionWait(.06);
        Button Care(string text)=>_inspectorContents.GetChildren().OfType<Button>().Single(b=>b.Text==text);
        Label Meter()=>_inspectorContents.GetChildren().OfType<Label>().Single(l=>l.Text.Contains("Hatching "));
        var original=Meter();var focused=Care("Play a little");focused.GrabFocus();
        Care("Offer food").EmitSignal(Button.SignalName.Pressed);focused.EmitSignal(Button.SignalName.Pressed);
        var initial=Meter().Text.Split('\n').Last();
        for(int i=0;i<30;i++)_world.Step(1);
        await InteractionWait(.55);
        var text=Meter().Text.Split('\n').Last();GD.Print($"EGG_METER displayed={text} expected={egg.Incubation/SimulationWorld.EggIncubationSeconds:P0} initial={initial} same_focus={focused.HasFocus()}");
        InteractionAssert(ReferenceEquals(original,Meter())&&text=="Hatching 40%"&&focused.HasFocus(),"meter or focus changed incorrectly during passive care");
        InteractionAssert(_inspectorContents.GetChildren().OfType<Label>().Any(l=>l.Text=="Growing quietly"),"status did not update after care");
        for(int i=0;i<45;i++)_world.Step(1);await InteractionWait(.55);
        var host=_world.Creatures.Single();InteractionAssert(host.LifeStage=="juvenile"&&host.Id==egg.ChildId&&_selected==host.Id,"hatch or selection invalid");
        var invite=Care("Invite a Ground visitor");InteractionAssert(invite.Disabled,"juvenile could invite");
        for(int i=0;i<225;i++){if(host.Hunger>50)_world.CareFrong(host.Id,"feed");if(host.Stimulation<35)_world.CareFrong(host.Id,"play");_world.Step(1);}
        await InteractionWait(.55);
        GD.Print($"EGG_SOLO t={_world.Time} total={_world.Creatures.Count} stage={host.LifeStage} eggs={_world.Eggs.Count}");
        InteractionAssert(_world.Creatures.Count==1&&!invite.Disabled&&_selected==host.Id,"maturation did not unlock the opt-in invitation in place");
        InteractionAssert(await SaveCurrentAsync(),"pre-invitation save failed");
        ((ScrollContainer)_inspectorContents.GetParent()).EnsureControlVisible(invite);await InteractionWait(.16);
        var point=invite.GetGlobalRect().GetCenter();InteractionPointer(point,true);InteractionPointer(point,false);await InteractionWait(.16);
        var visitor=_world.Creatures.Single(f=>f.Id!=host.Id);
        InteractionAssert(_world.Creatures.Count==2&&visitor.Species=="ground"&&_world.CanWalk(visitor.Position)&&!_world.TryWelcomeEggVisitor(host.Id,out _),"one-shot arrival did not work");
        InteractionAssert(await SaveCurrentAsync(),"post-invitation save failed");
        var entry=_entry!.Id;
        for(int i=0;i<2;i++)
        {
            var reloaded=_library.Load(entry).World;
            InteractionAssert(reloaded.Creatures.Count==2&&reloaded.Creatures.Any(f=>f.Id==visitor.Id)&&!reloaded.TryWelcomeEggVisitor(host.Id,out _),"SQLite reload duplicated or forgot visitor");
        }
        var previous=_library.ListBackups(entry).First();var rollback=_library.RestoreBackup(entry,previous.BackupId);
        InteractionAssert(rollback.World.Creatures.Count==1&&rollback.World.TryWelcomeEggVisitor(host.Id,out _)&&rollback.World.Creatures.Last().Id==visitor.Id,"rollback did not restore the opportunity and stable identity");
        GD.Print("FRONGLET_EGG_ONBOARDING_OK native_creation=True no_auto_spawn=True focus_retained=True visitor_pointer=True sqlite_reloads=2 rollback=True providers=mock");
    }
}
