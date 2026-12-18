using Godot;
using Fronglet.Simulation;
using Fronglet.Inference;
using Fronglet.Persistence;
using Fronglet.UI;

namespace Fronglet.World;

public partial class FrongletApp
{
    private static void P6Click(Node root,string caption)
    {
        var button=root.FindChildren("*","Button",true,false).OfType<Button>().Single(b=>b.Text==caption);
        InteractionAssert(!button.Disabled&&button.IsVisibleInTree(),"P6 action inaccessible: "+caption);
        button.EmitSignal(Button.SignalName.Pressed);
    }
    private async Task P6Until(Func<bool> ready,string reason,double seconds=20)
    {
        ulong end=Time.GetTicksMsec()+(ulong)(seconds*1000);
        while(!ready()&&Time.GetTicksMsec()<end)await InteractionWait(.025);
        InteractionAssert(ready(),reason);
    }
    private static void P6Escape(Window window)=>window.EmitSignal(Window.SignalName.WindowInput,new InputEventKey{Keycode=Key.Escape,Pressed=true});
    private async Task CheckP6PauseRoutesAsync(bool capture=false)
    {
        if(!_menu.Visible)P6Click(_gameUi,"≡  Menu");
        InteractionAssert(_paused&&_menu.Visible&&_pauseActions.Visible,"P6 pause did not stop the world");
        InteractionAssert(_pauseActions.GetChildren().OfType<Button>().Select(b=>b.Text).SequenceEqual(new[]{"Return to world","Save/load","Settings","Save and return to main menu","Save and exit game"}),"P6 five primary actions/order");
        InteractionAssert(_menu.FindChildren("*","Label",true,false).OfType<Label>().Any(l=>l.Text=="Simulation paused"),"P6 heading missing");
        double time=_world.Time;
        if(capture)await CaptureVisualAsync("pause");
        P6Click(_pauseActions,"Save/load");InteractionAssert(_savePage&&_saveActions.Visible&&!_pauseActions.Visible,"P6 save child did not replace primary actions");
        if(capture)await CaptureVisualAsync("save-load");
        P6Click(_saveActions,"Back");InteractionAssert(!_savePage&&_paused,"P6 back resumed the world");
        P6Click(_pauseActions,"Save/load");ToggleMenu();InteractionAssert(!_savePage&&_paused,"P6 escape from save child resumed the world");
        P6Click(_pauseActions,"Settings");await InteractionWait(.04);var settings=_settingsWindow!;
        var tabs=settings.FindChildren("*","TabContainer",true,false).OfType<TabContainer>().Single();
        InteractionAssert(Enumerable.Range(0,5).Select(tabs.GetTabTitle).SequenceEqual(new[]{"Gameplay","Graphics & interface","Audio","Models & performance","Developer"})&&tabs.IsTabHidden(4)==!_settings.DevMode,"P6 settings categories/developer gate");
        ToggleMenu();InteractionAssert(_paused&&_menu.Visible,"P6 parent escape while modal open resumed the world");
        P6Escape(settings);await P6Until(()=>!IsInstanceValid(settings),"P6 settings escape did not return");
        InteractionAssert(_paused&&_world.Time==time,"P6 child navigation advanced world time");
        if(OS.GetCmdlineUserArgs().Contains("--p6-keyboard-review"))await CheckP6KeyboardAsync();
        _interfaceBusy=true;
        try{StartWorld();ToggleMenu();ReturnToHub();RequestExit();InteractionAssert(_paused&&_menu.Visible&&_entry!=null&&!_closing,"P6 busy command bypassed guard");}
        finally{_interfaceBusy=false;}
        P6Click(_pauseActions,"Return to world");InteractionAssert(!_paused&&!_menu.Visible,"P6 explicit resume failed");
        var viewport=GetViewport().GetVisibleRect();InteractionAssert(_toolbar.Count==5&&_toolbar.Values.All(b=>viewport.Encloses(b.GetGlobalRect())),"P6 five-icon toolbar outside visible viewport");
        if(capture)await CaptureVisualAsync("world-toolbar");
        GD.Print("FRONGLET_P6_ROUTES_OK exact=True modal=True busy=True");
    }
    private async Task RunP6MenuCheckAsync(bool capture)
    {
        // Arrange two actual mock actors in a valid restored conversation; use production inference and presentation thereafter.
        PauseForInterface();var snapshot=WorldSnapshots.Capture(_world);var first=snapshot.Creatures[0];var second=snapshot.Creatures[1];
        var a=_world.FindLand(new(760,560));var b=_world.FindLand(a+new System.Numerics.Vector2(36,0));var center=(a+b)*.5f;
        var positions=new[]{a,b};var actors=snapshot.Creatures.Select((f,i)=>f with{X=positions[i].X,Y=positions[i].Y,TargetX=positions[i].X,TargetY=positions[i].Y,Hunger=0,Energy=90,Action="converse",VelocityX=0,VelocityY=0}).ToList();
        var lines=new List<ConversationLine>{new(first.Id,"What do you enjoy doing?",snapshot.Time,Id:Guid.NewGuid())};
        var chat=new ConversationGameplaySave(Guid.NewGuid(),first.Id,second.Id,snapshot.Time,"talk",second.Id,snapshot.Time,snapshot.Time+20,lines,lines[0].Text,CenterX:center.X,CenterY:center.Y);
        var gameplay=snapshot.Gameplay! with{Conversations=[chat],Frongs=snapshot.Gameplay!.Frongs.Select(f=>f.Id==first.Id?f with{ConversationPartnerId=second.Id,FaceX=b.X,FaceY=b.Y}:f with{ConversationPartnerId=first.Id,FaceX=a.X,FaceY=a.Y}).ToList()};
        _world.CancelCognition();_world=WorldSnapshots.Restore(snapshot with{Creatures=actors,Gameplay=gameplay});_view.World=_world;
        P6Click(_pauseActions,"Return to world");
        await P6Until(()=>_world.Conversations.Any(c=>c.PresentationSubmitted&&c.PresentationId.HasValue),"P6 mock speech did not enter presentation",25);
        var speech=_world.Conversations.First(c=>c.PresentationId.HasValue);P6Click(_gameUi,"≡  Menu");double time=_world.Time,elapsed=speech.PresentationElapsed;var playback=speech.PresentationId;
        P6Click(_pauseActions,"Settings");await InteractionWait(.04);var settings=_settingsWindow!;settings.SelectCategory(2);
        if(capture)await CaptureVisualAsync("settings-audio");
        var soundSystem=settings.FindChildren("*","OptionButton",true,false).OfType<OptionButton>().Single(o=>o.Name=="SpeechSystem");soundSystem.Select(1);
        P6Click(settings,"Voice preview");await InteractionWait(.05);var preview=settings.GetChildren().OfType<AcceptDialog>().Single();int words=_world.Language.Count;
        P6Click(preview,"Listen to this world's words");bool heard=false;for(int i=0;i<60;i++){await InteractionWait(.025);heard|=_voices.ActivePreviewVoices>0;}
        InteractionAssert(heard&&_voices.ActiveWorldAudibleVoices==0&&_world.Time==time&&speech.PresentationId==playback&&speech.PresentationElapsed==elapsed&&_world.Language.Count==words,"P6 preview leaked into paused world or vocabulary");
        P6Escape(preview);await P6Until(()=>!IsInstanceValid(preview),"P6 preview escape failed");
        for(int tab=0;tab<4;tab++){settings.SelectCategory(tab);if(capture)await CaptureVisualAsync("settings-"+tab);}
        settings.SelectCategory(0);P6Click(settings,"Personality");await InteractionWait(.05);
        var population=settings.GetChildren().OfType<PopulationDefaultsWindow>().Single();var fields=population.FindChildren("*","SpinBox",true,false).OfType<SpinBox>().ToArray();
        InteractionAssert(fields.Length==6&&population.FindChildren("*","HSlider",true,false).OfType<HSlider>().Count()==18&&Math.Abs(fields[0].Value-11.37)<.001&&double.TryParse(fields[0].GetLineEdit().Text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double displayed)&&Math.Abs(displayed-11.37)<.001,"P6 numeric initialization after native frame");
        if(capture)await CaptureVisualAsync("starting-needs");P6Click(population,"Use these defaults");await P6Until(()=>!IsInstanceValid(population),"P6 population child remained open");
        P6Click(settings,"Apply & save world");await P6Until(()=>!IsInstanceValid(settings)&&!_interfaceBusy,"P6 settings save failed");
        InteractionAssert(_settings.VoiceSoundVersion=="2.0"&&_voices.SoundVersion=="2.0"&&_settings.SimulationSpeed==1.37f&&_settings.VoiceVolume==.437f&&_settings.StartingHunger==11.37f&&_settings.PersonalityDefaults.Curiosity==.823f&&_paused,"P6 unedited numeric settings rounded or resumed world");
        await CheckP6PauseRoutesAsync(capture);P6Click(_gameUi,"≡  Menu");
        var other=_library.Create("P6 independent world",_defaults,_defaultProfiles);var originalDefaults=_defaultProfiles.ToArray();
        var named=SetupStore.Save(NamedModelSetup.From("P6 isolated alternate",_profiles.Select(p=>p with{ApiModelId="alternate-"+p.ApiModelId}).ToArray(),_settings with{Minds=_settings.Minds with{InferencePermits=3}}));
        P6Click(_pauseActions,"Settings");await InteractionWait(.04);settings=_settingsWindow!;settings.SelectCategory(3);P6Click(settings,"Named model setups");await InteractionWait(.05);
        var setup=settings.GetChildren().OfType<NamedSetupWindow>().Single();var picker=setup.FindChildren("*","OptionButton",true,false).OfType<OptionButton>().First(o=>Enumerable.Range(0,o.ItemCount).Any(i=>o.GetItemText(i)==named.Name));
        int choice=Enumerable.Range(0,picker.ItemCount).Single(i=>picker.GetItemText(i)==named.Name);picker.Select(choice);picker.EmitSignal(OptionButton.SignalName.ItemSelected,(long)choice);
        if(capture)await CaptureVisualAsync("named-setup-copy");P6Click(setup,"Copy into this world");await P6Until(()=>!IsInstanceValid(setup)&&!_interfaceBusy&&_modelReady,"P6 named setup application failed",45);
        InteractionAssert(_profiles.SequenceEqual(named.Profiles)&&_library.Load(_entry!.Id).Profiles.SequenceEqual(named.Profiles)&&_library.Load(other.Entry.Id).Profiles.SequenceEqual(originalDefaults)&&_defaultProfiles.SequenceEqual(originalDefaults)&&_paused,"P6 named setup crossed world/default scope");
        P6Escape(settings);await P6Until(()=>!IsInstanceValid(settings),"P6 settings close failed");
        P6Click(_pauseActions,"Save/load");P6Click(_saveActions,"Save checkpoint");await P6Until(()=>!_saveBusy,"P6 checkpoint did not finish");
        var backup=_library.ListBackups(_entry!.Id).First();_world.Step(.5f,false);double unsaved=_world.Time;
        P6Click(_saveActions,"Previous saves");await P6Until(()=>GetChildren().OfType<Window>().Any(w=>w.Title=="Previous saves"&&w.FindChildren("*","Button",true,false).OfType<Button>().Any(b=>b.Text=="Restore")),"P6 backup list not loaded");
        var backups=GetChildren().OfType<Window>().Single(w=>w.Title=="Previous saves");if(capture)await CaptureVisualAsync("previous-saves");
        backups.FindChildren("*","Button",true,false).OfType<Button>().First(b=>b.Text=="Restore").EmitSignal(Button.SignalName.Pressed);
        await P6Until(()=>!IsInstanceValid(backups)&&!_interfaceBusy&&_modelReady,"P6 rollback did not finish",45);
        InteractionAssert(_paused&&_savePage&&_world.Time==backup.SimulationTime&&_library.ListBackups(_entry!.Id).First().SimulationTime==unsaved,"P6 rollback lost unsaved progress or resumed");
        P6Click(_saveActions,"Back");var library=_library;var entry=_entry;var scheduler=_cognition;
        string blocked=Path.Combine(_p6FixtureRoot!,"blocked-world-root");File.WriteAllText(blocked,"P6 failure fixture");_library=new WorldLibrary(blocked);
        try
        {
            P6Click(_pauseActions,"Save and return to main menu");await P6Until(()=>!_interfaceBusy,"P6 failed return stuck");
            InteractionAssert(_entry==entry&&ReferenceEquals(_cognition,scheduler)&&_menuMode.Text.Contains("Save failed"),"P6 failed return discarded live world");
            P6Click(_pauseActions,"Save and exit game");await P6Until(()=>!_closing,"P6 failed exit stuck");
            InteractionAssert(_entry==entry&&ReferenceEquals(_cognition,scheduler)&&_menuMode.Text.Contains("saving failed"),"P6 failed exit discarded live world");
        }finally{_library=library;}
        string id=_entry!.Id;P6Click(_pauseActions,"Save and return to main menu");await P6Until(()=>_world==null&&_hub.Visible&&!_interfaceBusy,"P6 return did not finish",45);
        InteractionAssert(_cognition==null&&!_modelReady&&_worldBackendLock==null,"P6 return left active backend");
        P6Click(_hub,"Continue");await P6Until(()=>_entry?.Id==id&&_modelReady&&!_hubTransitionBusy,"P6 continue did not reopen saved world",45);
        P6Click(_gameUi,"≡  Menu");GD.Print("FRONGLET_P6_MENU_OK preview=True settings=True profile_scope=True rollback=True failed_save=True lazy_return=True");P6Click(_pauseActions,"Save and exit game");
        await InteractionWait(40);throw new TimeoutException("P6 save-and-exit did not quit the fixture.");
    }
    private async Task RunP6HubCheckAsync()
    {
        InteractionAssert(_entry==null&&_world==null&&!_modelReady&&_worldBackendLock==null,"P6 hub eager-loaded world/backend");
        P6Click(_hub,"Settings");await InteractionWait(.05);var settings=_settingsWindow!;P6Click(settings,"Save new-world defaults");await P6Until(()=>!IsInstanceValid(settings),"P6 hub defaults save failed");
        P6Click(_hub,"Model Setups");await InteractionWait(.05);var setups=GetChildren().OfType<NamedSetupWindow>().Single();
        InteractionAssert(setups.FindChildren("*","Button",true,false).OfType<Button>().Any(b=>b.Text=="Open Benchmark"&&b.IsVisibleInTree()&&!b.Disabled),"P6 named setups missing Benchmark action");
        P6Escape(setups);await P6Until(()=>!IsInstanceValid(setups),"P6 hub setups did not close");
        var benchmark=_hub.FindChildren("*","Button",true,false).OfType<Button>().Single(b=>b.Text=="Benchmark");
        InteractionAssert(benchmark.AccessibilityName=="Benchmark"&&benchmark.TooltipText.Contains("Benchmark"),"P6 Benchmark navigation name or tooltip is stale");
        P6Click(_hub,"Benchmark");await P6Until(()=>IsInstanceValid(_labWindow)&&_labWindow!.Visible,"P6 Benchmark window did not open");
        var window=_labWindow!;
        var labels=window.FindChildren("*","Label",true,false).OfType<Label>().Where(l=>l.IsVisibleInTree()).Select(l=>l.Text).ToArray();
        InteractionAssert(window.Title=="Fronglet · Benchmark"&&labels.Contains("Benchmark")&&labels.Contains("Ready. No backend has been contacted."),"P6 Benchmark title, visible heading or idle state missing");
        InteractionAssert(_world==null&&_entry==null&&!_modelReady&&_worldBackendLock==null,"P6 opening hub tools loaded world/backend");
        GD.Print("FRONGLET_BENCHMARK_RENAME_OK hub=True accessible_name=True title=True heading=True idle=True");
        // Native close while the idle lab is open must use coordinated hub drain, not a world checkpoint.
        Notification((int)NotificationWMCloseRequest);
        await InteractionWait(40);throw new TimeoutException("P6 hub exit did not quit the fixture.");
    }
}
