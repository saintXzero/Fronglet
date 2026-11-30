using Fronglet.Inference;
using Fronglet.UI;
using Godot;

namespace Fronglet.World;

public partial class FrongletApp
{
    private FileStream? _worldBackendLock;
    private CapacityLabWindow? _labWindow;
    private NamedSetupStore? _setupStore;
    private NamedSetupStore SetupStore=>_setupStore??=new(ProjectSettings.GlobalizePath("user://model-setups"));
    private async Task CheckHubBackendAsync()
    {
        if(_closing||IsInstanceValid(_labWindow)||_benchmarkOpen||_calibrationOpen)throw new InvalidOperationException("Close and drain the backend tool first.");
        if(_entry==null&&_worldBackendLock!=null){string? cleanup=await ReleaseWorldModelsAsync();if(cleanup!=null)throw new InvalidOperationException(cleanup);}
    }
    private void ShowNamedSetups()
    {
        if(_closing||_entry!=null||IsInstanceValid(_labWindow))return;
        var window=new NamedSetupWindow();AddChild(window);window.Initialize(SetupStore,NamedModelSetup.From("Current defaults",_defaultProfiles,_defaults),null,"",OpenCapacityLab,_lifetime.Token);GameUi.Popup(window,new(850,760));
    }
    private void ShowWorldSetups()
    {
        if(_closing||_entry==null||_benchmarkOpen||_calibrationOpen)return;
        var window=new NamedSetupWindow();AddChild(window);window.Initialize(SetupStore,NamedModelSetup.From("Current world",_profiles,_settings),s=>ApplyProfilesAsync(s.Profiles,s),"Copy into this world",null,_lifetime.Token);GameUi.Popup(window,new(850,760));
    }
    private void ShowCapacityLab()=>OpenCapacityLab(NamedModelSetup.From("Current defaults",_defaultProfiles,_defaults));
    private async void OpenCapacityLab(NamedModelSetup setup)
    {
        try
        {
            if(_entry!=null)return;await CheckHubBackendAsync();if(_closing||_entry!=null||IsInstanceValid(_labWindow))return;
            var window=new CapacityLabWindow();_labWindow=window;AddChild(window);window.Closed=()=>{if(ReferenceEquals(_labWindow,window))_labWindow=null;};
            window.Initialize(SetupStore,setup,ProjectSettings.GlobalizePath("user://benchmarks"),_lifetime.Token);GameUi.Popup(window,new(950,780));
        }
        catch(Exception e){if(IsInstanceValid(_labWindow)){_labWindow!.QueueFree();_labWindow=null;}_hub.SetMessage(e.Message);}
    }
    private async Task RunP4HubSmokeAsync()
    {
        if(_entry!=null||_world!=null||_modelReady||_worldBackendLock!=null)throw new InvalidOperationException("P4 hub was not lazy.");
        ShowCapacityLab();await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);if(!IsInstanceValid(_labWindow))throw new InvalidOperationException("P4 capacity lab did not open.");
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
            GetTree().Quit();
        }
        catch(Exception e){_cleanupExitAcknowledged=IsInstanceValid(_labWindow)&&_labWindow!.CanExitWithPreservedLedger;_hub.SetMessage("Exit incomplete: "+e.Message+(_cleanupExitAcknowledged?". Exit again to retain the unresolved ledger.":""));_closing=false;if(IsInstanceValid(_labWindow))_labWindow!.ShowExitBlock(e.Message,_cleanupExitAcknowledged);if(OS.GetCmdlineUserArgs().Contains("--p4-hub-smoke"))GetTree().Quit(1);}
    }
}
