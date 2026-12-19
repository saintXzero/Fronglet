using Fronglet.Inference;
using Fronglet.Persistence;
using Fronglet.Simulation;
using Godot;
namespace Fronglet.UI;

public sealed record NewWorldDraft(string Name,WorldSettings Settings,ModelProfile[] Profiles);
public partial class SaveHub : Control
{
    internal Func<ConversationPreviewSession>? CreatePreviewSession {get;set;}
    private WorldLibrary _library=null!;private WorldSettings _defaults=null!;private ModelProfile[] _profiles=[];
    private Func<NewWorldDraft,Task> _create=null!;private Func<string,Task> _load=null!;private Action<string> _backups=null!;private Action _importLegacy=null!;
    private VBoxContainer _saves=null!;private Label _message=null!;private Button _continue=null!;private string? _latest;
    private bool _busy;private CancellationToken _stop;private MenuBackdrop? _backdrop;private MenuIsland? _island;
    public Action? OpenSettings {get;set;}
    public Action? OpenModels {get;set;}
    public Action? OpenCapacityLab {get;set;}
    public Action? ExitRequested {get;set;}
    public NamedSetupStore? SetupStore {get;set;}
    public void UpdateDefaults(WorldSettings settings,ModelProfile[]? profiles=null){_defaults=settings;if(profiles!=null)_profiles=ModelConfigurationStore.NormalizeAndValidate(profiles);if(_backdrop!=null)_backdrop.ReducedMotion=settings.ReducedMotion;_island?.Preferences(settings.ReducedMotion,settings.VoiceVolume,settings.VoiceSoundVersion);}
    public void Initialize(WorldLibrary library,WorldSettings defaults,ModelProfile[] profiles,Func<NewWorldDraft,Task> create,Func<string,Task> load,Action<string> backups,Action importLegacy,CancellationToken stop)
    {
        _library=library;_defaults=defaults;_profiles=profiles;_create=create;_load=load;_backups=backups;_importLegacy=importLegacy;_stop=stop;Theme=GameUi.CreateTheme();
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);MouseFilter=MouseFilterEnum.Stop;
        _backdrop=new MenuBackdrop{Size=new(1440,900),MouseFilter=MouseFilterEnum.Ignore,ReducedMotion=defaults.ReducedMotion};AddChild(_backdrop);
        _island=new MenuIsland{Name="LivingIsland",Position=new(408,31),Size=new(975,572),MouseFilter=MouseFilterEnum.Ignore};_island.Preferences(defaults.ReducedMotion,defaults.VoiceVolume,defaults.VoiceSoundVersion);AddChild(_island);
        AddChild(new MenuWordmark{Position=new(42,22),Size=new(336,150),MouseFilter=MouseFilterEnum.Ignore});
        var navPanel=GameUi.Panel(new(42,189),new(336,648),SkyPalette.Cloud);AddChild(navPanel);
        var nav=new VBoxContainer();nav.AddThemeConstantOverride("separation",7);navPanel.AddChild(nav);
        void Section(string text){
            var row=new HBoxContainer{MouseFilter=MouseFilterEnum.Ignore};row.AddThemeConstantOverride("separation",9);nav.AddChild(row);
            row.AddChild(GameUi.Label(text,16,new Color(SkyPalette.Secondary)));
            var rule=new ColorRect{Color=new("#A3C5D8"),CustomMinimumSize=new(0,3),SizeFlagsHorizontal=SizeFlags.ExpandFill,SizeFlagsVertical=SizeFlags.ShrinkCenter,MouseFilter=MouseFilterEnum.Ignore};row.AddChild(rule);}
        Button Nav(string caption,string icon,Action action,bool light=false){var button=new MenuNavButton{Text=caption,IconKind=icon,Light=light};button.Pressed+=action;nav.AddChild(button);return button;}
        Section("WORLD");
        var first=Nav("New World","new_world",()=>OpenNew(),true);first.CallDeferred(Control.MethodName.GrabFocus);_continue=Nav("Continue","continue",()=>{if(_latest!=null)Run(()=>_load(_latest));});_continue.Disabled=true;
        VisibilityChanged+=()=>{if(IsVisibleInTree())(_continue.Disabled?first:_continue).CallDeferred(Control.MethodName.GrabFocus);};
        Nav("Load Save","load",OpenLibrary);
        Section("OPTIONS");
        var models=Nav("Model Setups","model_setup",()=>OpenModels?.Invoke());models.TooltipText="Reusable named model setups; saved worlds keep their own assignments.";var benchmark=Nav("Benchmark","benchmark",()=>OpenCapacityLab?.Invoke());benchmark.AccessibilityName=benchmark.Text;benchmark.TooltipText="Benchmark your selected model setup with disposable actors.";
        var settings=Nav("Settings","settings",()=>OpenSettings?.Invoke());settings.TooltipText="Gameplay, graphics, audio, models and accessibility defaults.";Nav("Exit","exit",()=>ExitRequested?.Invoke());
        var spacer=new Control{SizeFlagsVertical=SizeFlags.ExpandFill,MouseFilter=MouseFilterEnum.Ignore};nav.AddChild(spacer);
        _message=GameUi.Label("",18,new Color(SkyPalette.Secondary));_message.AutowrapMode=TextServer.AutowrapMode.WordSmart;_message.CustomMinimumSize=new(287,51);nav.AddChild(_message);
        var presets=GameUi.Panel(new(401,628),new(482,209),SkyPalette.Cloud);AddChild(presets);var presetBox=new VBoxContainer();presetBox.AddThemeConstantOverride("separation",11);presets.AddChild(presetBox);
        presetBox.AddChild(GameUi.Label("World Presets",23,new Color(SkyPalette.Ink)));var choices=new HBoxContainer();choices.AddThemeConstantOverride("separation",9);presetBox.AddChild(choices);
        foreach(var preset in new[]{("Meadow","meadow",4317,3,3),("Woodland","woodland",9401,3,3),("Tiny island","small",77,2,2)})
        {
            var selected=preset;var button=new WorldPresetButton{Caption=preset.Item1,Kind=preset.Item2,SizeFlagsHorizontal=SizeFlags.ExpandFill};button.TooltipText=$"Seed {preset.Item3} · {preset.Item4} × {preset.Item5} chunks. Customize before starting.";
            button.Pressed+=()=>OpenNew(_defaults with{Seed=selected.Item3,InitialChunkColumns=selected.Item4,InitialChunkRows=selected.Item5,StartWithEgg=true});choices.AddChild(button);
        }
        var recent=GameUi.Panel(new(899,628),new(493,209),SkyPalette.Cloud);AddChild(recent);var recentBox=new VBoxContainer();recentBox.AddThemeConstantOverride("separation",8);recent.AddChild(recentBox);
        var heading=new HBoxContainer();recentBox.AddChild(heading);var title=GameUi.Label("Recent Saves",23,new Color(SkyPalette.Ink));title.SizeFlagsHorizontal=SizeFlags.ExpandFill;heading.AddChild(title);var all=GameUi.Button("See all →",OpenLibrary);all.AddThemeFontSizeOverride("font_size",17);heading.AddChild(all);
        _saves=new VBoxContainer();_saves.AddThemeConstantOverride("separation",5);recentBox.AddChild(_saves);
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
                var button=GameUi.Button(entry.Name,()=>Run(()=>_load(entry.Id)));button.Alignment=HorizontalAlignment.Left;button.FocusMode=FocusModeEnum.All;button.ClipText=true;button.TextOverrunBehavior=TextServer.OverrunBehavior.TrimEllipsis;button.CustomMinimumSize=new(0,38);button.Disabled=!entry.IsValid;button.TooltipText=$"{entry.Name}\nDay {1+(int)(entry.SimulationTime/entry.DayLengthSeconds+1.0/3)} · {entry.LivingFrongs} living Frongs\n{entry.SavedUtc.ToLocalTime():g}";button.AddThemeFontSizeOverride("font_size",17);
                foreach(var (state,fill,role) in new[]{("normal",SkyPalette.Cloud,"plate"),("hover",SkyPalette.Paper,"active"),("pressed",SkyPalette.Sky,"well"),("hover_pressed",SkyPalette.Sky,"well"),("disabled",SkyPalette.DisabledFill,"muted")}){
                    // GameUi's stamp is shared. Only this row needs asymmetric space for its date.
                    var box=(StyleBoxTexture)PixelSkin.Frame(fill,role,8,7).Duplicate(false);box.ContentMarginLeft=41;box.ContentMarginRight=150;button.AddThemeStyleboxOverride(state,box);}
                var glyph=new SaveMarker{Seed=entry.Seed,Position=new(8,8),Size=new(25,21),MouseFilter=MouseFilterEnum.Ignore};button.AddChild(glyph);
                var date=GameUi.Label(entry.SavedUtc.ToLocalTime().ToString("dd MMM  HH:mm"),17,new Color(entry.IsValid?SkyPalette.Secondary:SkyPalette.DisabledInk));
                date.AnchorLeft=date.AnchorRight=1;date.AnchorBottom=1;date.OffsetLeft=-145;date.OffsetRight=-13;date.HorizontalAlignment=HorizontalAlignment.Right;date.VerticalAlignment=VerticalAlignment.Center;
                button.AddChild(date);_saves.AddChild(button);
            }
            if(entries.Count==0){var empty=GameUi.Label("No worlds yet.\nBegin with one small egg.",19,new Color(SkyPalette.Secondary));empty.CustomMinimumSize=new(0,90);_saves.AddChild(empty);}
            _message.Text=_latest==null?"A small world is waiting.":"Your worlds rest until you return.";
        }
        catch(Exception error){if(!_stop.IsCancellationRequested)_message.Text="Could not read saves: "+error.Message;}
    }
    private void OpenNew(WorldSettings? preset=null)
    {
        if(_busy)return;var window=new CreateWorldWindow();AddChild(window);window.Initialize(preset??(_defaults with{Seed=Random.Shared.Next(1,int.MaxValue)}),_profiles,async draft=>{await _create(draft);await RefreshAsync();},_stop,SetupStore,new WorldCreationSetupStore(Path.Combine(_library.RootDirectory,".setups")));if(CreatePreviewSession!=null)window.Preview.SessionFactory=CreatePreviewSession;GameUi.Popup(window,new(1000,780));
    }
    public async Task DrainCreationPreviewsAsync()
    {
        // This is the existing hub shutdown gate. Retire our local cue before
        // the application's normal exit destroys the audio mixing server.
        var porchDrain=_island?.DrainForExitAsync()??Task.CompletedTask;
        try{foreach(var window in GetChildren().OfType<CreateWorldWindow>().ToArray())await window.Preview.StopAndDrainAsync();}
        finally{await porchDrain;}
    }
    private void OpenLibrary()
    {
        if(_busy)return;var window=new SaveBrowserWindow{Visible=false};AddChild(window);window.Initialize(_library,id=>Run(()=>_load(id)),id=>{window.QueueFree();_backups(id);},()=>{window.QueueFree();_importLegacy();},_stop,RefreshAsync);GameUi.Popup(window,new(920,690));
    }
    private async void Run(Func<Task> action){if(_busy)return;_busy=true;_message.Text="Opening your world…";try{await action();}catch(Exception error){_message.Text=error.Message;}finally{_busy=false;}}
    public void SetMessage(string message){_message.Text=message;_island?.ResumeAfterExitError();}
}

public partial class SaveLandscape : Control
{
    public int Seed {get;set;}
    public override void _Ready(){MouseFilter=MouseFilterEnum.Ignore;}
    public override void _Draw()
    {
        DrawRect(new(Vector2.Zero,Size),new Color(SkyPalette.Sky));Vector2 origin=new(Size.X/2,18);
        for(int y=0;y<5;y++)for(int x=0;x<5;x++){Vector2 p=origin+new Vector2((x-y)*9,(x+y)*5);bool wet=PlotTerrain.Hash(Seed,x,y)%11<2;DrawColoredPolygon([p,p+new Vector2(9,5),p+new Vector2(0,10),p+new Vector2(-9,5)],new Color(wet?"#6aa3a4":(x+y)%3==0?"#81a967":"#70995d"));}
        for(int i=0;i<3;i++){float x=19+PlotTerrain.Hash(Seed,i,3)%57,y=28+PlotTerrain.Hash(Seed,i,9)%30;DrawRect(new(x,y,3,13),new Color("#a8935c"));DrawRect(new(x-6,y-5,15,14),new Color("#53845b"));DrawRect(new(x-3,y-8,10,11),new Color("#87b46d"));}
    }
}
