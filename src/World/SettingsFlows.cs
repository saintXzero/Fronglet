using Godot;
using System.Text.Json;
using Fronglet.UI;
using Fronglet.Simulation;
using Fronglet.Inference;
namespace Fronglet.World;
public partial class FrongletApp
{
    private WorldSettings _defaults=null!;
    private ModelProfile[] _defaultProfiles=[];
    private static SettingsDraft PreferencesFor(WorldSettings s)=>new(s.SimulationSpeed,s.DayLengthSeconds,s.PopulationCap,s.AutosaveEnabled,s.AutosaveIntervalSeconds,s.ZoomSensitivity,s.ObservationSensitivity,s.Translation,s.VoiceLimit,s.VoiceVolume,s.ReducedMotion,s.DevMode,s.PersonalityDefaults,s.StartingHunger,s.StartingEnergy,s.StartingHealth);
    private void ShowSettings()
    {
        var window=new SettingsWindow();AddChild(window);window.Initialize(PreferencesFor(_entry==null?_defaults:_settings),ApplyPreferencesAsync,_entry==null?ShowDefaultModels:ShowModels,_entry==null?_defaultProfiles:_profiles,_entry!=null,_lifetime.Token);GameUi.Popup(window,new(1100,750));
    }
    private async Task ApplyPreferencesAsync(SettingsDraft draft)
    {
        draft.Validate();var previous=_entry==null?_defaults:_settings;
        var next=previous with{SimulationSpeed=draft.Speed,DayLengthSeconds=draft.DayLengthSeconds,PopulationCap=draft.PopulationCap,InitialPopulation=Math.Min(draft.PopulationCap,previous.InitialPopulation),AutosaveEnabled=draft.AutosaveEnabled,AutosaveIntervalSeconds=draft.AutosaveIntervalSeconds,ZoomSensitivity=draft.ZoomSensitivity,ObservationSensitivity=draft.ObservationSensitivity,Translation=draft.Translation,VoiceLimit=draft.VoiceLimit,VoiceVolume=draft.VoiceVolume,ReducedMotion=draft.ReducedMotion,DevMode=draft.DevMode,PersonalityDefaults=draft.PersonalityDefaults??previous.PersonalityDefaults,StartingHunger=draft.StartingHunger,StartingEnergy=draft.StartingEnergy,StartingHealth=draft.StartingHealth};next.Validate();
        if(_entry!=null){_world.UpdatePreferences(next);_settings=next;ApplyPresentationPreferences();if(!await SaveCurrentAsync())throw new IOException("Could not save world preferences.");}
        else
        {
            string path=ProjectSettings.GlobalizePath("user://new-world-preferences.json");Directory.CreateDirectory(Path.GetDirectoryName(path)!);string temp=path+".tmp";await File.WriteAllTextAsync(temp,JsonSerializer.Serialize(next));File.Move(temp,path,true);_defaults=next;_hub.UpdateDefaults(next,_defaultProfiles);
        }
    }
    private void ApplyPresentationPreferences()
    {_speed=_settings.SimulationSpeed;_translation=_settings.Translation;_voices.Volume=_smoke?0:_settings.VoiceVolume;_voices.MaxVoices=_settings.VoiceLimit;if(_view!=null){_view.TranslationEnabled=_translation;_view.ReducedMotion=_settings.ReducedMotion;}}
    private void ShowDefaultModels()
    {
        var editor=new ModelSettingsWindow();AddChild(editor);editor.Initialize(_defaultProfiles,profiles=>{_defaultProfiles=ModelConfigurationStore.NormalizeAndValidate(profiles);ModelConfigurationStore.Save(ProjectSettings.GlobalizePath("res://config"),_defaultProfiles);_hub.UpdateDefaults(_defaults,_defaultProfiles);return Task.CompletedTask;},_lifetime.Token);GameUi.Popup(editor,new(900,690));
    }
}
