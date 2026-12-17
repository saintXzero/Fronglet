using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Persistence;
using Fronglet.Simulation;

namespace Fronglet.GameplaySoak;

internal sealed record Options(string Mode,string Output,int Ground,int Sun,int Seconds,int Warmup,int Cycles,int Seed,string? SetupPath=null,string? WorldPath=null)
{
    public int Population=>Ground+Sun;
    public static Options Parse(string[] a)
    {
        if(a.Length is not (8 or 10))throw new ArgumentException("mock|loopback|live OUTPUT.jsonl GROUND SUN SECONDS WARMUP_SECONDS CYCLES SEED [SETUP_EXPORT WORLD_SETTINGS.json|WORLD.sqlite]");
        int N(int i)=>int.Parse(a[i],CultureInfo.InvariantCulture);
        var o=new Options(a[0],Path.GetFullPath(a[1]),N(2),N(3),N(4),N(5),N(6),N(7),a.Length==10?a[8]:null,a.Length==10?a[9]:null);
        if(o.Mode is not ("mock" or "loopback" or "live")||(o.Mode=="live")!=(a.Length==10)||o.Ground<0||o.Sun<0||o.Ground>40||o.Sun>40||o.Population is <1 or >40||!(o.Seconds is >=5 and <=180 or >=1800 and <=7200)||o.Warmup is <0 or >120||o.Cycles is <1 or >3||o.Seed<0)throw new ArgumentException("Invalid workload: smoke 5–180 s or soak 1800–7200 s, warmup 0–120 s, cycles 1–3, population 1–40.");
        return o;
    }
}
internal sealed class Report : IDisposable
{
    internal static readonly JsonSerializerOptions Json=new(){PropertyNamingPolicy=JsonNamingPolicy.CamelCase,PropertyNameCaseInsensitive=true};
    private readonly StreamWriter _writer;
    private long _sequence;
    public Report(string path){Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);_writer=new(new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read));}
    public void Row(string kind,object data){_writer.WriteLine(JsonSerializer.Serialize(new{schemaVersion=1,sequence=++_sequence,utc=DateTimeOffset.UtcNow,kind,data},Json));_writer.Flush();}
    public void Dispose()=>_writer.Dispose();
}
internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        using var stop=new CancellationTokenSource();ConsoleCancelEventHandler handler=(_,e)=>{e.Cancel=true;stop.Cancel();};Console.CancelKeyPress+=handler;
        try
        {
            if(args is ["boundary-self-test"])return await SelfTests.BoundaryFixture();
            if(args.Length==0||args is ["self-test"])return await SelfTests.Run();
            var o=Options.Parse(args);using var report=new Report(o.Output);
            var runner=new Runner(o,report);return await runner.Run(stop.Token)?0:1;
        }
        catch(Exception ex){Console.Error.WriteLine(ex.GetType().Name+": "+ex.Message);return 1;}
        finally{Console.CancelKeyPress-=handler;}
    }
}
internal sealed class Runner(Options o,Report report)
{
    private FileStream? _lock;
    private CognitionScheduler? _scheduler;
    private NamedModelSetup? _selectedSetup;
    private int _cycle;
    private bool _releaseAttempted,_prepareAttempted;
    private readonly Dictionary<string,ModelInstanceEvidence[]?> _beforeInventory=new(StringComparer.Ordinal);
    private readonly Dictionary<string,ModelAdmissionCooldown> _cooldowns=new(StringComparer.Ordinal);
    private static readonly HttpClient InventoryHttp=new(){Timeout=Timeout.InfiniteTimeSpan};
    internal static NamedModelSetup FixtureSetup()=>new NamedModelSetup(Guid.NewGuid(),"synthetic",0,[new(){RegistryId="ground-default",ApiModelId="fixture-ground",Endpoint="http://fixture.invalid/v1",ContextLength=8192,ConcurrencyLimit=2,BackendParallelPredictions=2,ResponseMode="schema"},new(){RegistryId="sun-default",ApiModelId="fixture-sun",Endpoint="http://fixture.invalid/v1",ContextLength=8192,ConcurrencyLimit=2,BackendParallelPredictions=2,ResponseMode="schema"}],new(){InferencePermits=4,Planning="social",MeditationInterval=30}).Validated();
    private (NamedModelSetup Setup,WorldSave Initial) Inputs()
    {
        var setup=o.Mode=="live"?NamedSetupStore.ReadExport(o.SetupPath!):FixtureSetup();
        if(o.Ground>setup.Profiles[0].MaxFrongs||o.Sun>setup.Profiles[1].MaxFrongs)throw new InvalidDataException("Selected population exceeds profile cap.");
        WorldSave initial;
        if(o.WorldPath!=null)
        {
            bool saved=Path.GetExtension(o.WorldPath).Equals(".sqlite",StringComparison.OrdinalIgnoreCase);
            if(saved)initial=SqliteWorldStore.Load(o.WorldPath);
            else
            {
                using var input=JsonDocument.Parse(File.ReadAllText(o.WorldPath));
                saved=input.RootElement.EnumerateObject().Any(p=>p.Name.Equals("settings",StringComparison.OrdinalIgnoreCase));
                initial=saved?input.RootElement.Deserialize<WorldSave>(Report.Json)??throw new InvalidDataException("Missing snapshot."):WorldSnapshots.Capture(new SimulationWorld(WorldSettings.Load(o.WorldPath)));
            }
            if(saved&&(initial.ModelProfiles==null||!ModelConfigurationStore.NormalizeAndValidate(initial.ModelProfiles).SequenceEqual(setup.Profiles)))throw new InvalidDataException("Snapshot profile mismatch or absent saved profiles.");
            var s=initial.Settings;
            if(s.Mode!="real"||s.Seed!=o.Seed||s.Minds!=setup.Minds||s.DecisionIntervalSeconds!=setup.DecisionIntervalSeconds||s.MaxConversationParticipants!=setup.MaxConversationParticipants||s.PopulationCap>40||s.GroundPopulationCap>setup.Profiles[0].MaxFrongs||s.SunPopulationCap>setup.Profiles[1].MaxFrongs)throw new InvalidDataException("World settings differ from selected live setup/seed/caps. Use an explicit matching disposable input.");
        }
        else
        {
            var stage=new LabStage("gameplay fixture",setup,o.Ground,o.Sun,o.Seconds);
            var world=CapacityLabSession.CreateWorld(stage,o.Seed);
            initial=WorldSnapshots.Capture(world);
        }
        var restored=WorldSnapshots.Restore(initial);
        if(restored.Creatures.Count>40||restored.Creatures.Count(f=>!f.IsDead&&f.Species=="ground")!=o.Ground||restored.Creatures.Count(f=>!f.IsDead&&f.Species=="sun")!=o.Sun)throw new InvalidDataException("Actual initial living population differs from selected mix, or total actors exceed 40.");
        if(restored.Settings.FixedStepSeconds!=.05f)throw new InvalidDataException("Expected canonical 0.05-second fixed step.");
        return(setup,initial);
    }
    public async Task<bool> Run(CancellationToken token)
    {
        bool success=false;string? error=null;int completed=0;string cleanup="not acquired";
        report.Row("header",new{mode=o.Mode,synthetic=o.Mode!="live",o.Ground,o.Sun,o.Seconds,o.Warmup,o.Cycles,o.Seed,headless=true,interpretation="Device-wide GPU only; no rendering, simultaneous GPU predictions, safe population or leak proof."});
        try
        {
            var (setup,initial)=Inputs();_selectedSetup=setup;
            report.Row("input",new{fingerprint=SetupFingerprint.Compute(setup.Profiles,setup.Minds),requested=setup.Profiles.Select(RequestedModelSettings.From),initial.Settings,initial.Time,initial.RandomState,snapshotSha256=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(initial))),actors=initial.Creatures.Select(f=>new{f.Id,f.Species,f.ModelProfile,f.X,f.Y,f.Hunger,f.Energy,f.Health}),food=initial.Foods.Count});
            for(int i=1;i<=o.Cycles;i++)
            {
                token.ThrowIfCancellationRequested();_cycle=i;
                cleanup="not acquired";_releaseAttempted=false;_prepareAttempted=false;_beforeInventory.Clear();
                report.Row("process_state",new{cycle=i,stage="before_prepare",memory=ProcessObservation.Capture()});
                if(o.Mode=="live")
                {
                    _lock=BackendWorkloadLock.Acquire();cleanup="held";
                    await Inventory(setup,"before",i);
                    if(setup.Profiles.Where(p=>LocalModelSetup.UsesManagedEndpoint(p.Endpoint)).Any(p=>_beforeInventory.GetValueOrDefault(p.Endpoint)==null))throw new IOException("Managed before-inventory unavailable; preparation refused.");
                    token.ThrowIfCancellationRequested();_prepareAttempted=true;
                    var preflight=await ModelPreflight.RunAsync(setup,null,token);report.Row("preflight",new{cycle=i,preflight.Passed,preflight.Stage,preflight.Error,preflight.WallSeconds,preflight.Requested,preflight.Observed});
                    if(!preflight.Passed||CapacityLabPolicy.PreflightCapacityFailure(preflight)!=null)throw new InvalidOperationException("Preflight failed: "+(preflight.Error??CapacityLabPolicy.PreflightCapacityFailure(preflight)));
                }
                using var transport=o.Mode=="loopback"?new FixtureTransport():null;
                // Do not dispose a live transport underneath a non-cooperative provider. The live provider uses shared HTTP.
                using var http=transport==null?null:new HttpClient(transport);
                var warm=new LabMetrics(false);var measured=new LabMetrics(false);var after=new LabMetrics(false);
                int phase=0;
                LocalInferenceProvider? local=o.Mode=="mock"?null:new LocalInferenceProvider(setup.Profiles,http,LocalModelSetup.BindingFor,_cooldowns,o.Mode=="loopback"?(static _=>false):null){RequireFullAllowance=true,EvaluationTrace=a=>{int p=Volatile.Read(ref phase);(p==0?warm:p==1?measured:after).Attempt(a with{FinishReason=a.FinishReason is "stop" or "length" or "content_filter" or "tool_calls" ? a.FinishReason : null});}};
                IInferenceProvider provider=local is null?new MockInferenceProvider():local;
                if(local!=null)
                {
                    await local.ValidateAsync(token);var bindings=local.ObserveBindings();report.Row("bindings",new{cycle=i,bindings});
                    foreach(var b in bindings){var p=setup.Profiles.Single(p=>p.RegistryId==b.RegistryId);if(b.ContextLength is int c&&c<p.ContextLength||b.BackendSlots is int n&&n!=p.RequestedBackendParallel)throw new InvalidDataException("Observed backend configuration mismatch: "+b.RegistryId);}
                    while(_cooldowns.Values.Any(c=>c.Remaining>0))await Task.Delay(250,token);
                }
                var world=WorldSnapshots.Restore(initial);
                var tracker=new RequestTracker();
                _scheduler=new CognitionScheduler(provider,setup.Minds.InferencePermits,Math.Max(1,world.Settings.PopulationCap),setup.Profiles.Max(p=>p.RequestTimeoutSeconds)*(setup.Minds.Planning=="off"?4:6)+15){DecisionQueued=tracker.Enqueue};
                var window=new Window(world,_scheduler,local,report,i,warm,measured,after,tracker,o.Mode=="live");
                try
                {
                    // Warmup is a separate moving-world window, not a reset or synthetic prompt pass.
                    if(o.Warmup>0)await window.Measure(o.Warmup,"warmup",token);
                    Volatile.Write(ref phase,1);await window.Measure(o.Seconds,"measurement",token);
                }
                finally
                {
                    Volatile.Write(ref phase,2);
                    window.Censor();world.CancelCognition();
                    try{await _scheduler.DrainAsync(TimeSpan.FromSeconds(10));}
                    catch{window.Unresolved();throw;}
                    window.Consume(true);_scheduler=null;
                    window.Finish();
                }
                if(o.Mode=="live"){cleanup=await Release(setup,i);if(!cleanup.StartsWith("released",StringComparison.Ordinal))throw new IOException("Unresolved cleanup: "+cleanup);}
                completed++;if(o.Mode!="live")cleanup="synthetic scheduler drained; no backend ownership";
                report.Row("process_state",new{cycle=i,stage="after_drain_release",memory=ProcessObservation.Capture(),note="Provider/world references may still be alive; no forced GC."});
            }
            token.ThrowIfCancellationRequested();success=true;
        }
        catch(Exception ex){error=ex.GetType().Name+": "+ModelPreflight.Bounded(ex.Message);}
        finally
        {
            // No retry after an unsuccessful drain or release. A held lock remains held until process exit.
            if(_lock!=null&&_scheduler==null&&cleanup=="held"&&!_releaseAttempted)
            {
                try{if(_prepareAttempted)cleanup=await Release(_selectedSetup!,_cycle);else{_lock.Dispose();_lock=null;cleanup="no preparation attempted; lock released";}}catch(Exception ex){cleanup="unresolved: "+ex.GetType().Name;}
            }
            else if(_scheduler!=null)cleanup="undrained; no release attempted; workload lock retained until process exit";
            report.Row("footer",new{completedCycles=completed,success=success&&_scheduler==null&&_lock==null,canceled=token.IsCancellationRequested,error,cleanup,complete=true});
        }
        return success&&_scheduler==null&&_lock==null;
    }
    private async Task<bool?> Inventory(NamedModelSetup setup,string stage,int cycle)
    {
        bool? parity=true;
        foreach(string endpoint in setup.Profiles.Select(p=>p.Endpoint).Distinct())
        {
            bool managed=LocalModelSetup.UsesManagedEndpoint(endpoint);
            try
            {
                var rows=(await LocalModelSetup.ReadInventoryAsync(endpoint,InventoryHttp,CancellationToken.None)).OrderBy(x=>x.InstanceId,StringComparer.Ordinal).ToArray();
                if(stage=="before")_beforeInventory[endpoint]=rows;
                bool? same=stage=="after"&&_beforeInventory.TryGetValue(endpoint,out var before)&&before!=null?before.SequenceEqual(rows):null;
                if(stage=="after"&&managed)parity=same==false||parity==false?false:same==null||parity==null?null:true;
                // Unmanaged inventory remains observational only; no effect on managed lease parity.
                report.Row("inventory",new{cycle,stage,endpoint,managed,instances=rows,owned=LocalModelSetup.OwnedModelIds,sameAsBefore=same});
            }
            catch(Exception e)
            {
                if(stage=="before")_beforeInventory[endpoint]=null;
                if(stage=="after"&&managed&&parity!=false)parity=null;
                report.Row("inventory",new{cycle,stage,endpoint,managed,instances=(object?)null,error=e.GetType().Name,sameAsBefore=(bool?)null});
            }
        }
        return parity;
    }
    private async Task<string> Release(NamedModelSetup setup,int cycle)
    {
        if(_scheduler!=null)throw new InvalidOperationException("Cannot release before drain.");
        _releaseAttempted=true;
        string? failure=null;IReadOnlyList<string>? released=null;var ownedBefore=LocalModelSetup.OwnedModelIds.ToArray();
        try{using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(45));released=await LocalModelSetup.ReleaseOwnedAsync(timeout.Token);if(LocalModelSetup.HasPendingCleanup)failure="pending lease ledger";}
        catch(Exception e){failure=ModelPreflight.Bounded(e.Message);}
        bool? parity=await Inventory(setup,"after",cycle);
        if(parity==false)failure=(failure==null?"":failure+" | ")+"managed inventory differs from baseline; external changes possible";
        if(parity==null&&setup.Profiles.Any(p=>LocalModelSetup.UsesManagedEndpoint(p.Endpoint)))failure=(failure==null?"":failure+" | ")+"managed inventory parity unknown";
        report.Row("cleanup",new{cycle,ownedBefore,released,failure,managedInventoryParity=setup.Profiles.Any(p=>LocalModelSetup.UsesManagedEndpoint(p.Endpoint))?parity:null,externalOwnershipUnverified=setup.Profiles.Any(p=>!LocalModelSetup.UsesManagedEndpoint(p.Endpoint)),pending=LocalModelSetup.HasPendingCleanup,recoveryWarnings=LocalModelSetup.RecoveryWarnings});
        if(failure!=null)return "unresolved: "+failure;
        _lock!.Dispose();_lock=null;return setup.Profiles.Any(p=>!LocalModelSetup.UsesManagedEndpoint(p.Endpoint))?"released; external ownership unverified":"released";
    }
}
