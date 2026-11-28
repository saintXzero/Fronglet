using Fronglet.Inference;
using Fronglet.Persistence;
using Fronglet.Simulation;
using Godot;
namespace Fronglet.UI;

public sealed record NewWorldDraft(string Name,WorldSettings Settings,ModelProfile[] Profiles);

public partial class SaveHub : Control
{
    private WorldLibrary _library=null!;
    private WorldSettings _defaults=null!;
    private ModelProfile[] _profiles=[];
    private Func<NewWorldDraft,Task> _create=null!;
    private Func<string,Task> _load=null!;
    private Action<string> _backups=null!;
    private VBoxContainer _saves=null!;
    private Label _message=null!;
    private bool _busy;
    private CancellationToken _stop;
    public void Initialize(WorldLibrary library,WorldSettings defaults,ModelProfile[] profiles,Func<NewWorldDraft,Task> create,Func<string,Task> load,Action<string> backups,Action importLegacy,CancellationToken stop)
    {
        _library=library;_defaults=defaults;_profiles=profiles;_create=create;_load=load;_backups=backups;_stop=stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);MouseFilter=MouseFilterEnum.Stop;
        var background=new ColorRect{Color=new("#193b2c"),MouseFilter=MouseFilterEnum.Ignore};AddChild(background);background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var art=new HubArt{Position=new(0,0),Size=new(1440,900),MouseFilter=MouseFilterEnum.Ignore};AddChild(art);
        var title=GameUi.Label("fronglet",68);title.Position=new(90,120);AddChild(title);
        var subtitle=GameUi.Label("Small lives. A world of their own.",22,GameUi.Muted);subtitle.Position=new(94,213);AddChild(subtitle);
        var intro=GameUi.Label("Plant a beginning.\nCome back to discover what grew.",18);intro.Position=new(96,282);AddChild(intro);
        var buttons=new VBoxContainer{Position=new(94,390),Size=new(300,200)};buttons.AddThemeConstantOverride("separation",12);AddChild(buttons);
        buttons.AddChild(GameUi.Button("New world",OpenNew,true));
        buttons.AddChild(GameUi.Button("Refresh savegames",()=>_ = RefreshAsync()));
        buttons.AddChild(GameUi.Button("Import previous single save",importLegacy));
        buttons.AddChild(GameUi.Button("Exit",()=>GetTree().Quit()));
        _message=GameUi.Label("",14);_message.Position=new(94,620);_message.Size=new(335,135);_message.AutowrapMode=TextServer.AutowrapMode.WordSmart;AddChild(_message);
        var panel=GameUi.Panel(new(500,110),new(840,660));AddChild(panel);
        var layout=new VBoxContainer();layout.AddThemeConstantOverride("separation",15);panel.AddChild(layout);
        layout.AddChild(GameUi.Label("Your worlds",28));layout.AddChild(GameUi.Label("Each save keeps its own world, model settings and three rollback backups.",14,GameUi.Muted));
        var scroll=new ScrollContainer{SizeFlagsVertical=SizeFlags.ExpandFill,HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled};layout.AddChild(scroll);
        _saves=new VBoxContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill};_saves.AddThemeConstantOverride("separation",10);scroll.AddChild(_saves);
    }
    public async Task RefreshAsync()
    {
        try
        {
            var entries=await Task.Run(()=>_library.List(),_stop);if(_stop.IsCancellationRequested)return;
            foreach(var child in _saves.GetChildren()){_saves.RemoveChild(child);child.QueueFree();}
            if(entries.Count==0)_saves.AddChild(GameUi.Label("No worlds yet. Create a new beginning.",18));
            foreach(var entry in entries)
            {
                var card=new PanelContainer();card.AddThemeStyleboxOverride("panel",GameUi.Box("#e1d2a7",13));_saves.AddChild(card);
                var row=new HBoxContainer();row.AddThemeConstantOverride("separation",12);card.AddChild(row);
                var words=new VBoxContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill};row.AddChild(words);
                var name=GameUi.Label(entry.Name,22,GameUi.Ink);name.ClipText=true;words.AddChild(name);
                words.AddChild(GameUi.Label($"Day {1+(int)((entry.SimulationTime+120)/360)} · {entry.LivingFrongs} living Frongs · seed {entry.Seed}",13,GameUi.Ink));
                words.AddChild(GameUi.Label(entry.SavedUtc.ToLocalTime().ToString("dd MMM yyyy  HH:mm"),12,new Color("#667052")));
                var play=GameUi.Button("Play",()=>Run(()=>_load(entry.Id)),true);play.Disabled=!entry.IsValid;row.AddChild(play);row.AddChild(GameUi.Button("Backups",()=>_backups(entry.Id),true));
                if(!entry.IsValid)words.AddChild(GameUi.Label(entry.Error??"Save is unreadable",12,GameUi.Ink));
            }
            _message.Text="Choose a world to load it. No world runs behind this screen.";
        }
        catch(Exception error){if(!_stop.IsCancellationRequested)_message.Text="Could not read savegames: "+error.Message;}
    }
    private void OpenNew()
    {
        if(_busy)return;
        var window=new CreateWorldWindow();AddChild(window);window.Initialize(_defaults,_profiles,async draft=>{await _create(draft);await RefreshAsync();},_stop);window.PopupCentered(new(740,730));
    }
    private async void Run(Func<Task> action)
    {
        if(_busy)return;_busy=true;_message.Text="Opening world…";
        try{await action();}catch(Exception error){_message.Text=error.Message;}finally{_busy=false;}
    }
    public void SetMessage(string message)=>_message.Text=message;
}

public partial class CreateWorldWindow : Window
{
    private ModelProfile[] _profiles=[];
    public void Initialize(WorldSettings defaults,ModelProfile[] profiles,Func<NewWorldDraft,Task> create,CancellationToken stop)
    {
        _profiles=profiles.Select(p=>p with{}).ToArray();Title="New world";Size=new(740,730);Transient=true;Exclusive=true;CloseRequested+=QueueFree;
        var background=new ColorRect{Color=new("#243e31"),MouseFilter=Control.MouseFilterEnum.Ignore};AddChild(background);background.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var margin=new MarginContainer();AddChild(margin);margin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);foreach(var edge in new[]{"left","right","top","bottom"})margin.AddThemeConstantOverride("margin_"+edge,24);
        var layout=new VBoxContainer();layout.AddThemeConstantOverride("separation",11);margin.AddChild(layout);layout.AddChild(GameUi.Label("A new beginning",30));
        void Row(string name,Control field){var row=new HBoxContainer();row.AddChild(GameUi.Label(name,15));row.GetChild<Label>(0).CustomMinimumSize=new(250,34);field.SizeFlagsHorizontal=Control.SizeFlags.ExpandFill;row.AddChild(field);layout.AddChild(row);}
        SpinBox Number(string name,int min,int max,int value){var field=new SpinBox{MinValue=min,MaxValue=max,Value=value,Step=1};Row(name,field);return field;}
        var name=new LineEdit{Text="New clearing",MaxLength=64};Row("World name",name);
        var seed=Number("Seed",0,int.MaxValue,Random.Shared.Next(1,int.MaxValue));
        var population=Number("Starting Frongs",1,1000,defaults.InitialPopulation);
        var cap=Number("Population limit",1,1000,defaults.PopulationCap);
        var columns=Number("Chunks across",1,8,defaults.InitialChunkColumns);var rows=Number("Chunks down",1,8,defaults.InitialChunkRows);
        var mode=new OptionButton();mode.AddItem("Local models / Bionic");mode.AddItem("Mock development");mode.Select(defaults.Mode=="mock"?1:0);Row("Cognition",mode);
        var summary=GameUi.Label("",13,GameUi.Muted);summary.AutowrapMode=TextServer.AutowrapMode.WordSmart;summary.CustomMinimumSize=new(0,55);layout.AddChild(summary);
        void UpdateSummary()=>summary.Text="Models are saved with this world only.\nGround: "+_profiles[0].ApiModelId+"\nSun: "+_profiles[1].ApiModelId;
        UpdateSummary();layout.AddChild(GameUi.Button("Choose models and API settings",()=>
        {
            var editor=new ModelSettingsWindow();AddChild(editor);editor.Initialize(_profiles,p=>{_profiles=p;UpdateSummary();return Task.CompletedTask;},stop);editor.PopupCentered(new(900,690));
        }));
        var note=GameUi.Label("House, workshop and restaurant are available. Designate trees for timber.\nThe complete one-egg care/growth opening is still planned.",13,GameUi.Muted);note.AutowrapMode=TextServer.AutowrapMode.WordSmart;layout.AddChild(note);
        var error=GameUi.Label("",14,new Color("#edb09c"));error.AutowrapMode=TextServer.AutowrapMode.WordSmart;error.CustomMinimumSize=new(0,45);layout.AddChild(error);
        var actions=new HBoxContainer();actions.AddChild(new Control{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill});layout.AddChild(actions);
        var cancel=GameUi.Button("Cancel",QueueFree);actions.AddChild(cancel);Button start=null!;
        start=GameUi.Button("Create world",async()=>
        {
            start.Disabled=cancel.Disabled=true;
            try
            {
                var settings=defaults with{Seed=(int)seed.Value,InitialPopulation=(int)population.Value,PopulationCap=(int)cap.Value,InitialChunkColumns=(int)columns.Value,InitialChunkRows=(int)rows.Value,Mode=mode.Selected==0?"real":"mock",GroundPopulationCap=_profiles[0].MaxFrongs,SunPopulationCap=_profiles[1].MaxFrongs};settings.Validate();
                await create(new(name.Text.Trim(),settings,_profiles));QueueFree();
            }
            catch(Exception exception){error.Text=exception.Message;start.Disabled=cancel.Disabled=false;}
        },true);actions.AddChild(start);
    }
}

public partial class HubArt : Control
{
    private Texture2D? _tree;
    public override void _Ready(){var textures=Fronglet.World.PixelArt.Create();_tree=textures["tree"];foreach(var texture in textures.Values.Distinct())if(texture!=_tree)texture.Dispose();QueueRedraw();}
    public override void _ExitTree(){_tree?.Dispose();}
    public override void _Draw()
    {
        for(int row=0;row<7;row++)for(int col=0;col<8;col++)
        {
            Vector2 p=new(30+(col-row)*44,680+(col+row)*21);
            DrawColoredPolygon([p,p+new Vector2(44,21),p+new Vector2(0,42),p+new Vector2(-44,21)],new Color(col%2==0?"#3b6942":"#3e6e45"));
        }
        if(_tree!=null)foreach(var p in new[]{new Vector2(55,708),new Vector2(195,780),new Vector2(325,710),new Vector2(435,815)})DrawTextureRect(_tree,new(p,new(68,83)),false);
    }
}
