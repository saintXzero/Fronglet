using Fronglet.Inference;
using Fronglet.Persistence;
using Fronglet.Simulation;
using Godot;
namespace Fronglet.UI;

public sealed record NewWorldDraft(string Name,WorldSettings Settings,ModelProfile[] Profiles);
public partial class SaveHub : Control
{
    private WorldLibrary _library=null!;private WorldSettings _defaults=null!;private ModelProfile[] _profiles=[];
    private Func<NewWorldDraft,Task> _create=null!;private Func<string,Task> _load=null!;private Action<string> _backups=null!;private Action _importLegacy=null!;
    private VBoxContainer _saves=null!;private Label _message=null!;private Button _continue=null!;private string? _latest;
    private bool _busy;private CancellationToken _stop;private MenuBackdrop? _backdrop;
    public Action? OpenSettings {get;set;}
    public Action? OpenModels {get;set;}
    public Action? OpenCapacityLab {get;set;}
    public Action? ExitRequested {get;set;}
    public NamedSetupStore? SetupStore {get;set;}
    public void UpdateDefaults(WorldSettings settings,ModelProfile[]? profiles=null){_defaults=settings;if(profiles!=null)_profiles=ModelConfigurationStore.NormalizeAndValidate(profiles);if(_backdrop!=null)_backdrop.ReducedMotion=settings.ReducedMotion;}
    public void Initialize(WorldLibrary library,WorldSettings defaults,ModelProfile[] profiles,Func<NewWorldDraft,Task> create,Func<string,Task> load,Action<string> backups,Action importLegacy,CancellationToken stop)
    {
        _library=library;_defaults=defaults;_profiles=profiles;_create=create;_load=load;_backups=backups;_importLegacy=importLegacy;_stop=stop;Theme=GameUi.CreateTheme();
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);MouseFilter=MouseFilterEnum.Stop;
        _backdrop=new MenuBackdrop{Size=new(1440,900),MouseFilter=MouseFilterEnum.Ignore,ReducedMotion=defaults.ReducedMotion};AddChild(_backdrop);
        AddChild(new MenuIsland{Position=new(405,0),Size=new(985,620),MouseFilter=MouseFilterEnum.Ignore});
        AddChild(new MenuWordmark{Position=new(42,22),Size=new(336,150),MouseFilter=MouseFilterEnum.Ignore});
        var navPanel=GameUi.Panel(new(42,189),new(336,648),"#14382eea");AddChild(navPanel);var nav=new VBoxContainer();nav.AddThemeConstantOverride("separation",9);navPanel.AddChild(nav);
        Button Nav(string caption,string icon,Action action,bool light=false){var button=new MenuNavButton{Text=caption,IconKind=icon,Light=light};button.Pressed+=action;nav.AddChild(button);return button;}
        Nav("New World","new",()=>OpenNew(),true);_continue=Nav("Continue","continue",()=>{if(_latest!=null)Run(()=>_load(_latest));});_continue.Disabled=true;
        Nav("Load Save","load",OpenLibrary);var models=Nav("Model Setups","models",()=>OpenModels?.Invoke());models.TooltipText="Reusable named model setups; saved worlds keep their own assignments.";Nav("Capacity lab","models",()=>OpenCapacityLab?.Invoke());
        var settings=Nav("Settings","settings",()=>OpenSettings?.Invoke());settings.TooltipText="Gameplay, graphics, audio, models and accessibility defaults.";Nav("Exit","exit",()=>ExitRequested?.Invoke());
        _message=GameUi.Label("",12,GameUi.Muted);_message.AutowrapMode=TextServer.AutowrapMode.WordSmart;_message.CustomMinimumSize=new(300,63);nav.AddChild(_message);
        var presets=GameUi.Panel(new(410,633),new(462,204),"#173d31f5");AddChild(presets);var presetBox=new VBoxContainer();presetBox.AddThemeConstantOverride("separation",10);presets.AddChild(presetBox);
        presetBox.AddChild(GameUi.Label("World Presets",20,GameUi.Gold));var choices=new HBoxContainer();choices.AddThemeConstantOverride("separation",9);presetBox.AddChild(choices);
        foreach(var preset in new[]{("Meadow","meadow",4317,3,3),("Woodland","woodland",9401,3,3),("Tiny island","small",77,2,2)})
        {
            var selected=preset;var button=new WorldPresetButton{Caption=preset.Item1,Kind=preset.Item2,SizeFlagsHorizontal=SizeFlags.ExpandFill};button.TooltipText=$"Seed {preset.Item3} · {preset.Item4} × {preset.Item5} chunks. Customize before starting.";
            button.Pressed+=()=>OpenNew(_defaults with{Seed=selected.Item3,InitialChunkColumns=selected.Item4,InitialChunkRows=selected.Item5,StartWithEgg=true});choices.AddChild(button);
        }
        var recent=GameUi.Panel(new(892,633),new(498,204),"#173d31f5");AddChild(recent);var recentBox=new VBoxContainer();recentBox.AddThemeConstantOverride("separation",8);recent.AddChild(recentBox);
        var heading=new HBoxContainer();recentBox.AddChild(heading);var title=GameUi.Label("Recent Saves",20,GameUi.Gold);title.SizeFlagsHorizontal=SizeFlags.ExpandFill;heading.AddChild(title);var all=GameUi.Button("See all →",OpenLibrary);all.AddThemeFontSizeOverride("font_size",12);heading.AddChild(all);
        _saves=new VBoxContainer();_saves.AddThemeConstantOverride("separation",5);recentBox.AddChild(_saves);
        var footer=GameUi.Label("A small beginning. An unwritten story.",12,GameUi.Muted);footer.Position=new(884,861);AddChild(footer);
    }
    public async Task RefreshAsync()
    {
        try
        {
            var entries=await Task.Run(()=>_library.List(),_stop);if(_stop.IsCancellationRequested)return;
            foreach(var child in _saves.GetChildren()){_saves.RemoveChild(child);child.QueueFree();}
            _latest=entries.FirstOrDefault(e=>e.IsValid)?.Id;_continue.Disabled=_latest==null;_continue.TooltipText=_latest==null?"Begin or import a world first.":"Return to your most recently saved world.";
            foreach(var entry in entries.Take(3))
            {
                var button=GameUi.Button(entry.Name,()=>Run(()=>_load(entry.Id)));button.Alignment=HorizontalAlignment.Left;button.ClipText=true;button.CustomMinimumSize=new(0,38);button.Disabled=!entry.IsValid;button.TooltipText=$"{entry.Name}\nDay {1+(int)(entry.SimulationTime/entry.DayLengthSeconds+1.0/3)} · {entry.LivingFrongs} living Frongs\n{entry.SavedUtc.ToLocalTime():g}";button.AddThemeFontSizeOverride("font_size",14);
                foreach(string state in new[]{"normal","hover","pressed"}){var box=GameUi.Box(state=="hover"?"#3e6048":"#244936",7);box.ContentMarginLeft=40;box.ContentMarginRight=121;button.AddThemeStyleboxOverride(state,box);}
                var glyph=new SaveMarker{Seed=entry.Seed,Position=new(9,8),Size=new(24,21),MouseFilter=MouseFilterEnum.Ignore};button.AddChild(glyph);var date=GameUi.Label(entry.SavedUtc.ToLocalTime().ToString("dd MMM  HH:mm"),11,GameUi.Muted);date.MouseFilter=MouseFilterEnum.Ignore;button.AddChild(date);button.Resized+=()=>date.Position=new(button.Size.X-111,11);_saves.AddChild(button);
            }
            if(entries.Count==0){var empty=GameUi.Label("No worlds yet.\nBegin with one small egg.",14,GameUi.Muted);empty.CustomMinimumSize=new(0,90);_saves.AddChild(empty);}
            _message.Text=_latest==null?"Your first clearing is waiting.":"Your worlds rest until you return.";
        }
        catch(Exception error){if(!_stop.IsCancellationRequested)_message.Text="Could not read saves: "+error.Message;}
    }
    private void OpenNew(WorldSettings? preset=null)
    {
        if(_busy)return;var window=new CreateWorldWindow();AddChild(window);window.Initialize(preset??(_defaults with{Seed=Random.Shared.Next(1,int.MaxValue)}),_profiles,async draft=>{await _create(draft);await RefreshAsync();},_stop,SetupStore);GameUi.Popup(window,new(760,780));
    }
    private void OpenLibrary()
    {
        if(_busy)return;var window=new SaveBrowserWindow();AddChild(window);window.Initialize(_library,id=>Run(()=>_load(id)),id=>{window.QueueFree();_backups(id);},()=>{window.QueueFree();_importLegacy();},_stop);GameUi.Popup(window,new(920,690));
    }
    private async void Run(Func<Task> action){if(_busy)return;_busy=true;_message.Text="Waking the clearing…";try{await action();}catch(Exception error){_message.Text=error.Message;}finally{_busy=false;}}
    public void SetMessage(string message)=>_message.Text=message;
}

public partial class SaveBrowserWindow : Window
{
    public async void Initialize(WorldLibrary library,Action<string> load,Action<string> backups,Action import,CancellationToken stop)
    {
        Title="Fronglet · Load Save";Theme=GameUi.CreateTheme();Size=new(920,690);Transient=true;Exclusive=true;CloseRequested+=QueueFree;
        var panel=GameUi.Panel(Vector2.Zero,Vector2.Zero,"#14382e");AddChild(panel);panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);var box=new VBoxContainer();box.AddThemeConstantOverride("separation",14);panel.AddChild(box);
        box.AddChild(GameUi.Eyebrow("A familiar place, waiting"));box.AddChild(GameUi.Label("Your saved worlds",28));var message=GameUi.Label("Reading saves…",13,GameUi.Muted);box.AddChild(message);
        var scroll=new ScrollContainer{SizeFlagsVertical=Control.SizeFlags.ExpandFill,HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled};box.AddChild(scroll);var saves=new VBoxContainer{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};saves.AddThemeConstantOverride("separation",12);scroll.AddChild(saves);
        var footer=new HBoxContainer();footer.AddThemeConstantOverride("separation",10);box.AddChild(footer);footer.AddChild(GameUi.Button("Import earlier single save",import));footer.AddChild(new Control{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill});footer.AddChild(GameUi.Button("Back",QueueFree));
        try
        {
            var entries=await Task.Run(library.List,stop);if(stop.IsCancellationRequested||!IsInstanceValid(this))return;message.Text=entries.Count==0?"No saves yet. Begin a new world, or import an earlier save.":"Each world keeps its own settings and three previous saves.";
            foreach(var entry in entries)
            {
                var card=GameUi.Panel(Vector2.Zero,Vector2.Zero,"#244936");saves.AddChild(card);var row=new HBoxContainer();row.AddThemeConstantOverride("separation",14);card.AddChild(row);row.AddChild(new SaveLandscape{Seed=entry.Seed,CustomMinimumSize=new(96,84)});
                var words=new VBoxContainer{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};row.AddChild(words);var name=GameUi.Label(entry.Name,22);name.ClipText=true;words.AddChild(name);words.AddChild(GameUi.Label($"Day {1+(int)(entry.SimulationTime/entry.DayLengthSeconds+1.0/3)} · {entry.LivingFrongs} living Frongs",14,GameUi.Gold));words.AddChild(GameUi.Label(entry.SavedUtc.ToLocalTime().ToString("dd MMM yyyy · HH:mm"),12,GameUi.Muted));
                if(!entry.IsValid){var error=GameUi.Label(entry.Error??"Save is unreadable",12,new Color("#e4a18b"));error.AutowrapMode=TextServer.AutowrapMode.WordSmart;words.AddChild(error);}
                var actions=new VBoxContainer();actions.AddThemeConstantOverride("separation",8);row.AddChild(actions);var play=GameUi.Button("Continue",()=>{load(entry.Id);QueueFree();},true);play.Disabled=!entry.IsValid;actions.AddChild(play);actions.AddChild(GameUi.Button("Backups",()=>backups(entry.Id)));
            }
        }
        catch(Exception error){if(!stop.IsCancellationRequested&&IsInstanceValid(this))message.Text="Could not read saves: "+error.Message;}
    }
}
public partial class CreateWorldWindow : Window
{
    private ModelProfile[] _profiles=[];
    public void Initialize(WorldSettings defaults,ModelProfile[] profiles,Func<NewWorldDraft,Task> create,CancellationToken stop,NamedSetupStore? setups=null)
    {
        var minds=defaults.Minds;float decisionInterval=defaults.DecisionIntervalSeconds;int maxGroup=defaults.MaxConversationParticipants;var creatureDefaults=new CreatureDefaultsDraft(defaults.PersonalityDefaults,defaults.StartingHunger,defaults.StartingEnergy,defaults.StartingHealth);_profiles=profiles.Select(p=>p with{}).ToArray();Title="New world";Size=new(740,730);Theme=GameUi.CreateTheme();Transient=true;Exclusive=true;bool creating=false;CloseRequested+=()=>{if(!creating)QueueFree();};
        var background=new ColorRect{Color=new("#1d3932"),MouseFilter=Control.MouseFilterEnum.Ignore};AddChild(background);background.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var margin=new MarginContainer();AddChild(margin);margin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);foreach(var edge in new[]{"left","right","top","bottom"})margin.AddThemeConstantOverride("margin_"+edge,24);
        var shell=new VBoxContainer();shell.AddThemeConstantOverride("separation",12);margin.AddChild(shell);var scroll=new ScrollContainer{HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled,SizeFlagsVertical=Control.SizeFlags.ExpandFill};shell.AddChild(scroll);var layout=new VBoxContainer{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};layout.AddThemeConstantOverride("separation",11);scroll.AddChild(layout);
        layout.AddChild(GameUi.Eyebrow("World setup"));layout.AddChild(GameUi.Label("New world",30));
        void Row(string name,Control field){var row=new HBoxContainer();row.AddChild(GameUi.Label(name,15));row.GetChild<Label>(0).CustomMinimumSize=new(228,34);field.SizeFlagsHorizontal=Control.SizeFlags.ExpandFill;row.AddChild(field);layout.AddChild(row);}
        SpinBox Number(string name,int min,int max,int value){var field=new SpinBox{MinValue=min,MaxValue=max,Value=value,Step=1};Row(name,field);return field;}
        var name=new LineEdit{Text="New clearing",MaxLength=64};Row("World name",name);var seed=Number("Island seed",0,int.MaxValue,defaults.Seed);
        var population=Number("Adult preview Frongs",1,1000,defaults.InitialPopulation);var cap=Number("Population limit",1,1000,defaults.PopulationCap);
        var firstEgg=new CheckBox{Text="Begin with one egg",ButtonPressed=true,TooltipText="Care for one Ground egg. Uncheck for the adult development preview."};Row("Opening",firstEgg);population.Editable=false;firstEgg.Toggled+=enabled=>population.Editable=!enabled;
        var columns=Number("Land · chunks across",1,8,defaults.InitialChunkColumns);var rows=Number("Land · chunks down",1,8,defaults.InitialChunkRows);
        layout.AddChild(GameUi.Button("Personality and starting needs",()=>{var editor=new PopulationDefaultsWindow();AddChild(editor);editor.Initialize(creatureDefaults,draft=>creatureDefaults=draft);GameUi.Popup(editor,new(760,760));}));
        var mode=new OptionButton();mode.AddItem("Local minds · Bionic");mode.AddItem("Mock development");mode.Select(defaults.Mode=="mock"?1:0);Row("Creature minds",mode);
        var summary=GameUi.Label("",12,GameUi.Muted);summary.AutowrapMode=TextServer.AutowrapMode.WordSmart;summary.CustomMinimumSize=new(0,55);layout.AddChild(summary);
        void UpdateSummary()=>summary.Text="These minds belong to this world.\nGround  "+_profiles[0].ApiModelId+"\nSun     "+_profiles[1].ApiModelId;
        UpdateSummary();layout.AddChild(GameUi.Button("Edit models",()=>{var editor=new ModelSettingsWindow();AddChild(editor);editor.Initialize(_profiles,p=>{_profiles=p;UpdateSummary();return Task.CompletedTask;},stop,validateOnSave:false);GameUi.Popup(editor,new(900,690));}));
        if(setups!=null)layout.AddChild(GameUi.Button("Named model setups",()=>{var window=new NamedSetupWindow();AddChild(window);window.Initialize(setups,NamedModelSetup.From("Draft settings",_profiles,defaults with{Minds=minds,DecisionIntervalSeconds=decisionInterval,MaxConversationParticipants=maxGroup}),s=>{_profiles=s.Profiles;minds=s.Minds;decisionInterval=s.DecisionIntervalSeconds;maxGroup=s.MaxConversationParticipants;UpdateSummary();return Task.CompletedTask;},"Copy into draft",null,stop);GameUi.Popup(window,new(850,760));}));
        var note=GameUi.Label("Grow the island later with World tools. Your offerings and building supplies are unlimited.",13,GameUi.Muted);note.AutowrapMode=TextServer.AutowrapMode.WordSmart;layout.AddChild(note);
        var error=GameUi.Label("",14,new Color("#edb09c"));error.AutowrapMode=TextServer.AutowrapMode.WordSmart;error.CustomMinimumSize=new(0,35);layout.AddChild(error);
        var actions=new HBoxContainer();actions.AddThemeConstantOverride("separation",8);actions.AddChild(new Control{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill});shell.AddChild(actions);var cancel=GameUi.Button("Cancel",QueueFree);actions.AddChild(cancel);Button start=null!;
        start=GameUi.Button("Create world",async()=>{if(creating)return;creating=true;start.Disabled=cancel.Disabled=true;try{var settings=defaults with{Minds=minds,DecisionIntervalSeconds=decisionInterval,MaxConversationParticipants=maxGroup,Seed=(int)seed.Value,InitialPopulation=firstEgg.ButtonPressed?1:(int)population.Value,StartWithEgg=firstEgg.ButtonPressed,PersonalityDefaults=creatureDefaults.Personality,StartingHunger=creatureDefaults.Hunger,StartingEnergy=creatureDefaults.Energy,StartingHealth=creatureDefaults.Health,PopulationCap=(int)cap.Value,InitialChunkColumns=(int)columns.Value,InitialChunkRows=(int)rows.Value,Mode=mode.Selected==0?"real":"mock",GroundPopulationCap=_profiles[0].MaxFrongs,SunPopulationCap=_profiles[1].MaxFrongs};settings.Validate();var draft=new NewWorldDraft(name.Text.Trim(),settings,_profiles);Hide();await create(draft);QueueFree();}catch(Exception exception){error.Text=exception.Message;start.Disabled=cancel.Disabled=false;Show();}finally{creating=false;}},true);actions.AddChild(start);
    }
}

public partial class SaveLandscape : Control
{
    public int Seed {get;set;}
    public override void _Ready(){MouseFilter=MouseFilterEnum.Ignore;}
    public override void _Draw()
    {
        DrawRect(new(Vector2.Zero,Size),new Color("#172f2b"));Vector2 origin=new(Size.X/2,18);
        for(int y=0;y<5;y++)for(int x=0;x<5;x++){Vector2 p=origin+new Vector2((x-y)*9,(x+y)*5);bool wet=PlotTerrain.Hash(Seed,x,y)%11<2;DrawColoredPolygon([p,p+new Vector2(9,5),p+new Vector2(0,10),p+new Vector2(-9,5)],new Color(wet?"#6aa3a4":(x+y)%3==0?"#81a967":"#70995d"));}
        for(int i=0;i<3;i++){float x=19+PlotTerrain.Hash(Seed,i,3)%57,y=28+PlotTerrain.Hash(Seed,i,9)%30;DrawRect(new(x,y,3,13),new Color("#a8935c"));DrawRect(new(x-6,y-5,15,14),new Color("#53845b"));DrawRect(new(x-3,y-8,10,11),new Color("#87b46d"));}
    }
}
