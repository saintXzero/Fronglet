using Fronglet.Inference;
using Fronglet.Persistence;
using Fronglet.Simulation;
using Godot;
namespace Fronglet.UI;

public sealed record NewWorldDraft(string Name,WorldSettings Settings,ModelProfile[] Profiles);
public partial class SaveHub : Control
{
    private WorldLibrary _library=null!;private WorldSettings _defaults=null!;private ModelProfile[] _profiles=[];
    private Func<NewWorldDraft,Task> _create=null!;private Func<string,Task> _load=null!;private Action<string> _backups=null!;
    private VBoxContainer _saves=null!;private Label _message=null!;private bool _busy;private CancellationToken _stop;
    public void Initialize(WorldLibrary library,WorldSettings defaults,ModelProfile[] profiles,Func<NewWorldDraft,Task> create,Func<string,Task> load,Action<string> backups,Action importLegacy,CancellationToken stop)
    {
        _library=library;_defaults=defaults;_profiles=profiles;_create=create;_load=load;_backups=backups;_stop=stop;Theme=GameUi.CreateTheme();
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);MouseFilter=MouseFilterEnum.Stop;
        var background=new ColorRect{Color=new("#122e2b"),MouseFilter=MouseFilterEnum.Ignore};AddChild(background);background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(new HubArt{Size=new(1440,900),MouseFilter=MouseFilterEnum.Ignore});
        var eyebrow=GameUi.Eyebrow("A little world with lives of its own");eyebrow.Position=new(78,101);AddChild(eyebrow);
        var title=GameUi.Label("fronglet",68);title.Position=new(72,126);AddChild(title);
        var intro=GameUi.Label("Plant a beginning.\nStay curious about what grows.",20,GameUi.Muted);intro.Position=new(80,223);intro.AddThemeConstantOverride("line_spacing",8);AddChild(intro);
        var buttons=new VBoxContainer{Position=new(80,330),Size=new(354,190)};buttons.AddThemeConstantOverride("separation",12);AddChild(buttons);
        var begin=GameUi.Button("+  Begin a new world",OpenNew,true);begin.CustomMinimumSize=new(0,48);buttons.AddChild(begin);
        buttons.AddChild(GameUi.Button("Refresh your worlds",()=>_ = RefreshAsync()));
        var import=GameUi.Button("Import an earlier save",importLegacy);import.TooltipText="Copy the old single save into this library. The original stays intact.";buttons.AddChild(import);
        buttons.AddChild(GameUi.Button("Leave the clearing",()=>GetTree().Quit()));
        _message=GameUi.Label("",13,GameUi.Muted);_message.Position=new(80,545);_message.Size=new(395,63);_message.AutowrapMode=TextServer.AutowrapMode.WordSmart;AddChild(_message);
        var panel=GameUi.Panel(new(575,100),new(780,690),"#1d3932");AddChild(panel);var layout=new VBoxContainer();layout.AddThemeConstantOverride("separation",17);panel.AddChild(layout);
        layout.AddChild(GameUi.Eyebrow("Return to a familiar place"));layout.AddChild(GameUi.Label("Your worlds",30));
        var help=GameUi.Label("Every world keeps its own memories, minds and three previous saves.",14,GameUi.Muted);help.AutowrapMode=TextServer.AutowrapMode.WordSmart;layout.AddChild(help);
        var scroll=new ScrollContainer{SizeFlagsVertical=SizeFlags.ExpandFill,HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled};layout.AddChild(scroll);
        _saves=new VBoxContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill};_saves.AddThemeConstantOverride("separation",14);scroll.AddChild(_saves);
        var footer=GameUi.Label("Small choices. Unwritten stories.",12,GameUi.Muted);footer.Position=new(1048,838);AddChild(footer);
    }
    public async Task RefreshAsync()
    {
        try
        {
            var entries=await Task.Run(()=>_library.List(),_stop);if(_stop.IsCancellationRequested)return;
            foreach(var child in _saves.GetChildren()){_saves.RemoveChild(child);child.QueueFree();}
            if(entries.Count==0)
            {
                var empty=GameUi.Panel(Vector2.Zero,new(0,200),"#233f35");_saves.AddChild(empty);var words=new VBoxContainer();empty.AddChild(words);words.AddChild(GameUi.Label("The first page is yours.",23));
                var caption=GameUi.Label("A seed, a patch of land, a few small lives.\nBegin a world to watch their story unfold.",16,GameUi.Muted);caption.AutowrapMode=TextServer.AutowrapMode.WordSmart;words.AddChild(caption);
            }
            foreach(var entry in entries)
            {
                var card=new PanelContainer();card.AddThemeStyleboxOverride("panel",GameUi.Box("#2d4a3c",14));_saves.AddChild(card);
                var row=new HBoxContainer();row.AddThemeConstantOverride("separation",15);card.AddChild(row);row.AddChild(new SaveLandscape{Seed=entry.Seed,CustomMinimumSize=new(96,84)});
                var words=new VBoxContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill};row.AddChild(words);words.AddThemeConstantOverride("separation",5);
                var name=GameUi.Label(entry.Name,23);name.ClipText=true;words.AddChild(name);
                words.AddChild(GameUi.Label($"Day {1+(int)((entry.SimulationTime+120)/360)}  /  {entry.LivingFrongs} lives",14,GameUi.Gold));
                words.AddChild(GameUi.Label(entry.SavedUtc.ToLocalTime().ToString("dd MMM yyyy · HH:mm"),12,GameUi.Muted));
                var actions=new VBoxContainer();actions.AddThemeConstantOverride("separation",8);row.AddChild(actions);
                var play=GameUi.Button("Continue",()=>Run(()=>_load(entry.Id)),true);play.Disabled=!entry.IsValid;actions.AddChild(play);var rollback=GameUi.Button("Backups",()=>_backups(entry.Id));rollback.TooltipText="Restore one of this world's three previous saves.";actions.AddChild(rollback);
                if(!entry.IsValid){var error=GameUi.Label(entry.Error??"Save is unreadable",12,new Color("#e3a590"));error.AutowrapMode=TextServer.AutowrapMode.WordSmart;words.AddChild(error);}
            }
            _message.Text="Your worlds rest until you return.\nChoose Continue to wake one.";
        }
        catch(Exception error){if(!_stop.IsCancellationRequested)_message.Text="Could not read saved worlds: "+error.Message;}
    }
    private void OpenNew(){if(_busy)return;var window=new CreateWorldWindow();AddChild(window);window.Initialize(_defaults,_profiles,async draft=>{await _create(draft);await RefreshAsync();},_stop);GameUi.Popup(window,new(740,730));}
    private async void Run(Func<Task> action){if(_busy)return;_busy=true;_message.Text="Waking the clearing…";try{await action();}catch(Exception error){_message.Text=error.Message;}finally{_busy=false;}}
    public void SetMessage(string message)=>_message.Text=message;
}

public partial class CreateWorldWindow : Window
{
    private ModelProfile[] _profiles=[];
    public void Initialize(WorldSettings defaults,ModelProfile[] profiles,Func<NewWorldDraft,Task> create,CancellationToken stop)
    {
        _profiles=profiles.Select(p=>p with{}).ToArray();Title="A new beginning";Size=new(740,730);Theme=GameUi.CreateTheme();Transient=true;Exclusive=true;CloseRequested+=QueueFree;
        var background=new ColorRect{Color=new("#1d3932"),MouseFilter=Control.MouseFilterEnum.Ignore};AddChild(background);background.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var margin=new MarginContainer();AddChild(margin);margin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);foreach(var edge in new[]{"left","right","top","bottom"})margin.AddThemeConstantOverride("margin_"+edge,24);
        var scroll=new ScrollContainer{HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled};margin.AddChild(scroll);var layout=new VBoxContainer{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};layout.AddThemeConstantOverride("separation",11);scroll.AddChild(layout);
        layout.AddChild(GameUi.Eyebrow("A seed for an unwritten story"));layout.AddChild(GameUi.Label("A new beginning",30));
        void Row(string name,Control field){var row=new HBoxContainer();row.AddChild(GameUi.Label(name,15));row.GetChild<Label>(0).CustomMinimumSize=new(228,34);field.SizeFlagsHorizontal=Control.SizeFlags.ExpandFill;row.AddChild(field);layout.AddChild(row);}
        SpinBox Number(string name,int min,int max,int value){var field=new SpinBox{MinValue=min,MaxValue=max,Value=value,Step=1};Row(name,field);return field;}
        var name=new LineEdit{Text="New clearing",MaxLength=64};Row("World name",name);var seed=Number("Island seed",0,int.MaxValue,Random.Shared.Next(1,int.MaxValue));
        var population=Number("Starting Frongs",1,1000,defaults.InitialPopulation);var cap=Number("Population limit",1,1000,defaults.PopulationCap);
        var columns=Number("Land · chunks across",1,8,defaults.InitialChunkColumns);var rows=Number("Land · chunks down",1,8,defaults.InitialChunkRows);
        var mode=new OptionButton();mode.AddItem("Local minds · Bionic");mode.AddItem("Mock development");mode.Select(defaults.Mode=="mock"?1:0);Row("Creature minds",mode);
        var summary=GameUi.Label("",12,GameUi.Muted);summary.AutowrapMode=TextServer.AutowrapMode.WordSmart;summary.CustomMinimumSize=new(0,55);layout.AddChild(summary);
        void UpdateSummary()=>summary.Text="These minds belong to this world.\nGround  "+_profiles[0].ApiModelId+"\nSun     "+_profiles[1].ApiModelId;
        UpdateSummary();layout.AddChild(GameUi.Button("Choose models and API settings",()=>{var editor=new ModelSettingsWindow();AddChild(editor);editor.Initialize(_profiles,p=>{_profiles=p;UpdateSummary();return Task.CompletedTask;},stop);GameUi.Popup(editor,new(900,690));}));
        var note=GameUi.Label("Grow the island later with World tools. Your offerings and building supplies are unlimited.",13,GameUi.Muted);note.AutowrapMode=TextServer.AutowrapMode.WordSmart;layout.AddChild(note);
        var error=GameUi.Label("",14,new Color("#edb09c"));error.AutowrapMode=TextServer.AutowrapMode.WordSmart;error.CustomMinimumSize=new(0,35);layout.AddChild(error);
        var actions=new HBoxContainer();actions.AddThemeConstantOverride("separation",8);actions.AddChild(new Control{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill});layout.AddChild(actions);var cancel=GameUi.Button("Cancel",QueueFree);actions.AddChild(cancel);Button start=null!;
        start=GameUi.Button("Begin this world",async()=>{start.Disabled=cancel.Disabled=true;try{var settings=defaults with{Seed=(int)seed.Value,InitialPopulation=(int)population.Value,PopulationCap=(int)cap.Value,InitialChunkColumns=(int)columns.Value,InitialChunkRows=(int)rows.Value,Mode=mode.Selected==0?"real":"mock",GroundPopulationCap=_profiles[0].MaxFrongs,SunPopulationCap=_profiles[1].MaxFrongs};settings.Validate();await create(new(name.Text.Trim(),settings,_profiles));QueueFree();}catch(Exception exception){error.Text=exception.Message;start.Disabled=cancel.Disabled=false;}},true);actions.AddChild(start);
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
public partial class HubArt : Control
{
    private readonly Dictionary<string,Texture2D> _art=[];private float _time;
    public override void _Ready(){foreach(var pair in Fronglet.World.PixelArt.Create())_art[pair.Key]=pair.Value;QueueRedraw();}
    public override void _ExitTree(){foreach(var texture in _art.Values.Distinct())texture.Dispose();}
    public override void _Process(double delta){_time+=(float)delta;QueueRedraw();}
    public override void _Draw()
    {
        for(int i=0;i<28;i++){Vector2 p=new(35+i*53%1410,33+i*71%840);float alpha=.1f+.08f*MathF.Sin(_time*.45f+i);DrawRect(new(p,new(2,2)),new Color(.76f,.84f,.66f,alpha));}
        Vector2 center=new(285,702);Color shadow=new("#0b2424");DrawEllipse(center+new Vector2(0,95),new(230,43),shadow);
        for(int y=0;y<7;y++)for(int x=0;x<8;x++)
        {
            if((x==0&&y==0)||(x==7&&y>4)||(y==6&&x<2))continue;Vector2 p=center+new Vector2((x-y)*30-10,(x+y)*14-70);var corners=new[]{p,p+new Vector2(30,14),p+new Vector2(0,28),p+new Vector2(-30,14)};
            if(y==6)DrawColoredPolygon([corners[2],corners[3],corners[3]+new Vector2(0,16),corners[2]+new Vector2(0,16)],new Color("#766f4b"));
            bool water=x>4&&y<3;DrawColoredPolygon(corners,new Color(water?"#5c999d":(x+y)%4==0?"#7c9e5c":"#6d9555"));
            if(water)DrawLine(p+new Vector2(-7,15),p+new Vector2(7,15),new Color("#9ac8ba"),1);
        }
        if(_art.TryGetValue("tree",out var tree))foreach(var point in new[]{new Vector2(150,720),new Vector2(359,678),new Vector2(195,752)})DrawTextureRect(tree,new(point-new Vector2(35,70),new(70,90)),false);
        if(_art.TryGetValue("ground:2:0",out var ground))DrawTextureRect(ground,new(new Vector2(220,674),new(67,75)),false);
        if(_art.TryGetValue("sun:2:0",out var sun))DrawTextureRect(sun,new(new Vector2(285,699),new(67,75)),false);
        for(int i=0;i<7;i++){Vector2 p=new(65+i*57,645+i*37%170);p.Y+=MathF.Sin(_time*.5f+i)*6;DrawRect(new(p,new(3,3)),new Color(.89f,.85f,.51f,.4f+.25f*MathF.Sin(_time+i)));}
    }
    private void DrawEllipse(Vector2 center,Vector2 radius,Color color){var points=Enumerable.Range(0,32).Select(i=>center+new Vector2(MathF.Cos(i*Mathf.Tau/32)*radius.X,MathF.Sin(i*Mathf.Tau/32)*radius.Y)).ToArray();DrawColoredPolygon(points,color);}
}
