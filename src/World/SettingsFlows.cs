using Godot;
using System.Text.Json;
using Fronglet.UI;
using Fronglet.Simulation;
using Fronglet.Inference;
using Fronglet.Inference.Backends;
namespace Fronglet.World;
public partial class FrongletApp
{
    private WorldSettings _defaults=null!;
    private ModelProfile[] _defaultProfiles=[];
    private static SettingsDraft PreferencesFor(WorldSettings s)=>new(s.SimulationSpeed,s.DayLengthSeconds,s.PopulationCap,s.AutosaveEnabled,s.AutosaveIntervalSeconds,s.ZoomSensitivity,s.ObservationSensitivity,s.Translation,s.VoiceLimit,s.VoiceVolume,s.ReducedMotion,s.DevMode,s.PersonalityDefaults,s.StartingHunger,s.StartingEnergy,s.StartingHealth,s.CreatureDefaultsByType,s.VoiceSoundVersion,s.ShowGraphicsMemory);
    private SettingsWindow? _settingsWindow;
    private bool HasPauseChild=>_entry!=null&&GetChildren().OfType<Window>().Any(w=>w.Visible&&!w.IsQueuedForDeletion());
    private void AttachSettingsChild(Window window)
    {
        if(IsInstanceValid(_settingsWindow)&&!_settingsWindow!.IsQueuedForDeletion())_settingsWindow.AddChild(window);else AddChild(window);
    }
    private void ShowSettings()
    {
        if(MenuOperationBusy||IsInstanceValid(_settingsWindow))return;
        if(_entry!=null)PauseForInterface();
        var window=new SettingsWindow();_settingsWindow=window;AddChild(window);
        bool active=_entry!=null;
        window.Initialize(PreferencesFor(active?_settings:_defaults),ApplyPreferencesAsync,active?ShowModels:ShowDefaultModels,active?_profiles:_defaultProfiles,active,_lifetime.Token,
            active?ShowAudioSettings:null,active?ShowMindLimits:null,active?ShowWorldSetups:null,active?ShowBenchmark:null,active?ShowPlayCalibration:null);
        window.ConnectionGuidance=()=>SelectedBackendRoute() switch
        {
            V004BackendRoute.Bionic=>null,
            V004BackendRoute.DirectSetupRequired=>"Direct llama.cpp is the default. Open Direct backend setup to select and inspect local files; no legacy endpoint was contacted.",
            _=>_directLlamaFleet!=null?"Direct llama.cpp: "+_directLlamaFleet.Receipts.Count+" verified binding(s) in this world. This is not a new inference check.":"Direct llama.cpp is selected. Use the reviewed setup or enter a world to verify readiness; no legacy endpoint was contacted."
        };
        GameUi.Popup(window,new(1100,750));
    }
    private Task ApplyProfilesFromMenuAsync(ModelProfile[] profiles)=>ApplyProfilesFromMenuAsync(profiles,null);
    private async Task ApplyProfilesFromMenuAsync(ModelProfile[] profiles,NamedModelSetup? setup)
    {
        var parent=_settingsWindow;
        if(IsInstanceValid(parent))parent!.Hide();
        try{await ApplyProfilesAsync(profiles,setup);}
        finally{if(IsInstanceValid(parent)){parent!.UpdateModelProfiles(_profiles);parent.Show();}}
    }
    private async Task ApplyPreferencesAsync(SettingsDraft draft)
    {
        if(MenuOperationBusy)throw new InvalidOperationException("Finish the current operation first.");_interfaceBusy=true;try{
        draft.Validate();var previous=_entry==null?_defaults:_settings;
        var next=previous with{SimulationSpeed=draft.Speed,DayLengthSeconds=draft.DayLengthSeconds,PopulationCap=draft.PopulationCap,InitialPopulation=Math.Min(draft.PopulationCap,previous.InitialPopulation),AutosaveEnabled=draft.AutosaveEnabled,AutosaveIntervalSeconds=draft.AutosaveIntervalSeconds,ZoomSensitivity=draft.ZoomSensitivity,ObservationSensitivity=draft.ObservationSensitivity,Translation=draft.Translation,VoiceLimit=draft.VoiceLimit,VoiceVolume=draft.VoiceVolume,ReducedMotion=draft.ReducedMotion,DevMode=draft.DevMode,PersonalityDefaults=draft.PersonalityDefaults??previous.PersonalityDefaults,StartingHunger=draft.StartingHunger,StartingEnergy=draft.StartingEnergy,StartingHealth=draft.StartingHealth,CreatureDefaultsByType=draft.CreatureDefaultsByType,VoiceSoundVersion=draft.VoiceSoundVersion,ShowGraphicsMemory=draft.ShowGraphicsMemory};next.Validate();
        if(_entry!=null){_world.UpdatePreferences(next);_settings=next;ApplyPresentationPreferences();if(!await SaveCurrentAsync()){_world.UpdatePreferences(previous);_settings=previous;ApplyPresentationPreferences();throw new IOException("Could not save world preferences; previous values restored.");}}
        else
        {
            string path=_p6FixtureRoot!=null?Path.Combine(_p6FixtureRoot,"new-world-preferences.json"):ProjectSettings.GlobalizePath("user://new-world-preferences.json");Directory.CreateDirectory(Path.GetDirectoryName(path)!);string temp=path+".tmp";await File.WriteAllTextAsync(temp,JsonSerializer.Serialize(next));File.Move(temp,path,true);_defaults=next;_hub.UpdateDefaults(next,_defaultProfiles);
        }
        }finally{_interfaceBusy=false;}
    }
    private void ApplyPresentationPreferences()
    {_graphicsMemory.Enabled=_settings.ShowGraphicsMemory;_speed=_settings.SimulationSpeed;_translation=_settings.Translation;_voices.Volume=_smoke?0:_settings.VoiceVolume;_voices.MaxVoices=_settings.VoiceLimit;_voices.SoundVersion=_settings.VoiceSoundVersion;if(_view!=null){_view.TranslationEnabled=_translation;_view.ReducedMotion=_settings.ReducedMotion;}}
    private void ShowDefaultModels()
    {
        if(MenuOperationBusy)return;var editor=new ModelSettingsWindow();AttachSettingsChild(editor);editor.Initialize(_defaultProfiles,profiles=>{var validated=ModelConfigurationStore.NormalizeAndValidate(profiles);ModelConfigurationStore.Save(EditableDefaultsDirectory,validated);_defaultProfiles=validated;if(IsInstanceValid(_settingsWindow))_settingsWindow!.UpdateModelProfiles(validated);_hub.UpdateDefaults(_defaults,_defaultProfiles);return Task.CompletedTask;},_lifetime.Token,validateOnSave:false);GameUi.Popup(editor,new(900,690));
    }
}
