using Godot;
using Fronglet.UI;
namespace Fronglet.World;
public partial class FrongletApp
{
    /// <summary>Deterministic, opt-in screenshots of real UI controls. Never opens a network connection.</summary>
    private async Task RunUiVisualCaptureAsync()
    {
        _paused=true;_menu.Visible=false;CloseTools();_selected=null;RebuildInspector();
        ShowTools("buildings");await InteractionWait(.1);await CaptureVisualAsync("ui-buildings");CloseTools();
        var frong=_world.Creatures.First(f=>!f.IsDead);_world.PlayerGiveItem(frong.Id,"apple",3);_world.PlayerGiveItem(frong.Id,"timber",8);_world.PlayerGiveItem(frong.Id,"axe",1);_world.EquipTool(frong.Id,"axe");
        _selected=frong.Id;_view.Selected=_selected;_inspectorTab="inventory";int before=frong.PersonalInventory.Count("apple");RebuildInspector();
        if(frong.PersonalInventory.Count("apple")!=before)throw new InvalidOperationException("Inspecting items mutated ownership");
        await CaptureVisualAsync("ui-personal-items");_inspectorTab="mind";RebuildInspector();await CaptureVisualAsync("ui-awareness");
        await CheckCognitionUiAsync(true);
        await CaptureMeditationAsync();
        _selected=null;RebuildInspector();_menu.Visible=true;await CaptureVisualAsync("ui-pause-menu");
        var preferences=new SettingsWindow();AddChild(preferences);preferences.Initialize(PreferencesFor(_settings),_=>Task.CompletedTask,()=>{},_profiles,true,_lifetime.Token);GameUi.Popup(preferences,new(1100,750));
        foreach(var category in new[]{(0,"gameplay"),(1,"graphics"),(2,"audio"),(3,"models")}){preferences.SelectCategory(category.Item1);await InteractionWait(.08);await CaptureVisualAsync("ui-settings-"+category.Item2);}preferences.SelectCategory(1);var graphics=preferences.FindChildren("*","ScrollContainer",true,false).OfType<ScrollContainer>().Single(x=>x.IsVisibleInTree());graphics.ScrollVertical=(int)graphics.GetVScrollBar().MaxValue;await InteractionWait(.08);await CaptureVisualAsync("ui-settings-interface");preferences.QueueFree();await InteractionWait(.05);
        var models=new ModelSettingsWindow();AddChild(models);models.Initialize(_profiles,_=>Task.CompletedTask,_lifetime.Token);GameUi.Popup(models,new(900,690));await InteractionWait(.1);await CaptureVisualAsync("ui-models");
        var modelScroll=models.FindChildren("*","ScrollContainer",true,false).Cast<ScrollContainer>().First();modelScroll.ScrollVertical=(int)modelScroll.GetVScrollBar().MaxValue;await InteractionWait(.08);await CaptureVisualAsync("ui-model-prompts");models.QueueFree();await InteractionWait(.05);
        var personalities=new PopulationDefaultsWindow();AddChild(personalities);personalities.Initialize(new(_settings.PersonalityDefaults,_settings.StartingHunger,_settings.StartingEnergy,_settings.StartingHealth),_=>{});GameUi.Popup(personalities,new(760,760));await InteractionWait(.1);await CaptureVisualAsync("ui-personalities");personalities.QueueFree();await InteractionWait(.05);
        var benchmark=new BenchmarkWindow();AddChild(benchmark);benchmark.Initialize(_profiles,ProjectSettings.GlobalizePath("user://benchmarks"),_lifetime.Token,_world.Creatures.Where(f=>!f.IsDead).Select(f=>new Fronglet.Inference.BenchmarkParticipant(f.Id,f.Name,f.ModelProfile)).ToArray());GameUi.Popup(benchmark,new(940,720));await InteractionWait(.1);await CaptureVisualAsync("ui-current-test");benchmark.QueueFree();await InteractionWait(.05);
        var crt=new ModelBootScreen();_hud.AddChild(crt);crt.Initialize("CRT render preview · mock, no model loading",_profiles.Select(p=>p with{EnableThinking=true}).ToArray(),false);crt.Report(new("Mock preview","","Visual fixture only. Actual startup uses real loader events."));await InteractionWait(.2);await CaptureVisualAsync("crt-startup-preview");crt.Failed("Startup recovery preview · no API request was made.");await CaptureVisualAsync("crt-recovery-preview");crt.QueueFree();await InteractionWait(.05);
        _menu.Visible=false;_gameUi.Visible=false;_hub.Visible=true;await _hub.RefreshAsync();await CaptureVisualAsync("ui-world-library");
        var library=new SaveBrowserWindow();AddChild(library);library.Initialize(_library,_=>{},_=>{},()=>{},_lifetime.Token);GameUi.Popup(library,new(920,690));await InteractionWait(.15);await CaptureVisualAsync("ui-load-save");library.QueueFree();await InteractionWait(.05);
        var creationPending=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);var creation=new CreateWorldWindow();AddChild(creation);creation.Initialize(_settings,_profiles,_=>creationPending.Task,_lifetime.Token);GameUi.Popup(creation,new(740,730));await InteractionWait(.1);await CaptureVisualAsync("ui-new-world");
        creation.FindChildren("*","Button",true,false).Cast<Button>().Single(b=>b.Text=="Create world").EmitSignal(Button.SignalName.Pressed);
        InteractionAssert(!creation.Visible,"new-world settings obscured the CRT during pending creation");var transition=new ModelBootScreen();_hud.AddChild(transition);transition.Initialize("New-world transition · mock visual check",_profiles,true);transition.Report(new("Mock preview","","Settings are hidden while startup is pending. No model calls."));await InteractionWait(.15);await CaptureVisualAsync("crt-world-settings-cleared");creationPending.SetResult(true);transition.QueueFree();await InteractionWait(.05);
        _hub.Visible=false;_gameUi.Visible=true;_inspectorTab="overview";GD.Print("FRONGLET_UI_CAPTURE_OK ownership_unchanged=True");
    }
}
