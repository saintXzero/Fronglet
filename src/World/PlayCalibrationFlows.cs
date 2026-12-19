using Fronglet.Inference;
using Fronglet.UI;
using Godot;
namespace Fronglet.World;
public partial class FrongletApp
{
    private void ShowMindLimits()
    {
        if(MenuOperationBusy||!_modelReady||_cognition==null)return;PauseForInterface();var current=_settings.Minds;var window=new Window{Title="Inference permits and reflection",Theme=GameUi.CreateTheme(),Transient=true,Exclusive=true,Size=new(650,540)};AttachSettingsChild(window);bool applying=false;void Close(){if(!applying)window.QueueFree();}window.CloseRequested+=Close;
        var panel=GameUi.Panel(Vector2.Zero,Vector2.Zero,"#18392f");window.AddChild(panel);panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);var box=new VBoxContainer();box.AddThemeConstantOverride("separation",14);panel.AddChild(box);box.AddChild(GameUi.Label("Inference limits",25));
        SpinBox Field(string name,int min,int max,float value){var row=new HBoxContainer();row.AddChild(GameUi.Label(name,14));var spin=new SpinBox{MinValue=min,MaxValue=max,Step=name.StartsWith("Meditation interval") ? .01 : 1,CustomArrowStep=1,Value=value,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};row.AddChild(spin);box.AddChild(row);return spin;}
        var permits=Field("Inference permits",2,12,current.InferencePermits);var talkers=Field("Conversation participants",2,40,current.ActiveTalkers);var interval=Field("Meditation interval · seconds",30,1800,current.MeditationInterval);var memory=Field("Meditation context · characters",700,6000,current.MeditationCharacters);
        double shownInterval=interval.Value;
        var info=GameUi.Label("An ordinary decision uses one permit; meditation reserves two. Existing conversations finish normally when lowering their limit. These are client limits; the selected backend controls its actual prediction slots.",13,GameUi.Muted);info.AutowrapMode=TextServer.AutowrapMode.WordSmart;box.AddChild(info);var status=GameUi.Label("",13);status.AutowrapMode=TextServer.AutowrapMode.WordSmart;box.AddChild(status);
        Button save=null!;save=GameUi.Button("Apply & save",async()=>
        {
            if(MenuOperationBusy)return;_interfaceBusy=true;applying=true;save.Disabled=true;
            try
            {
                var next=current with{Preset="custom",InferencePermits=(int)permits.Value,ActiveTalkers=(int)talkers.Value,MeditationInterval=interval.Value==shownInterval?current.MeditationInterval:(float)interval.Value,MeditationCharacters=(int)memory.Value};next.Validate();
                _modelReady=false;if(_cognition!=null){await _cognition.DisposeAsync();_cognition=null!;}_world.CancelCognition();_world.UpdatePreferences(_settings with{Minds=next});_settings=_world.Settings;
                _cognition=new(_provider,_settings.Mode=="real"?next.InferencePermits:Math.Min(next.InferencePermits,_settings.MockConcurrency),DecisionQueueCapacity,_profiles.Max(p=>p.RequestTimeoutSeconds)*(next.Planning=="off"?4:6)+15);
                _modelReady=true;if(!await SaveCurrentAsync())throw new IOException("The checkpoint could not be saved.");status.Text="Saved for this world.";RebuildInspector();
            }catch(Exception e){status.Text=e.Message;}finally{_interfaceBusy=false;applying=false;if(IsInstanceValid(save))save.Disabled=false;}
        },true);box.AddChild(save);box.AddChild(GameUi.Button("Back",Close));GameUi.Popup(window,new(650,540));
    }
    private bool _calibrationOpen,_applyingCalibration;
    private PlayCalibrationWindow? _calibrationWindow;
    private async void ShowPlayCalibration()
    {
        if(MenuOperationBusy||!_modelReady||_cognition==null)return;_calibrationOpen=true;PauseForInterface();
        try{if(_cognition!=null){await _cognition.DisposeAsync();_cognition=null!;}_world.CancelCognition();}
        catch(Exception e){_calibrationOpen=false;_modelReady=false;_menuMode.Text="Cannot start calibration until cognition drains: "+e.Message;return;}
        if(_closing){_calibrationOpen=false;return;}
        string fingerprint=PlayCalibration.Fingerprint(_profiles),worldId=_entry!.Id;var window=new PlayCalibrationWindow();_calibrationWindow=window;AttachSettingsChild(window);
        window.Initialize(_profiles,Math.Min(200,_settings.PopulationCap),BenchmarkDirectory,async preset=>
        {
            if(_entry?.Id!=worldId||PlayCalibration.Fingerprint(_profiles)!=fingerprint)throw new InvalidOperationException("This world's model settings changed. Run calibration again.");
            _applyingCalibration=true;
            try
            {
                _world.UpdatePreferences(_settings with{Minds=preset.Minds});_settings=_world.Settings;
                await ApplyProfilesFromMenuAsync(preset.Profiles);fingerprint=PlayCalibration.Fingerprint(_profiles);
                if(!_modelReady)throw new InvalidOperationException("The preset was saved, but model startup failed. Check the CRT diagnostics.");
                RebuildInspector();
            }
            finally{_applyingCalibration=false;}
        },_lifetime.Token,_directLlamaFleet,_settings.Mode=="real");
        window.Closed=()=>{_calibrationOpen=false;_calibrationWindow=null;RestartCognitionAfterTool(worldId);};GameUi.Popup(window,new(960,750));
    }
    private void RestartCognitionAfterTool(string worldId)
    {
        if(!_closing&&!_exiting&&!_lifetime.IsCancellationRequested&&_world!=null&&_entry?.Id==worldId&&_modelReady&&_cognition==null)
            _cognition=new(_provider,_settings.Mode=="real"?_settings.Minds.InferencePermits:Math.Min(_settings.Minds.InferencePermits,_settings.MockConcurrency),DecisionQueueCapacity,_profiles.Max(p=>p.RequestTimeoutSeconds)*(_settings.Minds.Planning=="off"?4:6)+15);
    }
    private async Task DrainBackendToolsAsync()
    {
        if(IsInstanceValid(_hub))await _hub.DrainCreationPreviewsAsync();
        if(OS.GetCmdlineUserArgs().Contains("--creation-close-preview-check")){if(_world!=null||LocalModelSetup.OwnedModelIds.Count!=0||LocalModelSetup.HasPendingCleanup)throw new IOException("Preview close failed to drain cleanly.");GD.Print("FRONGLET_MAIN_MENU_CHAT_CLOSE_OK native_close=True no_world=True drained=True");}
        if(IsInstanceValid(_labWindow))await _labWindow!.CloseAndDrainAsync();
        if(_applyingCalibration)throw new InvalidOperationException("A preset is being applied; retry exit after its startup completes.");
        if(IsInstanceValid(_benchmarkWindow))_benchmarkWindow!.Close();
        if(IsInstanceValid(_calibrationWindow))_calibrationWindow!.Close();
        var deadline=System.Diagnostics.Stopwatch.StartNew();
        while(_benchmarkOpen||_calibrationOpen)
        {
            if(deadline.Elapsed.TotalSeconds>=10)throw new TimeoutException("The backend tool has not drained; models were not unloaded.");
            await ToSignal(GetTree().CreateTimer(.03),SceneTreeTimer.SignalName.Timeout);
        }
    }
}
