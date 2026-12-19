using Fronglet.Inference;
using Godot;

namespace Fronglet.UI;

public partial class CapacityLabWindow : Window
{
    private CapacityLabSession _session=null!;private NamedSetupStore _store=null!;private NamedModelSetup[] _setups=[];private NamedModelSetup? _testedSetup;private CapacityLabReport? _report;
    private OptionButton _setup=null!,_mode=null!,_recommend=null!;private SpinBox _ground=null!,_sun=null!,_speed=null!,_minutes=null!;private CheckBox _examples=null!;
    private Label _status=null!;private TextEdit _results=null!;private Button _run=null!,_cancel=null!,_retry=null!,_save=null!;private LineEdit _name=null!;
    private CancellationToken _life;private CancellationTokenSource? _stop;private Task? _runTask,_closeTask;private string _directory="";
    public Action? Closed;
    public void ShowExitBlock(string detail,bool acknowledged)=>_status.Text="Exit incomplete: "+detail+(acknowledged?". Exit again to retain the unresolved ledger.":"");
    public bool CanExitWithPreservedLedger=>_runTask==null&&_session.CleanupPending&&!_session.Undrained;
    public void Initialize(NamedSetupStore store,NamedModelSetup current,string directory,CancellationToken life,CapacityLabSession? session=null)
    {
        _session=session??new CapacityLabSession();_store=store;_directory=directory;_life=life;Title="Fronglet · Benchmark";Theme=GameUi.CreateTheme();Transient=true;Exclusive=true;CloseRequested+=Close;
        var panel=GameUi.Panel(Vector2.Zero,Vector2.Zero,SkyPalette.Cloud);AddChild(panel);panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);var box=new VBoxContainer();box.AddThemeConstantOverride("separation",8);panel.AddChild(box);
        box.AddChild(PixelForms.Heading("Benchmark","benchmark"));var hint=GameUi.Label("Disposable simulation, never a personal save. Explicit Run may prepare missing exact models. Borrowed instances are preserved. External workload and native reasoning enforcement may be unknown.",13,GameUi.Muted);hint.AutowrapMode=TextServer.AutowrapMode.WordSmart;box.AddChild(hint);
        var saved=Array.Empty<NamedModelSetup>();string? loadError=null;try{saved=store.List();}catch(Exception e){loadError=e.Message;}_setups=[current.Validated(),..saved.Where(s=>s.Id!=current.Id)];
        var grid=new GridContainer{Columns=2};box.AddChild(grid);void Row(string title,Control control){grid.AddChild(GameUi.Label(title,14));control.SizeFlagsHorizontal=Control.SizeFlags.ExpandFill;grid.AddChild(control);}
        SpinBox Number(string title,double min,double max,double value,double step=1){var spin=new SpinBox{MinValue=min,MaxValue=max,Step=step,Value=value};Row(title,spin);return spin;}
        _setup=new OptionButton{ClipText=true,FitToLongestItem=false};foreach(var s in _setups)_setup.AddItem(s.Name);Row("Exact setup",_setup);_setup.Select(0);
        _mode=new OptionButton();_mode.AddItem("Quick · 70s sampling + readiness");_mode.AddItem("Extended · ~10 min sampling + readiness");_mode.AddItem("Soak · selected wall minutes + readiness");Row("Mode",_mode);_mode.Select(0);
        _ground=Number("Ground actors",0,40,Math.Min(1,current.Profiles[0].MaxFrongs));_sun=Number("Sun actors",0,40,Math.Min(1,current.Profiles[1].MaxFrongs));_speed=Number("Simulation acceleration",.25,4,1,.01);_speed.CustomArrowStep=.25;_minutes=Number("Soak wall minutes",30,120,30);_minutes.Editable=false;_mode.ItemSelected+=i=>_minutes.Editable=i==2;
        _examples=new CheckBox{Text="Keep private prompt/reply/error examples",ButtonPressed=false};box.AddChild(_examples);
        _status=GameUi.Label(loadError??"Ready. No backend has been contacted.",13,GameUi.Teal);_status.AutowrapMode=TextServer.AutowrapMode.WordSmart;box.AddChild(_status);
        var actions=new HBoxContainer();box.AddChild(actions);_run=GameUi.Button("Run exact setup",Start,true);_cancel=GameUi.Button("Cancel and drain",()=>_stop?.Cancel());_retry=GameUi.Button("Retry cleanup",Retry);actions.AddChild(_run);actions.AddChild(_cancel);actions.AddChild(_retry);actions.AddChild(GameUi.Button("Close",Close));
        _results=new TextEdit{Editable=false,WrapMode=TextEdit.LineWrappingMode.Boundary,SizeFlagsVertical=Control.SizeFlags.ExpandFill,CustomMinimumSize=new(0,110),Text="No measurements yet. Quick is a burst, not sustained capacity. No rendered FPS measurement."};box.AddChild(_results);
        var choices=new HBoxContainer();box.AddChild(choices);_recommend=new OptionButton{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};choices.AddChild(_recommend);_name=new LineEdit{PlaceholderText="New setup name",SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};choices.AddChild(_name);_save=GameUi.Button("Save tested candidate",SaveCandidate);choices.AddChild(_save);
        _setup.ItemSelected+=_=>Invalidate();_mode.ItemSelected+=_=>Invalidate();foreach(var spin in new[]{_ground,_sun,_speed,_minutes})spin.ValueChanged+=_=>Invalidate();_examples.Toggled+=_=>Invalidate();UpdateButtons();
    }
    private void Invalidate(){if(_runTask!=null)return;_report=null;_testedSetup=null;_recommend.Clear();_results.Text="Configuration changed. Run again to obtain current evidence.";UpdateButtons();}
    private void UpdateButtons(){bool busy=_runTask!=null;_run.Disabled=busy||_session.CleanupPending;_cancel.Disabled=!busy;_retry.Disabled=busy||!_session.CleanupPending;_setup.Disabled=_mode.Disabled=_examples.Disabled=busy;foreach(var n in new[]{_ground,_sun,_speed})n.Editable=!busy;_minutes.Editable=!busy&&_mode.Selected==2;_save.Disabled=busy||_report==null||!_report.Recommendations.Any(r=>r.Eligible)||_session.CleanupPending;}
    internal CapacityLabRequest ReadRequest()=>new(new[]{"quick","extended","soak"}[_mode.Selected],(int)_ground.Value,(int)_sun.Value,(float)_speed.Value,(int)_minutes.Value,PrivateExamples:_examples.ButtonPressed);
    internal NamedModelSetup SelectedSetup=>_setups[_setup.Selected].Validated();
    private void Start(){if(_runTask!=null||_session.CleanupPending)return;_stop=CancellationTokenSource.CreateLinkedTokenSource(_life);_runTask=RunUiAsync();UpdateButtons();}
    private async Task RunUiAsync()
    {
        // Force one async boundary before Start assigns the task field.
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        try
        {
            var setup=SelectedSetup;var request=ReadRequest();request.Validate(setup);_testedSetup=setup;_report=null;_recommend.Clear();
            var token=_stop!.Token;
            IProgress<LabProgress> progress=new Progress<LabProgress>(p=>{if(IsInstanceValid(this)&&_runTask!=null)_status.Text=$"{p.Stage} · wall {p.WallSeconds:F1}s / sim {p.SimSeconds:F1}s · {p.Accepted}/{p.Received} accepted · queue {p.Pending} · permits {p.Permits}\n{p.Detail}";});
            var report=await Task.Run(()=>_session.RunAsync(setup,request,Path.Combine(_directory,"disposable"),progress,token));_report=report;
            string path=Path.Combine(_directory,"capacity-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")[..8]+".json");await Task.Run(()=>CapacityLabSession.WriteReport(path,report));
            _results.Text=Summarize(report)+"\nPrivate local report: "+path;_status.Text=report.Cleanup+(report.Error==null?"":" | "+report.Error);foreach(var rec in report.Recommendations.Where(r=>r.Eligible))_recommend.AddItem(rec.Name);if(_recommend.ItemCount>0)_recommend.Select(0);
        }
        catch(Exception e){_status.Text=e.Message;}
        finally{_stop?.Dispose();_stop=null;_runTask=null;UpdateButtons();}
    }
    private static string Summarize(CapacityLabReport r)
    {
        var lines=new List<string>{$"Preflight: {(r.Preflight?.Passed==true?"passed":"not passed")} · {r.ColdAndReadinessSeconds:F1}s (load + readiness, not sample)",r.Preflight?.Detail??"",r.Interpretation};
        foreach(var s in r.Stages){var m=s.Metrics.Single(x=>x.Profile=="overall");lines.Add($"\n{s.Name}: {s.InitialGround}/{s.InitialSun} actual Ground/Sun; {s.FinalLiving} living; {s.WallSeconds:F1}s wall, {s.SimulationSeconds:F1}s sim; cooldown {s.AdmissionCooldownSeconds:F2}s (outside sample); completed={s.Completed}. {s.Error}");lines.Add($"HTTP {m.ValidHttp}/{m.HttpAttempts} validated; decisions {m.Accepted}/{m.DecisionsReceived} accepted; stale {m.Stale}; cancelled {m.Cancelled}; drained {m.DrainedAfterWindow}. Input {m.Input.Total?.ToString()??"unknown"}; output {m.Output.Total?.ToString()??"unknown"}; p95 reaction {m.Reaction.P95?.ToString("F0")??"unknown"} ms ({m.Reaction.Samples} samples); peak permits {s.PeakPermits}, HTTP {s.PeakHttp}, queue {s.PeakPending}.");}
        foreach(var rec in r.Recommendations)lines.Add($"{rec.Name}: {rec.Reason}");return string.Join("\n",lines);
    }
    private void SaveCandidate()
    {
        try
        {
            if(_testedSetup==null||_report==null||_recommend.Selected<0||_session.CleanupPending)throw new InvalidOperationException("No current tested candidate.");
            var rec=_report.Recommendations.Single(r=>r.Name==_recommend.GetItemText(_recommend.Selected)&&r.Eligible);var setup=_testedSetup;
            if(setup.Revision>0){var latest=_store.List().SingleOrDefault(x=>x.Id==setup.Id);if(latest==null||latest.Revision!=setup.Revision)throw new InvalidOperationException("The selected setup changed; test again.");}
            var expected=SetupFingerprint.Compute(setup.Profiles,setup.Minds,new{setup.DecisionIntervalSeconds,setup.MaxConversationParticipants,request=_report.Workload});if(expected!=_report.SetupFingerprint)throw new InvalidOperationException("Setup fingerprint changed; test again.");
            _store.Save(setup with{Id=Guid.NewGuid(),Revision=0,Name=_name.Text,Minds=rec.Minds!});_status.Text="Saved as an independent setup. Explicitly copy into a world and run fresh preflight; no world changed.";
        }catch(Exception e){_status.Text=e.Message;}
    }
    private async void Retry(){if(_runTask!=null||_closeTask!=null)return;_retry.Disabled=true;try{await Task.Run(_session.RetryCleanupAsync);_status.Text="Cleanup verified. Earlier report retains its original outcome.";}catch(Exception e){_status.Text="Cleanup unresolved: "+e.Message;}finally{UpdateButtons();}}
    public async void Close(){try{await CloseAndDrainAsync();}catch(Exception e){if(IsInstanceValid(this))_status.Text="Close blocked: "+e.Message;}}
    public Task CloseAndDrainAsync()=>_closeTask??=CloseCoreAsync();
    private async Task CloseCoreAsync()
    {
        // Defer one frame so the shared close task is published before completion.
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        try{_stop?.Cancel();if(_runTask!=null)await _runTask;if(_session.CleanupPending)await Task.Run(_session.RetryCleanupAsync);Closed?.Invoke();QueueFree();}
        catch{_closeTask=null;UpdateButtons();throw;}
    }
}
