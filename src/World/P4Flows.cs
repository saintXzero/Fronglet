using Fronglet.Inference;
using Fronglet.UI;
using Godot;

namespace Fronglet.World;

public partial class FrongletApp
{
    // A real hub tool resolves its exact backend only on Run, under the exclusive lease.
    private SelectedToolBackend NewSelectedToolBackend()=>new(selected=>SelectedBackendRoute()==Fronglet.Inference.Backends.V004BackendRoute.Bionic?null:SelectedDirectMapping(selected));
    private ConversationPreviewSession CreateSelectedPreviewSession()=>NewSelectedToolBackend().Preview();
    private FileStream? _worldBackendLock;
    private CapacityLabWindow? _labWindow;
    private NamedSetupStore? _setupStore;
    private NamedSetupStore SetupStore=>_setupStore??=new(ProjectSettings.GlobalizePath("user://model-setups"));
    private async Task CheckHubBackendAsync()
    {
        if(_closing||_interfaceBusy||IsInstanceValid(_labWindow)||_benchmarkOpen||_calibrationOpen)throw new InvalidOperationException("Close and drain the backend tool first.");
        if(_entry==null&&_worldBackendLock!=null){string? cleanup=await ReleaseWorldModelsAsync();if(cleanup!=null)throw new InvalidOperationException(cleanup);}
    }
    private void ShowNamedSetups()
    {
        if(MenuOperationBusy||_entry!=null)return;
        var window=new NamedSetupWindow();AttachSettingsChild(window);window.Initialize(SetupStore,NamedModelSetup.From("Current defaults",_defaultProfiles,_defaults),null,"",OpenCapacityLab,_lifetime.Token);GameUi.Popup(window,new(850,760));
    }
    private void ShowWorldSetups()
    {
        if(MenuOperationBusy||_entry==null)return;
        var window=new NamedSetupWindow();AttachSettingsChild(window);window.Initialize(SetupStore,NamedModelSetup.From("Current world",_profiles,_settings),s=>ApplyProfilesFromMenuAsync(s.Profiles,s),"Copy into this world",null,_lifetime.Token);GameUi.Popup(window,new(850,760));
    }
    private void ShowCapacityLab()=>OpenCapacityLab(NamedModelSetup.From("Current defaults",_defaultProfiles,_defaults));
    private async void OpenCapacityLab(NamedModelSetup setup)
    {
        try
        {
            if(MenuOperationBusy||_entry!=null)return;await CheckHubBackendAsync();if(_closing||_entry!=null||IsInstanceValid(_labWindow))return;
            var window=new CapacityLabWindow();_labWindow=window;AddChild(window);window.Closed=()=>{if(ReferenceEquals(_labWindow,window))_labWindow=null;};
            string directory=_p6FixtureRoot!=null?BenchmarkDirectory:ProjectSettings.GlobalizePath(OS.GetCmdlineUserArgs().Contains("--p4-hub-smoke")?"res://work/p4-native-lab-"+Guid.NewGuid().ToString("N"):"user://benchmarks");
            GD.Print("FRONGLET_P4_LAB_DIRECTORY "+directory);
            window.Initialize(SetupStore,setup,directory,_lifetime.Token,NewSelectedToolBackend().Capacity());GameUi.Popup(window,new(950,780));
        }
        catch(Exception e){if(IsInstanceValid(_labWindow)){_labWindow!.QueueFree();_labWindow=null;}_hub.SetMessage(e.Message);}
    }
    private async Task RunP4HubSmokeAsync()
    {
        if(_entry!=null||_world!=null||_modelReady||_worldBackendLock!=null)throw new InvalidOperationException("P4 hub was not lazy.");
        if(OS.GetCmdlineUserArgs().Contains("--capture-p4-review"))await RunP4UiReviewAsync();
        string? export=OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--p4-active-exit="))?[17..];
        if(export==null)ShowCapacityLab();else OpenCapacityLab(NamedSetupStore.ReadExport(export));
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);if(!IsInstanceValid(_labWindow))throw new InvalidOperationException("P4 Benchmark did not open.");
        if(OS.GetCmdlineUserArgs().Contains("--capture-p4-review")){await InteractionWait(.2);await CaptureVisualAsync("capacity-lab");ReportP4ButtonBounds(_labWindow!);await CheckP4NativeDefaultsAsync(_labWindow!);}
        if(export!=null)await BeginP4ActiveExitReviewAsync();
        RequestExit();
    }
    private async Task ExitHubAsync()
    {
        try
        {
            try{await DrainBackendToolsAsync();}
            catch when(_cleanupExitAcknowledged&&IsInstanceValid(_labWindow)&&_labWindow!.CanExitWithPreservedLedger){GD.PushWarning("Leaving unresolved model ledger after explicit second exit; no active scheduler remains.");}
            string? cleanup=await ReleaseWorldModelsAsync();
            if(cleanup!=null&&!_cleanupExitAcknowledged){_cleanupExitAcknowledged=true;_hub.SetMessage(cleanup+". Exit again to retain the unresolved ledger.");_closing=false;return;}
            if(OS.GetCmdlineUserArgs().Contains("--p4-hub-smoke")){if(_entry!=null||_world!=null||IsInstanceValid(_labWindow)||_worldBackendLock!=null)throw new InvalidOperationException("P4 hub close did not drain its tool.");GD.Print("FRONGLET_P4_HUB_EXIT_OK lazy=True no_world_checkpoint=True");}
            if(_p6FixtureRoot!=null){if(_entry!=null||_world!=null||IsInstanceValid(_labWindow)||_worldBackendLock!=null)throw new InvalidOperationException("P6 hub exit was not lazy/drained.");GD.Print("FRONGLET_P6_HUB_EXIT_OK no_world_checkpoint=True");}
            GetTree().Quit(_p4ReviewFailures==0?0:1);
        }
        catch(Exception e){_cleanupExitAcknowledged=IsInstanceValid(_labWindow)&&_labWindow!.CanExitWithPreservedLedger;_hub.SetMessage("Exit incomplete: "+e.Message+(_cleanupExitAcknowledged?". Exit again to retain the unresolved ledger.":""));_closing=false;if(IsInstanceValid(_labWindow))_labWindow!.ShowExitBlock(e.Message,_cleanupExitAcknowledged);if(OS.GetCmdlineUserArgs().Contains("--p4-hub-smoke")||_p6FixtureRoot!=null)GetTree().Quit(1);}
    }
}
