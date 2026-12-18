using Godot;
using Fronglet.Inference;
namespace Fronglet.UI;

/// <summary>A phosphor terminal driven by real loader events. Unknown progress stays indeterminate.</summary>
public partial class ModelBootScreen : Control
{
    private readonly Dictionary<string,List<(string Kind,Label Label)>> _models=[];
    private readonly HashSet<string> _ready=[];
    private readonly List<string> _lines=[];
    private Label _stage=null!,_journal=null!,_elapsed=null!;
    private ProgressBar _progress=null!;
    private Button _cancel=null!,_retry=null!,_settings=null!,_back=null!,_fast=null!;
    private double _seconds;
    private bool _working=true;
    private ShaderMaterial _filter=null!;
    public Action? CancelLoading,Retry,OpenModels,Back,UseFastMode;
    private bool _canUseFastMode,_directRecovery;
    public void SetDirectSetupRecovery(bool enabled)
    {
        _directRecovery=enabled;
        if(_settings!=null)_settings.Text=enabled?"Direct backend setup":"Model setup";
        if(_fast!=null)_fast.Visible=!_working&&!enabled&&_canUseFastMode;
    }
    public bool ReducedMotion {get;set;}
    public bool HasKnownProgress=>!_progress.Indeterminate;
    public int ReadyModels=>_ready.Count;
    public void Initialize(string worldName,ModelProfile[] profiles,bool reducedMotion)
    {
        ReducedMotion=reducedMotion;_canUseFastMode=profiles.Any(p=>p.EnableThinking);SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);MouseFilter=MouseFilterEnum.Stop;
        var shade=new ColorRect{Color=new(.015f,.025f,.02f,.97f),MouseFilter=MouseFilterEnum.Stop};AddChild(shade);shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var center=new CenterContainer();AddChild(center);center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var area=GetViewportRect().Size;
        var bezel=new PanelContainer{CustomMinimumSize=new(Math.Clamp(area.X-48,560,1080),Math.Clamp(area.Y-48,380,740))};bezel.AddThemeStyleboxOverride("panel",GameUi.Surface("#29312c",24,25,true));center.AddChild(bezel);
        var shell=new VBoxContainer();shell.AddThemeConstantOverride("separation",10);bezel.AddChild(shell);
        var brand=new HBoxContainer();shell.AddChild(brand);brand.AddChild(GameUi.Label("FRONGLET  /  PERSONAL WORLD TERMINAL",15,new Color("#a3ae9e")));brand.AddChild(new Control{SizeFlagsHorizontal=SizeFlags.ExpandFill});brand.AddChild(GameUi.Label("●  POWER",12,new Color("#9bd39d")));
        // The dummy headless renderer cannot compile sampler helpers. Native
        // captures verify this filter; headless checks exercise the controls.
        _filter=new ShaderMaterial();
        if(DisplayServer.GetName()!="headless"){_filter.Shader=GD.Load<Shader>("res://assets/crt-boot.gdshader");_filter.SetShaderParameter("motion",ReducedMotion?0f:1f);}
        var screen=new SubViewportContainer{Stretch=true,TextureFilter=TextureFilterEnum.Nearest,SizeFlagsVertical=SizeFlags.ExpandFill,SizeFlagsHorizontal=SizeFlags.ExpandFill,CustomMinimumSize=new(0,Math.Clamp(area.Y-310,180,530)),Material=_filter,MouseFilter=MouseFilterEnum.Ignore};shell.AddChild(screen);
        var viewport=new SubViewport{Size=new(1024,560),TransparentBg=false,GuiDisableInput=true,RenderTargetUpdateMode=SubViewport.UpdateMode.Always};screen.AddChild(viewport);
        var inside=new Control();viewport.AddChild(inside);inside.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var black=new ColorRect{Color=new("#06120c"),MouseFilter=MouseFilterEnum.Ignore};inside.AddChild(black);black.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var margin=new MarginContainer();inside.AddChild(margin);margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);foreach(string edge in new[]{"left","right","top","bottom"})margin.AddThemeConstantOverride("margin_"+edge,48);
        var terminal=new VBoxContainer();terminal.AddThemeConstantOverride("separation",12);margin.AddChild(terminal);
        Label Text(string text,int size=17){var label=new Label{Text=text,AutowrapMode=TextServer.AutowrapMode.WordSmart};label.AddThemeFontOverride("font",GameUi.DisplayFont);label.AddThemeFontSizeOverride("font_size",size);label.AddThemeColorOverride("font_color",new("#8df5a5"));return label;}
        terminal.AddChild(Text("FRONGLET / LOCAL MIND SYSTEM",27));terminal.AddChild(Text("BOOT WORLD: "+worldName,16));
        _stage=Text("PREPARING SELECTED BACKEND...",19);terminal.AddChild(_stage);
        foreach(var profile in profiles)
        {
            string kind=profile.RegistryId=="ground-default"?"GROUND":"SUN";
            var label=Text(kind+"  "+profile.ApiModelId+"\n  WAITING  |  thinking "+(profile.EnableThinking?"on":"off"),15);terminal.AddChild(label);if(!_models.ContainsKey(profile.ApiModelId))_models[profile.ApiModelId]=[];_models[profile.ApiModelId].Add((kind,label));
        }
        _journal=Text("",14);_journal.SizeFlagsVertical=SizeFlags.ExpandFill;terminal.AddChild(_journal);
        _progress=new ProgressBar{ShowPercentage=false,Indeterminate=true,CustomMinimumSize=new(0,9)};_progress.AddThemeStyleboxOverride("background",GameUi.Surface("#10271a",0,0));_progress.AddThemeStyleboxOverride("fill",GameUi.Surface("#68d98a",0,0));terminal.AddChild(_progress);
        _elapsed=Text("Waiting for loader events. No estimated percentage.",13);terminal.AddChild(_elapsed);
        var actions=new HFlowContainer();actions.AddThemeConstantOverride("h_separation",10);shell.AddChild(actions);
        _back=GameUi.Button("Back to worlds",()=>Back?.Invoke());_back.Disabled=true;actions.AddChild(_back);_settings=GameUi.Button(_directRecovery?"Direct backend setup":"Model setup",()=>OpenModels?.Invoke());_settings.Disabled=true;actions.AddChild(_settings);actions.AddChild(new Control{SizeFlagsHorizontal=SizeFlags.ExpandFill});
        _retry=GameUi.Button("Retry startup",()=>Retry?.Invoke());_retry.Visible=false;actions.AddChild(_retry);_cancel=GameUi.Button("Cancel loading",()=>{_cancel.Disabled=true;CancelLoading?.Invoke();});actions.AddChild(_cancel);
        _fast=GameUi.Button("Use Thinking off and retry",()=>UseFastMode?.Invoke(),true);_fast.Visible=false;actions.AddChild(_fast);
    }
    public void Report(ModelLoadProgress update)
    {
        _stage.Text=update.Stage.ToUpperInvariant()+(update.ModelId.Length==0?"":" / "+update.ModelId);
        if(update.Stage is "Ready" or "Verified")_ready.Add(update.ModelId);
        if(_models.TryGetValue(update.ModelId,out var labels))foreach(var row in labels)row.Label.Text=row.Kind+"  "+update.ModelId+"\n  "+update.Message;
        string line="> "+(update.ModelId.Length==0?"":update.ModelId+": ")+update.Message;
        if(line.Length>120)line=line[..117]+"...";
        if(_lines.LastOrDefault()!=line){_lines.Add(line);if(_lines.Count>5)_lines.RemoveAt(0);_journal.Text=string.Join("\n",_lines);}
        _progress.Indeterminate=!update.Fraction.HasValue;if(update.Fraction is {} fraction)_progress.Value=Math.Clamp(fraction,0,1)*100;
    }
    public void Failed(string message)
    {_working=false;Report(new("Startup stopped","",message));_progress.Indeterminate=false;_progress.Value=0;_retry.Visible=true;_settings.Disabled=_back.Disabled=false;_cancel.Visible=false;_fast.Visible=_canUseFastMode&&!_directRecovery;}
    public void Complete()
    {_working=false;Report(new("Ready","","Models checked. Entering the world."));_progress.Indeterminate=false;_progress.Value=100;var tween=CreateTween();tween.TweenProperty(this,"modulate:a",0f,.2);tween.TweenCallback(Callable.From(QueueFree));}
    public override void _Process(double delta)
    {if(_elapsed==null)return;if(_working)_seconds+=delta;_elapsed.Text=$"ELAPSED {_seconds:0.0}s  |  {_ready.Count} model IDs loaded"+(_progress.Indeterminate?"  |  waiting for reported progress":"");}
    public override void _ExitTree(){_filter?.Dispose();}
}
