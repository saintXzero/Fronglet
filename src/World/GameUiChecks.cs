using Godot;
using Fronglet.Simulation;
namespace Fronglet.World;
public partial class FrongletApp
{
    private async Task CheckPlanInspectorAsync()
    {
        var before=_world.CaptureGameplay();var actors=_world.Creatures.Where(f=>!f.IsDead).Take(2).ToArray();if(actors.Length<2)return;
        var food=_world.Foods.First(f=>f.Portions>=2);var a=actors[0];var b=actors[1];
        var plan=new PersonalPlan(Guid.NewGuid(),a.Id,b.Id,"gather_food_for_peer","gather","active",food.Kind,food.Id,food.Position.X,food.Position.Y,b.Position.X,b.Position.Y,0,0,0,_world.Time,_world.Time+180,"Gather two portions, then return and share one.");
        _world.RestoreGameplay(before with{PersonalPlans=[plan]});_selected=a.Id;_inspectorTab="planning";RebuildInspector();await InteractionWait(.03);
        InteractionAssert(_inspectorContents.FindChildren("*","Label",true,false).OfType<Label>().Any(l=>l.Text.Contains("Gather two portions")),"Planning inspector omitted its actual persisted plan");
        if(OS.GetCmdlineUserArgs().Contains("--creation-ui-capture"))await CaptureVisualAsync("planning-inspector");
        _world.RestoreGameplay(before);_inspectorTab="overview";RebuildInspector();GD.Print("FRONGLET_PLAN_INSPECTOR_OK persisted_steps=True");
    }
    private async Task CheckGameUiAsync()
    {
        await CheckP6PauseRoutesAsync();_paused=true;SetTool("hand");CloseTools();
        var frong=_world.Creatures.First(f=>!f.IsDead);
        _camera.Position=PixelWorld.ToScreen(new(frong.Position.X,frong.Position.Y))+new Vector2(75,0);_camera.ResetSmoothing();await InteractionWait(.3);
        var target=GetViewport().GetCanvasTransform()*(PixelWorld.ToScreen(new(frong.Position.X,frong.Position.Y))-new Vector2(0,9));
        InteractionPointer(target,true);InteractionPointer(target,false);await InteractionWait(.04);
        InteractionAssert(_selected==frong.Id&&_inspector.Visible,"Frong inspector did not open");
        await CheckPlanInspectorAsync();
        var empty=Enumerable.Range(0,20).Select(i=>new Vector2(800+i%5*55,240+i/5*45)).First(p=>_view.Hit(GetViewport().GetCanvasTransform().AffineInverse()*p)==null);
        InteractionPointer(empty,true);InteractionPointer(empty,false);await InteractionWait(.04);
        InteractionAssert(_selected==null&&!_inspector.Visible,"clicking outside a Frong did not deselect");
        Vector2 cameraBefore=_camera.Position;InteractionPointer(empty,true);InteractionPointer(empty+new Vector2(75,30),null,new(75,30),MouseButtonMask.Left);InteractionPointer(empty+new Vector2(75,30),false);await InteractionWait(.05);
        InteractionAssert(_camera.Position.DistanceTo(cameraBefore)>20&&!_picking&&!_groundDrag,"empty-ground drag did not pan and release cleanly");
        InteractionAssert(await SaveCurrentAsync(),"manual game save failed");double previousTime=_world.Time;
        _world.Step(.5f);InteractionAssert(await SaveCurrentAsync(),"second checkpoint save failed");
        var backup=_library.ListBackups(_entry!.Id).First();_world.Step(.5f);double liveTime=_world.Time;
        var liveSnapshot=WorldSnapshots.Capture(_world);var restored=await Task.Run(()=>_library.RestoreBackup(_entry.Id,backup.BackupId,liveSnapshot,_profiles));
        await OpenSessionAsync(restored);_paused=true;
        InteractionAssert(Math.Abs(_world.Time-previousTime)<.001,"app rollback loaded wrong checkpoint");
        var rollForward=_library.ListBackups(_entry!.Id).First();
        InteractionAssert(Math.Abs(rollForward.SimulationTime-liveTime)<.001,"app rollback failed to preserve unsaved current point");
        GD.Print("FRONGLET_GAME_UI_OK inspector=True deselect=True ground_pan=True save=True rollback=True rollforward=True");
        var existing=_world.Creatures.First(f=>!f.IsDead);float existingHunger=existing.Hunger;var existingPersonality=existing.Personality;
        var preferences=PreferencesFor(_settings) with{Speed=2,DayLengthSeconds=720,VoiceLimit=3,VoiceVolume=.4f,VoiceSoundVersion="2.0",Translation=true,ReducedMotion=true,AutosaveEnabled=false,PersonalityDefaults=_settings.PersonalityDefaults with{Curiosity=.82f,Variation=.2f},StartingHunger=47,StartingEnergy=73,StartingHealth=91};await ApplyPreferencesAsync(preferences);
        InteractionAssert(_speed==2&&_world.Settings.DayLengthSeconds==720&&_voices.MaxVoices==3&&_voices.SoundVersion=="2.0"&&_view.ReducedMotion&&_translation,"settings controls did not reach actual world and presentation state");
        var preferencesSaved=_library.Load(_entry!.Id).World.Settings;var future=new SimulationWorld(preferencesSaved with{StartWithEgg=false});
        InteractionAssert(preferencesSaved.StartingHunger==47&&preferencesSaved.PersonalityDefaults.Curiosity==.82f&&future.Creatures.All(f=>f.Hunger==47&&f.Energy==73&&f.Health==91)&&existing.Hunger==existingHunger&&existing.Personality==existingPersonality,"new-creature settings failed to persist or rewrote existing individuals");
        _selected=_world.Creatures.First(f=>!f.IsDead).Id;_view.Selected=_selected;_menu.Visible=false;UpdateDeveloperControl();
        InteractionAssert(_developerButton is {Visible:false},"developer control must remain hidden by default");
        _settings=_world.Settings with{DevMode=true};_world.UpdatePreferences(_settings);UpdateDeveloperControl();
        InteractionAssert(_developerButton is {Visible:true},"enabled developer control did not follow the selected Frong");
        _developerButton!.EmitSignal(Button.SignalName.Pressed);await InteractionWait(.05);
        InteractionAssert(IsInstanceValid(_developerWindow),"developer control did not open its editor");
        var edits=_developerWindow!.FindChildren("*","SpinBox",true,false).Cast<SpinBox>().ToArray();InteractionAssert(edits.Length==13,"developer editor omitted supported traits or needs");edits[0].Value=61;edits[10].Value=.93;
        var apply=_developerWindow.FindChildren("*","Button",true,false).Cast<Button>().First(b=>b.Text=="Apply & save");apply.EmitSignal(Button.SignalName.Pressed);
        for(int i=0;i<100&&IsInstanceValid(_developerWindow);i++)await InteractionWait(.03);
        var edited=_world.Creatures.Single(f=>f.Id==_selected);var editSaved=_library.Load(_entry!.Id).World.Creatures.Single(f=>f.Id==_selected);
        InteractionAssert(edited.Health==61&&Math.Abs(edited.Personality.Curiosity-.93)<.001&&editSaved.Health==61,"developer editor failed to apply and persist its explicit edit");
        foreach(var member in _world.Creatures.ToArray())_world.LeaveConversation(member.Id);
        var peer=_world.Creatures.FirstOrDefault(f=>f.Id!=edited.Id&&!f.IsDead&&!f.Held);
        InteractionAssert(peer!=null,"developer walking fixture needs a living peer");
        _world.ApplyDeveloperEdit(edited.Id,new(){Health=edited.Health,Hunger=0,Energy=90,ObserverAffinity=edited.ObserverAffinity,ObserverTrust=edited.ObserverTrust,Personality=edited.Personality});var beforeVisit=_world.CaptureGameplay();
        ShowDeveloper(edited);await InteractionWait(.03);
        var targets=_developerWindow!.FindChildren("*","OptionButton",true,false).Cast<OptionButton>().Single();
        int targetIndex=Enumerable.Range(0,targets.ItemCount).First(i=>targets.GetItemText(i).StartsWith(peer!.Name+" ·",StringComparison.Ordinal));targets.Select(targetIndex);
        var walk=_developerWindow.FindChildren("*","Button",true,false).Cast<Button>().Single(b=>b.Text=="Walk over & talk");walk.EmitSignal(Button.SignalName.Pressed);
        for(int i=0;i<100&&IsInstanceValid(_developerWindow);i++)await InteractionWait(.03);
        InteractionAssert(_world.CaptureGameplay().FriendVisits?.Any(v=>v.ActorId==edited.Id&&v.FriendId==peer!.Id&&v.Developer)==true&&_library.Load(_entry!.Id).World.CaptureGameplay().FriendVisits?.Any(v=>v.ActorId==edited.Id)==true,"developer walking control failed to schedule and checkpoint its target");
        _world.RestoreGameplay(beforeVisit);await SaveCurrentAsync();
        GD.Print("FRONGLET_DEV_FRIEND_VISIT_UI_OK target=True callback=True saved=True");
        _settings=_world.Settings with{DevMode=false};_world.UpdatePreferences(_settings);UpdateDeveloperControl();InteractionAssert(!_developerButton.Visible,"developer control remained visible after disabling mode");
        GD.Print("FRONGLET_DEVELOPER_UI_OK gated=True selected_button=True editor=True persisted=True");
        var bootCheck=new Fronglet.UI.ModelBootScreen();_hud.AddChild(bootCheck);bootCheck.Initialize("Engine startup check",_profiles.Select(p=>p with{EnableThinking=true}).ToArray(),true);bootCheck.Report(new("Loading",_profiles[0].ApiModelId,"Waiting for loader"));
        InteractionAssert(!bootCheck.HasKnownProgress,"CRT startup invented a percentage when none was reported");bootCheck.Report(new("Loading",_profiles[0].ApiModelId,"Reported 37.5%",.375f));InteractionAssert(bootCheck.HasKnownProgress,"CRT startup ignored a reported percentage");
        bool fastRequested=false;bootCheck.UseFastMode=()=>fastRequested=true;bootCheck.Failed("Context exceeded fixture");var fastButton=bootCheck.FindChildren("*","Button",true,false).Cast<Button>().Single(b=>b.Text=="Use Thinking off and retry");fastButton.EmitSignal(Button.SignalName.Pressed);InteractionAssert(fastRequested,"CRT startup recovery button did not request explicit fast mode");bootCheck.QueueFree();await InteractionWait(.03);
        GD.Print("FRONGLET_CRT_BOOT_UI_OK unknown_progress=True reported_progress=True explicit_fast_recovery=True");
        await CheckNewWorldTransitionAsync();
        await CheckCognitionUiAsync();
        var eggSession=await Task.Run(()=>_library.Create("Egg care check",_settings with{StartWithEgg=true},_profiles));await OpenSessionAsync(eggSession);_paused=true;
        var egg=_world.Eggs.Single();_camera.Position=PixelWorld.ToScreen(new(egg.Position.X,egg.Position.Y))+new Vector2(75,0);_camera.ResetSmoothing();await InteractionWait(.3);
        var eggPoint=GetViewport().GetCanvasTransform()*(PixelWorld.ToScreen(new(egg.Position.X,egg.Position.Y))-new Vector2(0,12));InteractionPointer(eggPoint,true);InteractionPointer(eggPoint,false);await InteractionWait(.05);
        InteractionAssert(_selectedEgg==egg.Id&&_inspector.Visible,"egg care inspector did not open on egg click");
        foreach(string label in new[]{"Offer food","Clean gently","Play a little","Keep warm"})
        {var button=_inspectorContents.GetChildren().OfType<Button>().First(b=>b.Text==label);var point=button.GetGlobalRect().GetCenter();InteractionPointer(point,true);InteractionPointer(point,false);await InteractionWait(.03);}
        InteractionAssert(egg.Nourishment>35&&egg.Stimulation>15,"egg care buttons did not apply real care");
        for(int i=0;i<80;i++)_world.Step(1);await InteractionWait(.35);
        InteractionAssert(_world.Eggs.Count==0&&_world.Creatures.Count==1&&_world.Creatures[0].LifeStage=="juvenile"&&_selected==_world.Creatures[0].Id,"cared egg did not hatch and transition selection to the child");
        InteractionAssert(await SaveCurrentAsync(),"hatched world failed to save");
        GD.Print("FRONGLET_PREFERENCES_EGG_UI_OK settings=True real_care_buttons=True hatch=True child_selection=True save=True");
    }
    private async Task CheckNewWorldTransitionAsync()
    {
        var pending=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);bool hiddenAtCallback=false;
        var creation=new Fronglet.UI.CreateWorldWindow();AddChild(creation);creation.Initialize(_settings,_profiles,_=>{hiddenAtCallback=!creation.Visible;return pending.Task;},_lifetime.Token,worldSetups:new Fronglet.Persistence.WorldCreationSetupStore(Path.Combine(_library.RootDirectory,".creation-ui-setups")));Fronglet.UI.GameUi.Popup(creation,new(1000,780));await InteractionWait(.03);
        await CheckCreationTabsAsync(creation);
        if(OS.GetCmdlineUserArgs().Contains("--creation-ui-capture"))await CaptureVisualAsync("new-world");
        var begin=creation.FindChildren("*","Button",true,false).Cast<Button>().Single(b=>b.Text=="Create world");begin.EmitSignal(Button.SignalName.Pressed);
        InteractionAssert(hiddenAtCallback&&!creation.Visible,"new-world native window remained over model startup while its callback was pending");
        pending.SetException(new IOException("Creation failure fixture"));await InteractionWait(.06);
        InteractionAssert(creation.Visible&&!begin.Disabled&&creation.FindChildren("*","Label",true,false).Cast<Label>().Any(l=>l.Text=="Creation failure fixture"),"failed creation did not restore an editable new-world window");
        pending=new(TaskCreationOptions.RunContinuationsAsynchronously);begin.EmitSignal(Button.SignalName.Pressed);InteractionAssert(!creation.Visible,"retry left creation window visible");pending.SetResult(true);await InteractionWait(.06);
        InteractionAssert(!IsInstanceValid(creation),"successful creation did not retire the hidden settings window");
        GD.Print("FRONGLET_NEW_WORLD_TRANSITION_OK hidden_before_loading=True failure_restores=True success_closes=True");
    }
}
