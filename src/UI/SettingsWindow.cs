using System.Diagnostics;
using HttpClient=System.Net.Http.HttpClient;
using System.Text.Json;
using Fronglet.Inference;
using Godot;
using Fronglet.Simulation;
namespace Fronglet.UI;

public sealed record SettingsDraft(float Speed=1,float DayLengthSeconds=360,int PopulationCap=40,bool AutosaveEnabled=true,float AutosaveIntervalSeconds=60,float ZoomSensitivity=1,float ObservationSensitivity=1,bool Translation=false,int VoiceLimit=4,float VoiceVolume=.65f,bool ReducedMotion=false,bool DevMode=false,PersonalityDefaults? PersonalityDefaults=null,float StartingHunger=30,float StartingEnergy=80,float StartingHealth=100,IReadOnlyDictionary<string,CreatureTypeDefaults>? CreatureDefaultsByType=null,string VoiceSoundVersion="1.0",bool ShowGraphicsMemory=false)
{
    public void Validate()
    {
        if(VoiceSoundVersion is not("1.0" or "2.0"))throw new InvalidDataException("Invalid sound version.");
        PersonalityDefaults?.Validate();CreatureTypeDefaults.ValidateAll(CreatureDefaultsByType);if(!float.IsFinite(StartingHunger)||StartingHunger is <0 or >100||!float.IsFinite(StartingEnergy)||StartingEnergy is <0 or >100||!float.IsFinite(StartingHealth)||StartingHealth is <1 or >100)throw new InvalidDataException("Invalid starting needs.");
        if(!float.IsFinite(Speed)||Speed is <.25f or >4||!float.IsFinite(DayLengthSeconds)||DayLengthSeconds is <60 or >3600||PopulationCap is <1 or >1000||!float.IsFinite(AutosaveIntervalSeconds)||AutosaveIntervalSeconds is <15 or >1800||!float.IsFinite(ZoomSensitivity)||ZoomSensitivity is <.25f or >3||!float.IsFinite(ObservationSensitivity)||ObservationSensitivity is <0 or >3||VoiceLimit is <1 or >8||!float.IsFinite(VoiceVolume)||VoiceVolume is <0 or >1)throw new InvalidDataException("Settings values are outside the supported limits.");
    }
}

/// <summary>Real settings only. Models are tested on demand; no status is invented from configuration.</summary>
public partial class SettingsWindow : Window
{
    private static readonly HttpClient Http=new(){Timeout=Timeout.InfiniteTimeSpan};
    private HSlider _speed=null!,_zoom=null!,_observation=null!,_volume=null!;
    private SpinBox _population=null!,_voiceLimit=null!;
    private OptionButton _day=null!,_autosaveInterval=null!,_soundVersion=null!;
    private CheckBox _autosave=null!,_translation=null!,_reducedMotion=null!,_devMode=null!,_graphicsMemory=null!;
    private CreatureDefaultsDraft _creatureDefaults=null!;private IReadOnlyDictionary<string,CreatureTypeDefaults>? _typeDefaults;
    private Button _applyButton=null!,_cancel=null!,_test=null!;
    private Label _message=null!,_connection=null!;
    private Label _cameraSummary=null!,_voiceSummary=null!,_languageSummary=null!,_modelSummary=null!;
    private readonly List<Label> _profileLabels=[];
    private readonly Dictionary<HSlider,(double Shown,double Original)> _sliderOriginals=[];
    private TabContainer _pages=null!;
    private GridContainer? _modelActions;
    private ModelProfile[] _profiles=[];
    private Func<SettingsDraft,Task> _apply=null!;
    private CancellationTokenSource _life=null!;
    private bool _busy,_testing,_initialized;
    private readonly List<float> _dayValues=[],_autosaveValues=[];
    public void Initialize(SettingsDraft initial,Func<SettingsDraft,Task> apply,Action openModels,ModelProfile[] profiles,bool worldActive,CancellationToken token=default,Action<string>? previewVoice=null,Action? mindLimits=null,Action? namedSetups=null,Action? historicalBenchmark=null,Action? historicalCalibration=null)
    {
        initial.Validate();_typeDefaults=initial.CreatureDefaultsByType;_creatureDefaults=new(initial.PersonalityDefaults??Fronglet.Simulation.PersonalityDefaults.Standard,initial.StartingHunger,initial.StartingEnergy,initial.StartingHealth);_apply=apply;_profiles=profiles;_life=CancellationTokenSource.CreateLinkedTokenSource(token);_initialized=true;Title="Fronglet · Settings";Theme=GameUi.CreateTheme();Size=new(1080,760);MinSize=new(760,580);Transient=true;Exclusive=true;CloseRequested+=Close;
        var backdrop=new ColorRect{Color=new(SkyPalette.Sky),MouseFilter=Control.MouseFilterEnum.Ignore};AddChild(backdrop);backdrop.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var frame=GameUi.Panel(Vector2.Zero,Vector2.Zero,SkyPalette.Sky);AddChild(frame);frame.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var layout=new VBoxContainer();layout.AddThemeConstantOverride("separation",12);frame.AddChild(layout);
        var heading=new HBoxContainer();heading.AddThemeConstantOverride("separation",10);layout.AddChild(heading);heading.AddChild(new FieldMark());
        var title=new VBoxContainer{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};title.AddThemeConstantOverride("separation",0);
        title.AddChild(GameUi.Eyebrow(worldActive?"Current world":"New-world defaults"));title.AddChild(GameUi.Label("Settings",30));heading.AddChild(title);
        var close=GameUi.Button("×",Close);close.TooltipText="Close without applying changes";close.AccessibilityName="Close settings";close.CustomMinimumSize=new(38,36);heading.AddChild(close);
        _pages=new TabContainer{SizeFlagsVertical=Control.SizeFlags.ExpandFill};_pages.AddThemeFontSizeOverride("font_size",16);layout.AddChild(_pages);
        var gameplay=Page("Gameplay");var graphics=Page("Graphics & interface");var audio=Page("Audio");var models=Page("Models & performance");var accessibility=graphics;var developer=Page("Developer");
        foreach(var pair in new[]{(0,"world"),(1,"graphics"),(2,"audio"),(3,"cube"),(4,"accessibility")}){_pages.SetTabIcon(pair.Item1,GameIcons.Ui(pair.Item2));_pages.SetTabIconMaxWidth(pair.Item1,16);}
        var overview=new GridContainer{Columns=1,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};overview.AddThemeConstantOverride("h_separation",15);gameplay.AddChild(overview);
        var left=new VBoxContainer{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill,CustomMinimumSize=new(360,0)};left.AddThemeConstantOverride("separation",15);var right=new VBoxContainer{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill,CustomMinimumSize=new(360,0)};right.AddThemeConstantOverride("separation",15);overview.AddChild(left);overview.AddChild(right);void FitOverview(){bool wide=frame.Size.X>=980;overview.Columns=wide?2:1;right.Visible=wide;}
        frame.Resized+=FitOverview;FitOverview();
        var simulation=Section(left,"Simulation");_speed=Slider(simulation,"Simulation speed",.25,4,.25,initial.Speed,v=>$"{v:0.00}×");
        _day=Choices(simulation,"Day length",_dayValues,[60,180,360,600,1200,1800,3600],initial.DayLengthSeconds,seconds=>seconds%60==0?$"{seconds/60:0} "+(seconds==60?"minute":"minutes"):$"{seconds:0} seconds");
        _population=Number(simulation,"Population cap",1,1000,initial.PopulationCap);var save=Section(left,"Keeping your world");_autosave=new CheckBox{Text="Enable autosave",ButtonPressed=initial.AutosaveEnabled};save.AddChild(_autosave);
        _autosaveInterval=Choices(save,"Save interval",_autosaveValues,[15,30,60,180,300,600,1800],initial.AutosaveIntervalSeconds,seconds=>seconds<60?$"Every {seconds:0} seconds":$"Every {seconds/60:0.#} "+(seconds==60?"minute":"minutes"));_autosaveInterval.Disabled=!initial.AutosaveEnabled;_autosave.Toggled+=enabled=>_autosaveInterval.Disabled=!enabled;
        Note(save,worldActive?"These changes are saved with this world. Its previous saves retain their own settings.":"These are defaults for new worlds. Existing saved worlds keep their own settings.");
        var creatures=Section(left,"New creatures");creatures.AddChild(GameUi.Button("Personality",()=>{var editor=new PopulationDefaultsWindow();AddChild(editor);editor.Initialize(_creatureDefaults,draft=>_creatureDefaults=draft,_typeDefaults,all=>_typeDefaults=all);GameUi.Popup(editor,new(760,760));}));_devMode=new CheckBox{Text="Developer mode · individual editing",ButtonPressed=initial.DevMode};creatures.AddChild(_devMode);_pages.SetTabHidden(4,!initial.DevMode);_devMode.Toggled+=enabled=>_pages.SetTabHidden(4,!enabled);Note(developer,"Developer controls are enabled for this draft. Apply settings to show individual editing in the world.");
        var camera=Section(graphics,"Camera & movement");_zoom=Slider(camera,"Camera zoom sensitivity",.25,3,.05,initial.ZoomSensitivity,v=>$"{v:0.00}×");_reducedMotion=new CheckBox{Text="Reduce ambient motion",ButtonPressed=initial.ReducedMotion};camera.AddChild(_reducedMotion);Note(camera,"Reduces decorative movement and particles. Creature walking, facing and physical drops still work normally.");
        var presentation=Section(graphics,"World view");
        Note(presentation,"Original is the normal view. The HD2D launcher previews sprites; the optional mesh preview adds 3D Frongs and rooms. Both require Forward+. F8 returns to the original view in a preview session.");
        var previewInfo=GameUi.Label("Mesh lighting: Simple leaves out local effects. Balanced adds contact and window light. Enhanced allows more patches and shafts.",14);previewInfo.AutowrapMode=TextServer.AutowrapMode.WordSmart;presentation.AddChild(previewInfo);
        Note(presentation,"View and lighting are launch options, not changes to this save.");
        var graphicsMemory=Section(graphics,"Graphics memory");
        _graphicsMemory=new CheckBox{Name="ShowGraphicsMemory",Text="Show graphics memory in the world",ButtonPressed=initial.ShowGraphicsMemory};graphicsMemory.AddChild(_graphicsMemory);
        Note(graphicsMemory,"Shows current and peak Godot-tracked graphics allocations, with textures and buffers, once per second. Peak starts when enabled or a world opens. This is an engine estimate, excludes the external LLM server and can omit driver allocations; it is not free VRAM or a model capacity recommendation.");
        var voice=Section(audio,"Frong voices");_volume=Slider(voice,"Creature voice volume",0,1,.05,initial.VoiceVolume,v=>$"{v*100:0.##}%");_voiceLimit=Number(voice,"Concurrent voices",1,8,initial.VoiceLimit);Note(voice,"Nearby conversations share this positional voice limit. This changes the sound mix, not the number of model requests.");
        _soundVersion=new OptionButton{Name="SpeechSystem",AccessibilityName="Speech system"};_soundVersion.AddItem("Sound 1.0 · simple");_soundVersion.AddItem("Sound 2.0 · expressive");_soundVersion.Select(initial.VoiceSoundVersion=="2.0"?1:0);Row(voice,"Speech system").AddChild(_soundVersion);
        if(previewVoice!=null){var cue=GameUi.Button("Voice preview",()=>previewVoice(_soundVersion.Selected==1?"2.0":"1.0"));cue.SizeFlagsHorizontal=Control.SizeFlags.ShrinkBegin;voice.AddChild(cue);}
        var language=Section(accessibility,"Language & conversation");_translation=new CheckBox{Text="Show semantic translations",ButtonPressed=initial.Translation};language.AddChild(_translation);Note(language,"Read the sentences behind the meows in conversation bubbles and memories.");
        var attention=Section(accessibility,"Player observation");_observation=Slider(attention,"Observation sensitivity",0,3,.05,initial.ObservationSensitivity,v=>$"{v:0.00}×");Note(attention,"Controls how strongly sustained player observation affects a Frong's discomfort. Zero disables this modifier.");

        var minds=Section(models,"Model assignments");
        var cards=new GridContainer{Columns=2,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};cards.AddThemeConstantOverride("h_separation",12);cards.AddThemeConstantOverride("v_separation",12);minds.AddChild(cards);
        foreach(var profile in profiles)
        {
            var card=GameUi.Panel(Vector2.Zero,Vector2.Zero,SkyPalette.Paper);card.SizeFlagsHorizontal=Control.SizeFlags.ExpandFill;cards.AddChild(card);
            var label=GameUi.Label((profile.RegistryId=="ground-default"?"Ground Frongs":"Sun Frongs")+"\n"+profile.ApiModelId+"\n"+profile.Endpoint,14);label.AutowrapMode=TextServer.AutowrapMode.WordSmart;label.CustomMinimumSize=new(0,0);card.AddChild(label);_profileLabels.Add(label);
        }
        var actions=new GridContainer{Columns=2,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};actions.AddThemeConstantOverride("h_separation",10);actions.AddThemeConstantOverride("v_separation",10);minds.AddChild(actions);
        Button ModelAction(string text,string icon,Action action){var button=GameUi.Button(text,action);button.Icon=GameIcons.Ui(icon);button.IconAlignment=HorizontalAlignment.Left;button.ExpandIcon=true;button.AddThemeConstantOverride("icon_max_width",16);button.SizeFlagsHorizontal=Control.SizeFlags.ExpandFill;actions.AddChild(button);return button;}
        _modelActions=actions;ModelAction("Edit models and prompts","models",openModels);
        if(namedSetups!=null)ModelAction("Named model setups","load",namedSetups);
        if(mindLimits!=null)ModelAction("Inference permits and reflection","mind",mindLimits);
        frame.Resized+=()=>{cards.Columns=frame.Size.X<860?1:2;actions.Columns=frame.Size.X<700?1:2;};
        var connection=Section(models,"Connection check");_test=GameUi.Button("Test API connection",TestConnection);_test.Icon=GameIcons.Ui("focus");_test.ExpandIcon=false;_test.AddThemeConstantOverride("icon_max_width",16);_test.SizeFlagsHorizontal=Control.SizeFlags.ShrinkBegin;connection.AddChild(_test);
        _connection=GameUi.Label("Not tested in this settings session.",13,GameUi.Muted);_connection.AutowrapMode=TextServer.AutowrapMode.WordSmart;connection.AddChild(_connection);Note(connection,"Checks that the exact models are advertised. This does not measure loaded prediction capacity.");
        Note(minds,"Use Benchmark from the main menu for current capacity recommendations. Historical probes are diagnostics, not sustained capacity evidence.");
        if(historicalBenchmark!=null||historicalCalibration!=null){var diagnostics=Section(developer,"Historical diagnostic probes");if(historicalBenchmark!=null)diagnostics.AddChild(GameUi.Button("Communication probe",historicalBenchmark));if(historicalCalibration!=null)diagnostics.AddChild(GameUi.Button("Legacy paired calibration",historicalCalibration));}
        _cameraSummary=Summary(right,"Camera & observation","",1,"Camera settings");_voiceSummary=Summary(right,"Audio","",2,"Voices and volume");_languageSummary=Summary(right,"Language & conversation","",1,"Language and attention");_modelSummary=Summary(right,"Models",string.Join("\n",profiles.Select(p=>(p.RegistryId=="ground-default"?"Ground · ":"Sun · ")+p.ApiModelId)),3,"Models and connection");
        _pages.TabChanged+=_=>RefreshSummary();RefreshSummary();
        _message=GameUi.Label("",13,GameUi.Teal);_message.AutowrapMode=TextServer.AutowrapMode.WordSmart;_message.CustomMinimumSize=new(0,0);layout.AddChild(_message);
        var footer=new HBoxContainer();footer.AddThemeConstantOverride("separation",10);layout.AddChild(footer);footer.AddChild(new Control{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill});_cancel=GameUi.Button("Cancel",Close);footer.AddChild(_cancel);_applyButton=GameUi.Button(worldActive?"Apply & save world":"Save new-world defaults",Apply,true);_applyButton.Name="ApplySettings";footer.AddChild(_applyButton);
    }
    private VBoxContainer Page(string name)
    {
        var scroll=new ScrollContainer{Name=name,FollowFocus=true,HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled};_pages.AddChild(scroll);var box=new VBoxContainer{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};box.AddThemeConstantOverride("separation",15);scroll.AddChild(box);return box;
    }
    private VBoxContainer Section(VBoxContainer page,string heading)
    {
        var box=new VBoxContainer();box.AddThemeConstantOverride("separation",8);page.AddChild(box);
        var title=new HBoxContainer();title.AddThemeConstantOverride("separation",10);box.AddChild(title);title.AddChild(GameUi.Eyebrow(heading));
        var rule=new HSeparator{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill,SizeFlagsVertical=Control.SizeFlags.ShrinkCenter};title.AddChild(rule);return box;
    }
    private Label Summary(VBoxContainer parent,string heading,string value,int page,string buttonText)
    {var box=Section(parent,heading);var text=GameUi.Label(value,15,GameUi.Muted);text.AutowrapMode=TextServer.AutowrapMode.WordSmart;box.AddChild(text);return text;}
    private void RefreshSummary(){_cameraSummary.Text=$"Zoom {SliderValue(_zoom):0.00}× · Observation {SliderValue(_observation):0.00}×";_voiceSummary.Text=$"{_voiceLimit.Value:0} voices · volume {SliderValue(_volume)*100:0}%";_languageSummary.Text=_translation.ButtonPressed?"Semantic translations are enabled.":"Semantic translations are hidden.";}
    private void Note(VBoxContainer box,string text){var note=GameUi.Label(text,15,GameUi.Muted);note.AutowrapMode=TextServer.AutowrapMode.WordSmart;note.CustomMinimumSize=new(0,0);box.AddChild(note);}
    private HBoxContainer Row(VBoxContainer box,string text)
    {var row=new HBoxContainer();row.AddThemeConstantOverride("separation",10);var label=GameUi.Label(text,16);label.CustomMinimumSize=new(180,32);label.VerticalAlignment=VerticalAlignment.Center;row.AddChild(label);box.AddChild(row);return row;}
    private HSlider Slider(VBoxContainer box,string text,double min,double max,double step,double value,Func<double,string> display)
    {
        var row=Row(box,text);var slider=new HSlider{AccessibilityName=text,MinValue=min,MaxValue=max,Step=.01,Value=value,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill,CustomMinimumSize=new(130,30)};row.AddChild(slider);_sliderOriginals[slider]=(slider.Value,value);var number=GameUi.Label(display(value),15,GameUi.Teal);number.CustomMinimumSize=new(60,30);number.HorizontalAlignment=HorizontalAlignment.Right;row.AddChild(number);slider.ValueChanged+=v=>number.Text=display(v);return slider;
    }
    private SpinBox Number(VBoxContainer box,string text,int min,int max,int value){var row=Row(box,text);var field=new SpinBox{AccessibilityName=text,MinValue=min,MaxValue=max,Step=1,Value=value,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};field.GetLineEdit().AccessibilityName=text;row.AddChild(field);return field;}
    private OptionButton Choices(VBoxContainer box,string text,List<float> values,float[] choices,float value,Func<float,string> label)
    {
        values.AddRange(choices);if(!values.Contains(value))values.Add(value);values.Sort();var field=new OptionButton{AccessibilityName=text,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};foreach(float item in values)field.AddItem(label(item));field.Select(values.IndexOf(value));Row(box,text).AddChild(field);return field;
    }
    private float SliderValue(HSlider slider)=> (float)(slider.Value==_sliderOriginals[slider].Shown?_sliderOriginals[slider].Original:slider.Value);
    private SettingsDraft Read()=>new(SliderValue(_speed),_dayValues[_day.Selected],(int)_population.Value,_autosave.ButtonPressed,_autosaveValues[_autosaveInterval.Selected],SliderValue(_zoom),SliderValue(_observation),_translation.ButtonPressed,(int)_voiceLimit.Value,SliderValue(_volume),_reducedMotion.ButtonPressed,_devMode.ButtonPressed,_creatureDefaults.Personality,_creatureDefaults.Hunger,_creatureDefaults.Energy,_creatureDefaults.Health,_typeDefaults,_soundVersion.Selected==1?"2.0":"1.0",_graphicsMemory.ButtonPressed);
    public void SetDirectBackendSetupAction(Action open)
    {
        if(_modelActions==null||_modelActions.GetNodeOrNull("DirectBackendSetup")!=null)return;
        var button=GameUi.Button("Direct backend setup",open);button.Name="DirectBackendSetup";
        button.TooltipText="Select an installed llama.cpp setup on this machine, or explicitly return to Bionic. World model assignments stay unchanged.";
        button.SizeFlagsHorizontal=Control.SizeFlags.ExpandFill;_modelActions.AddChild(button);
    }
    public void SelectCategory(int category){if(category<0||category>=_pages.GetTabCount())throw new ArgumentOutOfRangeException(nameof(category));_pages.CurrentTab=category;}
    private async void Apply()
    {
        if(_busy)return;_busy=true;_applyButton.Disabled=_cancel.Disabled=true;_message.Text="Saving settings…";
        try{var draft=Read();draft.Validate();await _apply(draft);if(!_life.IsCancellationRequested){_life.Cancel();QueueFree();}}
        catch(Exception error){if(!_life.IsCancellationRequested)_message.Text="Settings were not applied: "+error.Message;}
        finally{_busy=false;if(!_life.IsCancellationRequested)_applyButton.Disabled=_cancel.Disabled=false;}
    }
    public void UpdateModelProfiles(ModelProfile[] profiles)
    {
        _profiles=profiles;
        for(int i=0;i<profiles.Length&&i<_profileLabels.Count;i++){var p=profiles[i];_profileLabels[i].Text=(p.RegistryId=="ground-default"?"Ground Frongs":"Sun Frongs")+"\n"+p.ApiModelId+"\n"+p.Endpoint;}
        _modelSummary.Text=string.Join("\n",profiles.Select(p=>(p.RegistryId=="ground-default"?"Ground · ":"Sun · ")+p.ApiModelId));_connection.Text="Not tested for the current model profiles.";
    }
    // Resolve only in response to the explicit button, and never query stale Bionic endpoints
    // when the selected workload uses the direct binding (or its trust store is unreadable).
    public Func<string?>? ConnectionGuidance {get;set;}
    private async void TestConnection()
    {
        if(_testing||_busy)return;_testing=true;_test.Disabled=true;_connection.Text="Testing configured API addresses…";var timer=Stopwatch.StartNew();var testedProfiles=_profiles;
        try
        {
            if(ConnectionGuidance?.Invoke() is string direct){_connection.Text=direct;return;}
            using var limit=CancellationTokenSource.CreateLinkedTokenSource(_life.Token);limit.CancelAfter(TimeSpan.FromSeconds(8));
            foreach(var group in testedProfiles.GroupBy(p=>p.Endpoint))
            {using var response=await Http.GetAsync(group.Key.TrimEnd('/')+"/models",limit.Token);response.EnsureSuccessStatusCode();using var json=JsonDocument.Parse(await response.Content.ReadAsStringAsync(limit.Token));var ids=json.RootElement.GetProperty("data").EnumerateArray().Select(m=>m.GetProperty("id").GetString()).ToHashSet();foreach(var p in group)if(!ids.Contains(p.ApiModelId))throw new InvalidOperationException("Model is not listed: "+p.ApiModelId);}
            if(!_life.IsCancellationRequested&&ReferenceEquals(testedProfiles,_profiles)){_connection.Text=$"Connected · exact models listed · {timer.Elapsed.TotalMilliseconds:0} ms";_connection.AddThemeColorOverride("font_color",new Color(PixelForms.MossInk));}
        }
        catch(Exception error){if(!_life.IsCancellationRequested&&ReferenceEquals(testedProfiles,_profiles)){_connection.Text="Connection failed: "+error.Message;_connection.AddThemeColorOverride("font_color",new Color(PixelForms.ProblemInk));}}
        finally{_testing=false;if(!_life.IsCancellationRequested)_test.Disabled=false;}
    }
    private void Close(){if(_busy)return;_life.Cancel();QueueFree();}
    public override void _ExitTree(){if(_initialized)_life.Cancel();}
}
