using Godot;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Simulation;
namespace Fronglet.UI;

public partial class PlayCalibrationWindow : Window
{
    public Action? Closed {get;set;}
    private bool _notifiedClosed;private Fronglet.Inference.Backends.LlamaCppFleet? _boundFleet;private bool _real=true;
    private ModelProfile[] _profiles=[];private Func<PlayPreset,Task> _apply=null!;private string _directory="";private string _fingerprint="";
    private CancellationTokenSource _life=null!;private CancellationTokenSource? _running;private RichTextLabel _results=null!;private Button _run=null!,_cancel=null!;private HBoxContainer _presets=null!;private SpinBox _population=null!;private CheckBox _thinking=null!;private bool _closed;
    private readonly List<(Button Button,PlayPreset Preset)> _choices=[];private bool _reportCanceled;
    public void Initialize(ModelProfile[] profiles,int population,string directory,Func<PlayPreset,Task> apply,CancellationToken token,Fronglet.Inference.Backends.LlamaCppFleet? boundFleet=null,bool real=true)
    {
        _boundFleet=boundFleet;_real=real;_profiles=profiles.Select(p=>p with{}).ToArray();_fingerprint=PlayCalibration.Fingerprint(profiles);_directory=directory;_apply=apply;_life=CancellationTokenSource.CreateLinkedTokenSource(token);
        Title="Fronglet · Calibrate play presets";Theme=GameUi.CreateTheme();Transient=true;Exclusive=true;Size=new(960,750);MinSize=new(760,580);
        var panel=GameUi.Panel(Vector2.Zero,Vector2.Zero,SkyPalette.Cloud);AddChild(panel);panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);var box=new VBoxContainer();box.AddThemeConstantOverride("separation",12);panel.AddChild(box);
        box.AddChild(PixelForms.Heading("Legacy paired diagnostic","lab"));var intro=GameUi.Label("Measure these exact models on this PC. Frongs queue in pairs, with one responder per conversation. Slow retrieves more memories and adds short planning; Fast uses fewer calls. Short paired sample only; not a sustained capacity recommendation. Choosing a legacy candidate explicitly changes its shown profile settings. Use the main-menu Benchmark for sustained evidence.",14,GameUi.Muted);intro.AutowrapMode=TextServer.AutowrapMode.WordSmart;box.AddChild(intro);
        var row=new HBoxContainer();row.AddChild(GameUi.Label("Target population · paired test",14));_population=new SpinBox{MinValue=2,MaxValue=200,Step=2,Value=2};row.AddChild(_population);_thinking=new CheckBox{Text="Check already-enabled Thinking",ButtonPressed=false,TooltipText="This never enables or disables Thinking on either model."};row.AddChild(_thinking);box.AddChild(row);
        _results=new RichTextLabel{Text="The test records CPU/RAM, available local GPU telemetry, model latency, queue wait, token usage and failures. It starts with a small sample before testing the queued target. Device-wide GPU use is not proof of simultaneous GPU predictions.\n\nYour world pauses while this window is open. Existing model load settings are retained.",SelectionEnabled=true,SizeFlagsVertical=Control.SizeFlags.ExpandFill};_results.AddThemeFontSizeOverride("normal_font_size",14);box.AddChild(_results);
        _presets=new HBoxContainer();_presets.AddThemeConstantOverride("separation",12);box.AddChild(_presets);
        var actions=new HBoxContainer();actions.AddThemeConstantOverride("separation",12);box.AddChild(actions);_run=GameUi.Button("Calibrate current models",Run,true);_cancel=GameUi.Button("Cancel",()=>_running?.Cancel());_cancel.Disabled=true;actions.AddChild(_run);actions.AddChild(_cancel);actions.AddChild(new Control{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill});actions.AddChild(GameUi.Button("Close",Close));CloseRequested+=Close;
    }
    private async void Run()
    {
        if(_running!=null)return;_choices.Clear();foreach(var child in _presets.GetChildren()){_presets.RemoveChild(child);child.QueueFree();}_run.Disabled=true;_cancel.Disabled=false;_population.Editable=false;_thinking.Disabled=true;
        _running=CancellationTokenSource.CreateLinkedTokenSource(_life.Token);_running.CancelAfter(TimeSpan.FromMinutes(5));
        try
        {
            var progress=new Progress<CalibrationProgress>(p=>{if(!_closed)_results.Text=$"{p.Stage}\nCompleted turns: {p.Completed}/{p.Planned} · active decisions: {p.Active}\n\nEach conversation waits for its current speaker; all other Frongs can wait without an active model request.";});
            if(!_real)throw new InvalidOperationException("A mock world has no active real backend. Use the hub Benchmark to run a selected model workload.");
            var report=await PlayCalibration.RunAsync(_profiles,(int)_population.Value,_thinking.ButtonPressed,progress,_running.Token,_boundFleet);
            string file=Path.Combine(_directory,"play-calibration-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")+".json");await Task.Run(()=>{Directory.CreateDirectory(_directory);File.WriteAllText(file,JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));});
            if(_closed)return;ShowReport(report,file);
        }
        catch(Exception e){if(!_closed)_results.Text=e is OperationCanceledException?"Calibration canceled; no settings changed.":"Calibration failed: "+e.Message;}
        finally{_running.Dispose();_running=null;if(!_closed){_run.Disabled=false;_cancel.Disabled=true;_population.Editable=true;_thinking.Disabled=false;}else NotifyClosed();}
    }
    public void ShowReport(PlayCalibrationReport report,string file)
    {
        _reportCanceled=report.Canceled;
        var pc=report.Pc;var text=new System.Text.StringBuilder($"{pc.Cpu} · {pc.LogicalProcessors} logical processors\nRAM: {(pc.PhysicalRamMiB.HasValue?(pc.PhysicalRamMiB/1024d).Value.ToString("F1")+" GiB":"unknown")}\n");
        foreach(var device in report.GpuSamples.GroupBy(g=>g.Index)){var gpu=device.Last();text.AppendLine($"GPU: {gpu.Name} · peak device-wide memory {device.Max(g=>g.UsedMemoryMiB):F0}/{gpu.TotalMemoryMiB:F0} MiB");}
        foreach(var model in report.Backend)text.AppendLine($"{model.ApiModelId}: backend slots {model.ParallelPredictions?.ToString()??"unknown"}, context {model.ContextLength?.ToString()??"unknown"}");
        foreach(var probe in report.NativeThinking)text.AppendLine($"Native thinking · {probe.RegistryId}: {probe.Status}");
        text.AppendLine($"\nHighest responsive, fully exercised permit sample: {report.ResponsivePermits}. This is a tested sample, not the PC's absolute limit.");
        foreach(var trial in report.PermitSweep??[])text.AppendLine($"{trial.PermitLimit} permits: peak reserved {trial.PeakPermits}; {trial.Turns.Count(t=>t.Success)}/{trial.Participants} valid decisions; p95 {trial.P95Ms:0} ms.");
        foreach(var preset in report.Presets)
        {
            var trial=preset.Trials.Last();text.AppendLine($"\n{char.ToUpper(preset.Name[0])+preset.Name[1..]} · {preset.Description}\n{preset.Status}\n{trial.Turns.Count(t=>t.Success)}/{trial.Participants} replies · {trial.Seconds:F1}s · inference permits {trial.PeakPermits}/{trial.PermitLimit} · planning calls {trial.PlanRequests}\nTokens: input {trial.InputTokens?.ToString()??"unknown"}, output {trial.OutputTokens?.ToString()??"unknown"}, reasoning {trial.ReasoningTokens?.ToString()??"unknown"}");
            var button=GameUi.Button("Use "+preset.Name,async()=>await ApplyAsync(preset),preset.Name=="normal");button.Disabled=!preset.Verified||report.Canceled;button.TooltipText=preset.Description+"\n"+preset.Status;_presets.AddChild(button);_choices.Add((button,preset));
        }
        if(report.Canceled)text.AppendLine("\nCalibration canceled; partial results cannot be applied.");text.AppendLine("\n"+report.Interpretation+"\n\nReport: "+file);_results.Text=text.ToString();
    }
    private async Task ApplyAsync(PlayPreset preset)
    {
        if(!preset.Verified||PlayCalibration.Fingerprint(_profiles)!=_fingerprint)return;
        foreach(var button in _presets.GetChildren().OfType<Button>())button.Disabled=true;
        Hide();try{await _apply(preset);if(!_closed){Show();_results.Text+="\n\nApplied "+preset.Name+" to this world's saved settings.";}}
        catch(Exception e){if(!_closed){Show();_results.Text+="\n\nCould not apply: "+e.Message;}}
        finally{if(!_closed)foreach(var choice in _choices)choice.Button.Disabled=!choice.Preset.Verified||_reportCanceled;}
    }
    public void Close(){if(_closed)return;_closed=true;_life.Cancel();_running?.Cancel();QueueFree();}
    private void NotifyClosed(){if(!_notifiedClosed){_notifiedClosed=true;Closed?.Invoke();}}
    public override void _ExitTree(){_closed=true;_life?.Cancel();_running?.Cancel();if(_running==null)NotifyClosed();}
}
