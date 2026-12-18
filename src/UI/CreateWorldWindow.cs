using Fronglet.Inference;
using Fronglet.Persistence;
using Fronglet.Simulation;
using Godot;
namespace Fronglet.UI;

public partial class CreateWorldWindow : Window
{
    private WorldSettings _defaults=null!;private ModelSettingsWindow _models=null!;private PersonalityTypeEditor _personality=null!;
    private LineEdit _name=null!;private SpinBox _seed=null!,_population=null!,_cap=null!,_columns=null!,_rows=null!;
    private CheckBox _egg=null!,_visitor=null!;private OptionButton _mode=null!,_setups=null!;private Label _error=null!;
    private Button _start=null!,_cancel=null!,_saveSetup=null!,_loadSetup=null!;private bool _creating;
    private ConversationPreviewPanel _preview=null!;private Task? _closeTask;
    private WorldCreationSetupStore? _store;private WorldCreationSetup[] _saved=[];private NamedModelSetup[] _legacy=[];private WorldCreationSetup? _loaded;
    internal TabContainer Tabs {get;private set;}=null!;
    internal ConversationPreviewPanel Preview=>_preview;
    internal ModelSettingsWindow ModelEditor=>_models;
    public void Initialize(WorldSettings defaults,ModelProfile[] profiles,Func<NewWorldDraft,Task> create,CancellationToken stop,NamedSetupStore? setups=null,WorldCreationSetupStore? worldSetups=null)
    {
        _defaults=defaults;_store=worldSetups;Title="New world";Size=new(1000,780);MinSize=new(620,560);Theme=GameUi.CreateTheme();Transient=true;Exclusive=true;CloseRequested+=Close;
        var panel=GameUi.Panel(Vector2.Zero,Vector2.Zero,SkyPalette.Sky);AddChild(panel);panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var shell=new VBoxContainer();shell.AddThemeConstantOverride("separation",8);panel.AddChild(shell);shell.AddChild(PixelForms.Heading("New world","new_world"));
        Tabs=new TabContainer{SizeFlagsVertical=Control.SizeFlags.ExpandFill};shell.AddChild(Tabs);
        var world=Page("World");world.AddChild(PixelForms.Section("World details"));var modelHost=new Control{Name="Models"};Tabs.AddChild(modelHost);var personality=new Control{Name="Personality"};Tabs.AddChild(personality);
        _preview=new ConversationPreviewPanel{Name="Conversation"};Tabs.AddChild(_preview);
        Tabs.TabsVisible=true;Tabs.GetTabBar().FocusMode=Control.FocusModeEnum.All;
        SpinBox Number(string label,int minimum,int maximum,int value){var field=new SpinBox{MinValue=minimum,MaxValue=maximum,Value=value,Step=1,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};Row(world,label,field);return field;}
        _name=new LineEdit{Name="WorldName",Text="New world",MaxLength=64,ClearButtonEnabled=true};Row(world,"World name",_name);
        var presets=new HBoxContainer();presets.AddThemeConstantOverride("separation",8);world.AddChild(presets);_setups=new OptionButton{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill,FitToLongestItem=false,ClipText=true};presets.AddChild(_setups);
        _saveSetup=GameUi.Button("Save setup",SaveSetup);presets.AddChild(_saveSetup);_loadSetup=GameUi.Button("Load setup",LoadSetup);presets.AddChild(_loadSetup);_saveSetup.Disabled=_store==null;
        world.AddChild(PixelForms.Section("Population & terrain"));_seed=Number("Seed",0,int.MaxValue,defaults.Seed);_cap=Number("Population limit",1,1000,defaults.PopulationCap);
        _egg=new CheckBox{Text="Start with one egg",ButtonPressed=true};Row(world,"Opening",_egg);
        _visitor=new CheckBox{Text="Allow one Ground visitor",ButtonPressed=defaults.AllowEggVisitor,
            TooltipText="Optional: once your hatchling grows up, invite one adult from its Life tab. Nothing arrives automatically."};
        Row(world,"After hatching (preview)",_visitor);
        _population=Number("Adults (preview start)",1,1000,defaults.InitialPopulation);_population.Editable=false;
        _egg.Toggled+=enabled=>{_population.Editable=!enabled;_visitor.Disabled=!enabled;};
        _columns=Number("Map width (chunks)",1,8,defaults.InitialChunkColumns);_rows=Number("Map height (chunks)",1,8,defaults.InitialChunkRows);
        _mode=new OptionButton();_mode.AddItem("Local models");_mode.AddItem("Mock development");_mode.Select(defaults.Mode=="mock"?1:0);Row(world,"Cognition",_mode);
        _models=new ModelSettingsWindow{Visible=false};AddChild(_models);_models.Initialize(profiles,_=>Task.CompletedTask,stop,validateOnSave:false,host:modelHost);
        _personality=new PersonalityTypeEditor();personality.AddChild(_personality);_personality.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);_personality.Initialize(new(defaults.PersonalityDefaults,defaults.StartingHunger,defaults.StartingEnergy,defaults.StartingHealth),defaults.CreatureDefaultsByType,profiles.Select(p=>p.RegistryId.Replace("-default","")));
        _error=GameUi.Label("",13,new Color(PixelForms.ProblemInk));_error.AutowrapMode=TextServer.AutowrapMode.WordSmart;shell.AddChild(_error);
        var footer=new HBoxContainer();footer.AddThemeConstantOverride("separation",8);shell.AddChild(footer);footer.AddChild(new Control{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill});_cancel=GameUi.Button("Cancel",Close);footer.AddChild(_cancel);
        _start=GameUi.Button("Create world",async()=>
        {
            if(_creating||_preview.Busy)return;
            try{var draft=ReadDraft();_creating=true;SetPreviewBusy(true);await _preview.StopAndDrainAsync();Hide();await create(draft);QueueFree();}
            catch(Exception error){_error.Text=error.Message;Show();_start.GrabFocus();}
            finally{_creating=false;if(IsInstanceValid(this))SetPreviewBusy(_preview.Busy);}
        },true);footer.AddChild(_start);
        _preview.Initialize(ReadDraft,stop);_preview.SoundVersionChanged=version=>_defaults=_defaults with{VoiceSoundVersion=version};_preview.BusyChanged=SetPreviewBusy;Tabs.TabChanged+=index=>{_error.Text="";if(index==3)_preview.RefreshLimits();};
        void RefreshSetups()
        {
            _saved=_store?.List()??[];_legacy=setups?.List()??[];_setups.Clear();foreach(var s in _saved)_setups.AddItem(s.Name);foreach(var s in _legacy)_setups.AddItem("Models · "+s.Name);
            if(_setups.ItemCount==0){_setups.AddItem("No saved setups");_setups.Disabled=true;_loadSetup.Disabled=true;}else{_setups.Disabled=false;_loadSetup.Disabled=false;_setups.Select(0);}
        }
        _refreshSetups=RefreshSetups;try{RefreshSetups();}catch(Exception error){_error.Text=error.Message;}
    }
    private Action _refreshSetups=null!;
    private VBoxContainer Page(string name)
    {var scroll=new ScrollContainer{Name=name,HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled,FollowFocus=true};Tabs.AddChild(scroll);var box=new VBoxContainer{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};box.AddThemeConstantOverride("separation",8);scroll.AddChild(box);return box;}
    private static void Row(VBoxContainer parent,string caption,Control field)
    {var row=new HBoxContainer();row.AddThemeConstantOverride("separation",8);row.AddChild(PixelForms.FieldLabel(caption,180));PixelForms.Identify(field,caption);field.SizeFlagsHorizontal=Control.SizeFlags.ExpandFill;row.AddChild(field);parent.AddChild(row);}
    internal NewWorldDraft ReadDraft()
    {
        var profiles=_models.ReadDraftProfiles();var types=_personality.ReadDraft();var p=types.GetValueOrDefault("ground")??types.Values.First();string name=_name.Text.Trim();if(name.Length==0)throw new InvalidDataException("Enter a world name.");
        var settings=_defaults with{Seed=(int)_seed.Value,InitialPopulation=_egg.ButtonPressed?1:(int)_population.Value,StartWithEgg=_egg.ButtonPressed,AllowEggVisitor=_egg.ButtonPressed&&_visitor.ButtonPressed,CreatureDefaultsByType=types,PersonalityDefaults=p.Personality,StartingHunger=p.Hunger,StartingEnergy=p.Energy,StartingHealth=p.Health,PopulationCap=(int)_cap.Value,InitialChunkColumns=(int)_columns.Value,InitialChunkRows=(int)_rows.Value,Mode=_mode.Selected==0?"real":"mock",GroundPopulationCap=profiles[0].MaxFrongs,SunPopulationCap=profiles[1].MaxFrongs};settings.Validate();return new(name,settings,profiles);
    }
    internal void ApplyDraft(NewWorldDraft draft)
    {
        draft.Settings.Validate();_models.SetDraftProfiles(draft.Profiles);_defaults=draft.Settings;_name.Text=draft.Name;_seed.Value=draft.Settings.Seed;_cap.Value=draft.Settings.PopulationCap;_egg.ButtonPressed=draft.Settings.StartWithEgg;_visitor.Disabled=!_egg.ButtonPressed;_visitor.ButtonPressed=draft.Settings.AllowEggVisitor;_population.Value=draft.Settings.InitialPopulation;_population.Editable=!_egg.ButtonPressed;
        _columns.Value=draft.Settings.InitialChunkColumns;_rows.Value=draft.Settings.InitialChunkRows;_mode.Select(draft.Settings.Mode=="mock"?1:0);_personality.SetDraft(new(draft.Settings.PersonalityDefaults,draft.Settings.StartingHunger,draft.Settings.StartingEnergy,draft.Settings.StartingHealth),draft.Settings.CreatureDefaultsByType);
    }
    private void SaveSetup()
    {
        try{if(_store==null||_preview.Busy)return;var d=ReadDraft();var prior=_loaded?.Name.Equals(d.Name,StringComparison.OrdinalIgnoreCase)==true?_loaded:null;_loaded=_store.Save(new(prior?.Id??Guid.NewGuid(),prior?.Revision??0,d.Name,d.Settings,d.Profiles));_refreshSetups();_setups.Select(Array.FindIndex(_saved,s=>s.Id==_loaded.Id));_error.Text="Setup saved.";}catch(Exception error){_error.Text=error.Message;}
    }
    private void LoadSetup()
    {
        try
        {
            if(_preview.Busy)return;int index=_setups.Selected;if(index<0)return;
            if(index<_saved.Length){_loaded=_saved[index];ApplyDraft(new(_loaded.Name,_loaded.Settings,_loaded.Profiles));}
            else{var s=_legacy[index-_saved.Length];_loaded=null;var current=ReadDraft();ApplyDraft(current with{Settings=s.CopyInto(current.Settings),Profiles=s.Profiles});}
            _error.Text="Setup loaded.";
        }catch(Exception error){_error.Text=error.Message;}
    }
    private void SetPreviewBusy(bool busy)
    {_start.Disabled=busy;_saveSetup.Disabled=busy||_store==null;_loadSetup.Disabled=busy||_saved.Length+_legacy.Length==0;for(int i=0;i<3;i++)Tabs.SetTabDisabled(i,busy);}
    private async void Close(){if(_creating)return;try{await CloseAndDrainAsync();}catch(Exception error){_error.Text=error.Message;}}
    public Task CloseAndDrainAsync()=>_closeTask??=CloseCoreAsync();
    private async Task CloseCoreAsync()
    {
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        try{await _preview.StopAndDrainAsync();Hide();QueueFree();}catch{_closeTask=null;throw;}
    }
}
