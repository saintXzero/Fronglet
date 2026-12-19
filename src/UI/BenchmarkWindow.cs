using System.Text.Json;
using Fronglet.Inference;
using Godot;
namespace Fronglet.UI;

public partial class BenchmarkWindow : Window
{
    public Action? ClosedAfterDrain {get;set;}
    private bool _notifiedClosed;private Fronglet.Inference.Backends.LlamaCppFleet? _boundFleet;private bool _real=true;
    private RichTextLabel _results=null!;private Button _run=null!,_cancel=null!;private ModelProfile[] _profiles=[];private BenchmarkParticipant[] _participants=[];private string _directory="";private CancellationTokenSource? _runStop;private CancellationTokenSource _life=null!;private bool _closed;private int? _inferencePermits;
    public void Initialize(ModelProfile[] profiles,string resultDirectory,CancellationToken token,IReadOnlyList<BenchmarkParticipant>? participants=null,int? inferencePermits=null,Fronglet.Inference.Backends.LlamaCppFleet? boundFleet=null,bool real=true)
    {
        _boundFleet=boundFleet;_real=real;_inferencePermits=inferencePermits;_profiles=profiles;_participants=participants?.ToArray()??[];_directory=resultDirectory;_life=CancellationTokenSource.CreateLinkedTokenSource(token);Theme=GameUi.CreateTheme();Title="Fronglet · Test current setup";Size=new(940,720);MinSize=new(800,600);Transient=true;Exclusive=true;
        var panel=GameUi.Panel(Vector2.Zero,Vector2.Zero,SkyPalette.Cloud);AddChild(panel);panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);var layout=new VBoxContainer();layout.AddThemeConstantOverride("separation",16);panel.AddChild(layout);
        layout.AddChild(PixelForms.Heading("Test this world’s minds","time"));var intro=GameUi.Label(_participants.Length==0?"No living Frongs are available yet. Hatch the egg or load a populated world.":_participants.Length==1?"1 living Frong · generation probe\nA second Frong is needed to test communication.":$"{_participants.Length} living Frongs · actual assigned models · two message rounds",15,GameUi.Muted);intro.AutowrapMode=TextServer.AutowrapMode.WordSmart;layout.AddChild(intro);
        foreach(var group in _participants.GroupBy(p=>p.RegistryId)){var profile=profiles.FirstOrDefault(p=>p.RegistryId==group.Key);layout.AddChild(GameUi.Label($"{group.Count()} × {profile?.ApiModelId??group.Key}",14,GameUi.Teal));}
        _results=new RichTextLabel{Text="This isolated test uses the current world’s living population and model assignments. It does not change their memories or actions.\n\nMeasures successful requests, latency, actual/unknown token usage, HTTP concurrency and available device-wide GPU telemetry. Client HTTP concurrency is distinct from loaded model prediction slots.\n\nRuns on the active world backend only; no second fleet is started.",SizeFlagsVertical=Control.SizeFlags.ExpandFill,SelectionEnabled=true};_results.AddThemeFontSizeOverride("normal_font_size",15);layout.AddChild(_results);
        var row=new HBoxContainer();row.AddThemeConstantOverride("separation",10);layout.AddChild(row);_run=GameUi.Button("Test current setup",Run,true);_run.Disabled=_participants.Length==0;_cancel=GameUi.Button("Cancel test",()=>_runStop?.Cancel());_cancel.Disabled=true;row.AddChild(_run);row.AddChild(_cancel);row.AddChild(new Control{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill});row.AddChild(GameUi.Button("Close",Close));CloseRequested+=Close;
    }
    private async void Run()
    {
        if(_participants.Length==0||_runStop!=null||_closed)return;_run.Disabled=true;_cancel.Disabled=false;_runStop=CancellationTokenSource.CreateLinkedTokenSource(_life.Token);
        var progress=new Progress<BenchmarkProgress>(p=>{if(!_closed)_results.Text=$"{p.Phase}\nRequests finished: {p.Completed}/{p.Total}\nActive HTTP: {p.ActiveRequests}\nReported prompt tokens: {p.KnownPromptTokens}\nReported output tokens: {p.KnownOutputTokens}\n\nWaiting for the local models…";});
        try
        {
            if(!_real)throw new InvalidOperationException("This is a mock world. Start a real world or use the hub Benchmark to test your selected models.");
            var result=await CommunicationBenchmark.RunForSetupAsync(_profiles,_participants,progress,_runStop.Token,_inferencePermits,_boundFleet);string file=Path.Combine(_directory,$"current-setup-{_participants.Length}-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}.json");await Task.Run(()=>{Directory.CreateDirectory(_directory);File.WriteAllText(file,JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));});if(!_closed)_results.Text=result.ToSummary()+"\n\nDetailed report saved:\n"+file;
        }
        catch(Exception error){if(!_closed)_results.Text=error is OperationCanceledException?"Test canceled.":"Test failed: "+error.Message;}
        finally{if(!_closed){_run.Disabled=_participants.Length==0;_cancel.Disabled=true;}_runStop.Dispose();_runStop=null;if(_closed)NotifyClosed();}
    }
    public void Close(){if(_closed)return;_closed=true;_life.Cancel();_runStop?.Cancel();QueueFree();}
    private void NotifyClosed(){if(!_notifiedClosed){_notifiedClosed=true;ClosedAfterDrain?.Invoke();}}
    public override void _ExitTree(){_closed=true;_life?.Cancel();_runStop?.Cancel();if(_runStop==null)NotifyClosed();}
}
