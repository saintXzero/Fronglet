using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
using Fronglet.Persistence;
using Fronglet.Simulation;

namespace Fronglet.Inference;

public sealed record CapacityLabRequest(string Mode,int Ground,int Sun,float Acceleration=1,int SoakMinutes=30,int Seed=4317,bool PrivateExamples=false)
{
    public int Population=>Ground+Sun;
    public void Validate(NamedModelSetup setup)
    {
        if(Mode is not("quick" or "extended" or "soak" or "settlement")||Ground<0||Sun<0||Ground>40||Sun>40||Population>40||!float.IsFinite(Acceleration)||Acceleration is <.25f or >4||SoakMinutes is <30 or >120||Seed<0)throw new InvalidDataException("Invalid Benchmark workload (0–40 actors, .25–4x, 30–120 minute soak).");
        if(Ground>setup.Profiles[0].MaxFrongs||Sun>setup.Profiles[1].MaxFrongs)throw new InvalidDataException("Requested mix exceeds a selected species cap.");
        if(Population==0&&Mode!="quick")throw new InvalidDataException("Zero living actors support readiness only, not a population test.");
    }
}
public sealed record LabProgress(string Stage,double WallSeconds,double SimSeconds,int Received,int Accepted,int Pending,int Permits,string Detail);
public sealed record LabStageReport(string Name,string Preset,int PlannedGround,int PlannedSun,int InitialGround,int InitialSun,int FinalLiving,double PlannedSeconds,double WallSeconds,double SimulationSeconds,float Acceleration,int PermitLimit,int PeakPermits,int PeakPending,int PeakTalkers,double? SampledPermitUtilization,int PeakHttp,IReadOnlyDictionary<string,int> PeakHttpByProfile,
    RequestedModelSettings[] Requested,CognitionTuning Minds,float DecisionIntervalSeconds,int MaxConversationParticipants,RuntimeBindingObservation[] Observed,string Fingerprint,LabModelMetrics[] Metrics,LabMemorySample[] Memory,GpuSample[] Gpu,string[] GpuStatus,long? PostWarmupPrivateDelta,int Checkpoints,string? Error,bool Completed,double AdmissionCooldownSeconds=0,SettlementEvaluationReport? Settlement=null);
public sealed record LabRecommendation(string Name,bool Eligible,string Reason,string? TestedFingerprint,CognitionTuning? Minds);
public sealed record CapacityLabReport(DateTimeOffset StartedUtc,CapacityLabRequest Workload,string SetupName,string SetupFingerprint,PreflightReport? Preflight,double ColdAndReadinessSeconds,LabStageReport[] Stages,LabModelMetrics[] Overall,LabRecommendation[] Recommendations,string? Error,string Cleanup,bool Canceled,PcObservation Pc,string Interpretation);
public sealed record SettlementEvaluationReport(IReadOnlyDictionary<string,long> ReceivedOffers,IReadOnlyDictionary<string,long> AcceptedGoals,SettlementTotals? InitialTimber,SettlementTotals? FinalTimber,long? UnexplainedTimberDelta,ConstructionSite[] Sites,int HallBeds,int OccupiedHallBeds,int HallFoodPortions,string Interpretation,IReadOnlyDictionary<string,long>? EventCounts=null,SettlementEvent[]? RecentEvents=null);
internal sealed record LabStage(string Name,NamedModelSetup Setup,int Ground,int Sun,double Seconds,string? SkipReason=null);

/// <summary>One engine-independent run. Owns the exclusive workload lock and
/// scheduler until bounded drain succeeds; failed drain never authorizes unload.</summary>
public sealed class CapacityLabSession
{
    private FileStream? _workload;
    private CognitionScheduler? _scheduler;
    private int _busy;
    private readonly CapacityLabRuntime _runtime;
    private readonly Dictionary<string,ModelAdmissionCooldown> _cooldowns=new(StringComparer.Ordinal);
    public CapacityLabSession():this(CapacityLabRuntime.Production()){}
    internal CapacityLabSession(CapacityLabRuntime runtime)=>_runtime=runtime;
    public bool CleanupPending=>_workload!=null;
    public bool Undrained=>_scheduler!=null;
    public static void WriteReport(string path,CapacityLabReport report)=>NamedSetupStore.WriteAtomic(Path.GetFullPath(path),report,false);
    internal static NamedModelSetup Preset(NamedModelSetup setup,string name)
    {
        var m=setup.Minds;var next=name switch
        {
            "fast"=>m with{Preset="fast",RetrievedMemories=Math.Min(m.RetrievedMemories,2),MemoryCharacters=Math.Min(m.MemoryCharacters,700),Planning="off"},
            "normal"=>m with{Preset="normal"},
            "slow"=>m with{Preset="slow",RetrievedMemories=Math.Max(m.RetrievedMemories,8),MemoryCharacters=Math.Max(m.MemoryCharacters,2400),RoutineInterval=Math.Max(m.RoutineInterval,10),MeditationCharacters=Math.Max(m.MeditationCharacters,3200),Planning=m.Planning=="off"?"important":m.Planning},
            _=>throw new ArgumentException("Unknown preset")
        };return (setup with{Minds=next}).Validated();
    }
    internal static LabStage[] Plan(NamedModelSetup setup,CapacityLabRequest request,bool oversubscribedFixture=false)
    {
        request.Validate(setup);if(request.Population==0)return [];
        var stages=new List<LabStage>();
        void Add(string name,NamedModelSetup s,int population,double seconds)
        {
            int ground=(int)Math.Round((double)population*request.Ground/request.Population,MidpointRounding.AwayFromZero),sun=population-ground;
            if(population>=2&&request.Ground>0&&request.Sun>0){ground=Math.Clamp(ground,1,population-1);sun=population-ground;}
            string? skip=population>request.Population?"Outside the selected actor limit; not dispatched.":ground>s.Profiles[0].MaxFrongs||sun>s.Profiles[1].MaxFrongs?"Stage mix exceeds selected species caps; not measured.":null;
            stages.Add(new(name,s,ground,sun,seconds,skip));
        }
        if(request.Mode=="settlement"){Add("settlement adoption",setup,request.Population,Math.Max(180,request.SoakMinutes*60));return stages.ToArray();}
        if(request.Mode=="soak"){Add("soak selected setup",setup,request.Population,request.SoakMinutes*60);return stages.ToArray();}
        // A lower client limit is an explicit test candidate, never a backend reload.
        var low=setup with{Profiles=setup.Profiles.Select(p=>p with{BackendParallelPredictions=p.RequestedBackendParallel,ConcurrencyLimit=1}).ToArray(),Minds=setup.Minds with{InferencePermits=2}};
        // A bounded production comparison starts with one actor from each selected role.
        // The pre-existing synthetic lifecycle control intentionally uses four actors
        // against two permits so it has both active and still-undispatched work to cancel.
        Add("conservative admission",low,Math.Min(oversubscribedFixture?4:2,request.Population),request.Mode=="quick"?20:30);
        if(request.Mode=="quick"){Add("selected admission comparison",setup,Math.Min(4,request.Population),20);Add("selected short mixed sample",setup,request.Population,30);return stages.ToArray();}
        foreach(int n in new[]{4,10,20,40,request.Population}.Distinct().Order())Add("selected population "+n,setup,n,45);
        foreach(string name in new[]{"fast","normal","slow"})Add("sustained candidate "+name,Preset(setup,name),request.Population,120);
        return stages.ToArray();
    }
    internal static SimulationWorld CreateWorld(LabStage stage,int seed,bool settlement=false)
    {
        int population=stage.Ground+stage.Sun;if(population<1)throw new InvalidOperationException("No actors for representative simulation.");
        var s=stage.Setup;var world=new SimulationWorld(new(){Mode="real",Seed=seed,PopulationCap=population,InitialPopulation=population,GroundPopulationCap=stage.Ground,SunPopulationCap=stage.Sun,Minds=s.Minds,DecisionIntervalSeconds=s.DecisionIntervalSeconds,MaxConversationParticipants=s.MaxConversationParticipants,StartingHunger=25,StartingEnergy=85,AutosaveEnabled=false});
        if(world.Creatures.Count(f=>f.Species=="ground")!=stage.Ground||world.Creatures.Count(f=>f.Species=="sun")!=stage.Sun)throw new InvalidOperationException("Disposable population mix mismatch.");
        // Heterogeneous initial needs and real work affordances; no scripted model
        // replies or manufactured accepted outcomes. Real simulation decides what occurs.
        for(int i=0;i<world.Creatures.Count;i++)
        {
            var f=world.Creatures[i];f.NextDecision=i*.13;f.Hunger=i%7==0?72:i%5==0?50:20;f.Energy=i%9==0?23:85;f.NextMeditation=world.Time+8+i%6*3;
            if(i%4==0)world.PlaceFood(world.FindLand(f.Position+new Vector2(18,0)));
        }
        if(!settlement)foreach(var tree in world.Props.Where(p=>p.Kind=="tree").OrderBy(p=>Vector2.DistanceSquared(p.Position,new Vector2(790,500))).Take(6))world.DesignateTree(tree.Id);
        return world;
    }
    public async Task<CapacityLabReport> RunAsync(NamedModelSetup input,CapacityLabRequest request,string privateScratchDirectory,IProgress<LabProgress>? progress,CancellationToken token)
    {
        if(Interlocked.Exchange(ref _busy,1)!=0)throw new InvalidOperationException("Benchmark is already running.");
        if(_workload!=null){Volatile.Write(ref _busy,0);throw new InvalidOperationException("Finish cleanup of the previous Benchmark run before starting another run.");}
        try
        {
            var setup=input.Validated();request.Validate(setup);var plan=Plan(setup,request,oversubscribedFixture:_runtime.Synthetic&&_runtime.FixtureStageSeconds.HasValue);if(_runtime.FixtureStageSeconds is {} fixtureSeconds)plan=plan.Select(s=>s with{Seconds=fixtureSeconds}).ToArray();var pc=_runtime.Synthetic?new PcObservation("fixture",1,null,null,"synthetic — not hardware evidence"):PlayCalibration.ObservePc();var started=DateTimeOffset.UtcNow;var timer=Stopwatch.StartNew();var stages=new List<LabStageReport>();var all=new LabMetrics(request.PrivateExamples);PreflightReport? preflight=null;string? error=null;string cleanup="not acquired";double ready=0;
            try
            {
                token.ThrowIfCancellationRequested();_workload=_runtime.Acquire();_cooldowns.Clear();
                preflight=await _runtime.Preflight(setup,new InlineProgress<ModelLoadProgress>(p=>progress?.Report(new(p.Stage,timer.Elapsed.TotalSeconds,0,0,0,0,0,p.Message))),token).ConfigureAwait(false);ready=timer.Elapsed.TotalSeconds;
                if(!preflight.Passed)throw new ModelResponseException(preflight.Error??"PreflightFailed",preflight.Stage,preflight.Detail??"Readiness failed.");
                if(CapacityLabPolicy.PreflightCapacityFailure(preflight) is {} preflightCapacity)throw new ModelResponseException(preflightCapacity,"preflight","Capacity failure observed during readiness; escalation refused.");
                for(int stageIndex=0;stageIndex<plan.Length;stageIndex++)
                {
                    var stage=plan[stageIndex];
                    token.ThrowIfCancellationRequested();var row=await RunStageAsync(stage,request,privateScratchDirectory,pc,all,progress,token).ConfigureAwait(false);stages.Add(row);
                    if(Undrained)throw new InvalidOperationException("Scheduler drain unresolved; no model release attempted.");
                    if(token.IsCancellationRequested)break;
                    if(CapacityLabPolicy.CapacityFailure(row.Metrics) is {} capacity){error="Stopped escalation: "+capacity;break;}
                    // Planned heavier comparisons are not authorization to escalate an unobserved setup.
                    if(!_runtime.Synthetic&&stage.SkipReason==null&&plan.Skip(stageIndex+1).FirstOrDefault(s=>s.SkipReason==null) is {} nextStage&&nextStage.Ground+nextStage.Sun>stage.Ground+stage.Sun)
                    {
                        bool sampled=row.Metrics.Where(m=>m.Profile=="ground-default"&&stage.Ground>0||m.Profile=="sun-default"&&stage.Sun>0)
                            .All(m=>m.Accepted>0&&m.Accepted>=m.DecisionsReceived*.8);
                        if(!sampled){error="Stopped escalation: no adequate observed engine acceptance on each represented profile.";break;}
                    }
                    // Stage failures are retained; after a failed low-load stage do
                    // not escalate automatically into heavier tests.
                    if(!row.Completed&&stage.SkipReason==null){error=row.Error??"Stage incomplete";break;}
                    var overall=row.Metrics.First(m=>m.Profile=="overall");if(stage.SkipReason==null&&(overall.DecisionsReceived==0||overall.LogicalValid<overall.DecisionsReceived*.8)){error="Stopped escalation: no completed decisions or fewer than 80% of received decisions validated.";break;}
                }
            }
            catch(Exception ex){error=ModelPreflight.Category(ex,token)+": "+ModelPreflight.Bounded(ex.Message);if(ready==0)ready=timer.Elapsed.TotalSeconds;}
            finally
            {
                if(_workload!=null){try{if(Undrained)throw new IOException("Scheduler drain unresolved; retry explicitly before model release.");await CleanupCoreAsync().ConfigureAwait(false);cleanup="Verified current-session owned release; borrowed instances were not targeted.";}catch(Exception ex){cleanup="UNRESOLVED: "+ModelPreflight.Bounded(ex.Message);}}
            }
            var recommendations=Recommendations(stages,request,token.IsCancellationRequested||error!=null||CleanupPending||_runtime.Synthetic);
            return new(started,request,setup.Name,SetupFingerprint.Compute(setup.Profiles,setup.Minds,new{setup.DecisionIntervalSeconds,setup.MaxConversationParticipants,request}),preflight,ready,stages.ToArray(),all.Snapshot(),recommendations,error,cleanup,token.IsCancellationRequested,pc,(_runtime.Synthetic?"SYNTHETIC LIFECYCLE FIXTURE — no hardware evidence. ":"")+"Preflight, stage sampling and inter-stage admission cooldown clocks are separate. An unresolved drain report is a partial snapshot; late attempts after return are not included. Population counts independent simulated actors; weighted permits, client HTTP and native backend slots are distinct. Headless virtual presentation, no rendered FPS. GPU telemetry device-wide only; candidate runtime process names do not establish attribution, WDDM per-process/shared GPU and runtime build/first-token/native reasoning enforcement unknown. External non-Fronglet workloads may be present. No semantic acceptance; inspect opt-in examples privately. Mixed-stage overall totals are not a homogeneous throughput estimate.");
        }
        finally{Volatile.Write(ref _busy,0);}
    }
    private async Task<LabStageReport> RunStageAsync(LabStage stage,CapacityLabRequest request,string scratch,PcObservation pc,LabMetrics all,IProgress<LabProgress>? progress,CancellationToken token)
    {
        var setup=stage.Setup with{Profiles=_runtime.EffectiveProfiles?.Invoke(stage.Setup.Profiles)??stage.Setup.Profiles};var minds=setup.Minds;var timer=new Stopwatch();var metrics=new LabMetrics(request.PrivateExamples);var memory=new List<LabMemorySample>();var gpu=new ConcurrentBag<GpuSample>();var gpuErrors=new ConcurrentBag<string>();
        using var sampleStop=new CancellationTokenSource();Task? sampleTask=null;SimulationWorld? world=null;LocalInferenceProvider? provider=null;RuntimeBindingObservation[] observed=[];BackendModelObservation[] backend=[];
        int initialGround=0,initialSun=0,peakPermits=0,peakPending=0,peakTalkers=0,checkpoints=0,received=0,accepted=0;double nextSample=0,nextCheckpoint=300,lastTick=0,accumulator=0,permitWork=0,sampledSeconds=0,cooldownSeconds=0;bool complete=false;string? error=stage.SkipReason;
        var queued=new Dictionary<Guid,long>();string? temp=null;var guard=new V004StabilityGuard();
        bool settlement=request.Mode=="settlement";SettlementTotals? initialTimber=null;
        var offersSeen=new Dictionary<string,long>();var goalsAccepted=new Dictionary<string,long>();
        void CapturePeaks(){if(_scheduler!=null){peakPermits=Math.Max(peakPermits,_scheduler.PeakPermits);peakPending=Math.Max(peakPending,_scheduler.PeakPending);}}
        void Consume(bool afterWindow=false)
        {
            if(_scheduler==null||world==null)return;
            while(_scheduler.TryTake(out var result)&&result!=null)
            {
                double? reaction=queued.Remove(result.Context.RequestId,out long at)?Stopwatch.GetElapsedTime(at).TotalMilliseconds:null;
                bool applied=!afterWindow&&world.Apply(result);string outcome=afterWindow?"drained":world.CognitionDiagnostics.LastOrDefault()?.Outcome??"unknown";
                if(settlement&&!afterWindow&&result.Context.SettlementOffers is {} offers)
                {
                    foreach(var offer in offers)offersSeen[offer.Action]=offersSeen.GetValueOrDefault(offer.Action)+1;
                    if(applied&&result.Decision.Action.StartsWith("settle",StringComparison.Ordinal)&&int.TryParse(result.Decision.Action[6..],out int choice)&&choice>=0&&choice<offers.Count)
                        goalsAccepted[offers[choice].Action]=goalsAccepted.GetValueOrDefault(offers[choice].Action)+1;
                }
                metrics.Decision(result,applied,outcome,reaction,afterWindow);all.Decision(result,applied,outcome,reaction,afterWindow);if(!afterWindow){received++;if(applied)accepted++;}
            }
        }
        CognitionScheduler NewScheduler()=>new(provider!,minds.InferencePermits,Math.Max(1,stage.Ground+stage.Sun),setup.Profiles.Max(p=>p.RequestTimeoutSeconds)*(minds.Planning=="off"?4:6)+15);
        async Task Drain()
        {
            if(_scheduler==null)return;CapturePeaks();world!.CancelCognition();await _scheduler.DrainAsync(_runtime.DrainTimeout).ConfigureAwait(false);Consume(true);_scheduler=null;queued.Clear();
        }
        try
        {
            if(error==null)
            {
                provider=_runtime.Provider(setup.Profiles,a=>{metrics.Attempt(a);all.Attempt(a);},_cooldowns);await provider.ValidateAsync(token).ConfigureAwait(false);observed=provider.ObserveBindings();backend=provider.EffectiveBackend.ToArray();
                // A new stage changes the client limit, not the backend instance.
                // Preserve P3 failure/cancellation cooldown before sampling a new window.
                var cooldownWatch=Stopwatch.StartNew();
                try
                {
                    double remaining;
                    while((remaining=_cooldowns.Values.Select(c=>c.Remaining).DefaultIfEmpty().Max())>0)
                    {
                        progress?.Report(new("Admission cooldown",0,0,0,0,0,0,$"Waiting {remaining:F1}s before next sample; server cancellation is unverified."));
                        await Task.Delay(TimeSpan.FromSeconds(Math.Min(remaining,.25)),token).ConfigureAwait(false);
                    }
                }
                finally{cooldownSeconds=cooldownWatch.Elapsed.TotalSeconds;}
                foreach(var actual in observed.Where(o=>(o.RegistryId=="ground-default"?stage.Ground:stage.Sun)>0))
                    if(actual.ContextLength is int context&&context<setup.Profiles.Single(p=>p.RegistryId==actual.RegistryId).ContextLength)throw new ModelResponseException("ContextMismatch","stage","Observed context below exact requested setup; no stage inference dispatched.");
                world=CreateWorld(stage,request.Seed,settlement);if(settlement)initialTimber=world.TimberTotals();initialGround=world.Creatures.Count(f=>f.Species=="ground");initialSun=world.Creatures.Count(f=>f.Species=="sun");_scheduler=NewScheduler();
                timer.Start();if(!_runtime.Synthetic)sampleTask=CommunicationBenchmark.SampleGpuAsync(timer,gpu,gpuErrors,sampleStop.Token,1000);else gpuErrors.Add("Synthetic fixture; no GPU measurement.");
                while(timer.Elapsed.TotalSeconds<stage.Seconds)
                {
                    token.ThrowIfCancellationRequested();double now=timer.Elapsed.TotalSeconds,delta=Math.Max(0,now-lastTick);lastTick=now;permitWork+=_scheduler.ActivePermits*delta;sampledSeconds+=delta;
                    Consume();
                    if(metrics.HardCapacityFailure is {} capacity){error="Capacity failure: "+capacity;break;}
                    // Keep physical simulation running while inference is in flight.
                    // Presentation advances in real time, independent of acceleration.
                    accumulator+=Math.Min(delta,.25)*request.Acceleration;world.AdvanceConversationPresentation(Math.Min(delta,.25));
                    while(accumulator>=.05){world.Step(.05f,false);accumulator-=.05;}
                    // A real perceived event, not scripted dialogue/decisions. Used
                    // once per stage to give urgent/salient cognition an opportunity.
                    if(now>=8&&now-delta<8&&world.Creatures.FirstOrDefault(f=>!f.IsDead) is {} witness)world.PublishEvent("impact",witness.Position,null,.65f,"A stone landed nearby with a sudden noise.",Guid.Empty,true);
                    world.QueueDecisions(_scheduler);foreach(var f in world.Creatures)if(f.PendingRequest is {} id)queued.TryAdd(id,Stopwatch.GetTimestamp());CapturePeaks();peakTalkers=Math.Max(peakTalkers,world.ActiveTalkers);
                    if(now>=nextSample)
                    {
                        if(!_runtime.Synthetic&&memory.Count<8000)
                        {
                            var sample=LabMemory.Capture(now);memory.Add(sample);
                            if(guard.Observe(now,received,_scheduler.Pending+_scheduler.Active,sample.AvailablePhysicalMiB,sample.Game.PrivateBytes) is {} stop){error="Stopped: "+stop;break;}
                        }
                        nextSample=now+1;progress?.Report(new(stage.Name,now,world.Time,received,accepted,_scheduler.Pending,_scheduler.ActivePermits,$"{initialGround} Ground / {initialSun} Sun · {world.Creatures.Count(f=>!f.IsDead)} living"));
                    }
                    if(request.Mode=="soak"&&now>=nextCheckpoint)
                    {
                        await Drain().ConfigureAwait(false);token.ThrowIfCancellationRequested();Directory.CreateDirectory(scratch);temp??=Path.Combine(scratch,"lab-"+Guid.NewGuid().ToString("N")+".sqlite");
                        var snapshot=WorldSnapshots.Capture(world);SqliteWorldStore.Save(temp,snapshot);var restored=WorldSnapshots.Restore(SqliteWorldStore.Load(temp));if(restored.Time!=world.Time||!restored.Creatures.Select(f=>f.Id).SequenceEqual(world.Creatures.Select(f=>f.Id)))throw new InvalidDataException("Disposable checkpoint identity/time mismatch.");world=restored;checkpoints++;_scheduler=NewScheduler();nextCheckpoint=timer.Elapsed.TotalSeconds+300;lastTick=timer.Elapsed.TotalSeconds;accumulator=0;
                    }
                    if(world.Creatures.All(f=>f.IsDead)){error="No living actors remain; population sample ended early.";break;}
                    await Task.Delay(50,token).ConfigureAwait(false);
                }
                complete=error==null&&timer.Elapsed.TotalSeconds>=stage.Seconds;timer.Stop();
            }
        }
        catch(Exception ex){error=ModelPreflight.Category(ex,token)+": "+ModelPreflight.Bounded(ex.Message);complete=false;timer.Stop();}
        finally
        {
            sampleStop.Cancel();if(sampleTask!=null)try{await sampleTask.ConfigureAwait(false);}catch(Exception ex){gpuErrors.Add(ex.GetType().Name);}
            try{await Drain().ConfigureAwait(false);}catch(Exception ex){error=(error==null?"":error+" | ")+"Drain unresolved: "+ModelPreflight.Bounded(ex.Message);complete=false;}
            if(temp!=null)foreach(string path in new[]{temp,temp+"-wal",temp+"-shm"})try{File.Delete(path);}catch(IOException){}
        }
        var gpuRows=gpu.OrderBy(g=>g.ElapsedSeconds).ToArray();var warm=memory.Where(m=>m.WallSeconds>=30&&m.Game.PrivateBytes.HasValue).ToArray();long? growth=warm.Length>=2?warm[^1].Game.PrivateBytes!.Value-warm[0].Game.PrivateBytes!.Value:null;
        if(provider!=null){observed=provider.ObserveBindings();backend=provider.EffectiveBackend.ToArray();}
        string fingerprint=SetupFingerprint.Compute(setup.Profiles,minds,new{setup.DecisionIntervalSeconds,setup.MaxConversationParticipants,stage.Ground,stage.Sun,stage.Seconds,request.Acceleration,request.Seed,Kind="lab-v1",ResourceKeys=observed.Select(o=>o.ResourceKey).ToArray(),Gpu=gpuRows.Select(g=>new{g.Index,g.Name,g.TotalMemoryMiB}).Distinct().OrderBy(g=>g.Index).ToArray()},backend,pc);
        SettlementEvaluationReport? settlementReport=null;
        if(settlement)
        {
            var final=world?.TimberTotals();long? unexplained=initialTimber!=null&&final!=null?final.Accounted-initialTimber.Accounted-(final.Harvested-initialTimber.Harvested)+(final.WorkshopConsumed-initialTimber.WorkshopConsumed):null;
            var halls=world?.Buildings.Where(b=>b.Kind=="town_hall").ToArray()??[];
            settlementReport=new(offersSeen,goalsAccepted,initialTimber,final,unexplained,world?.ConstructionSites.ToArray()??[],halls.Sum(b=>b.SleepingSlots.Length),halls.Sum(b=>b.SleepingSlots.Count(id=>id!=null)),halls.Sum(b=>b.Stock.Where(kv=>ItemCatalog.IsFood(kv.Key)).Sum(kv=>kv.Value)),"Received captured offers only; no scripted decisions. Zero accepted goals is a valid negative result. Accounting covers timber not food creation by observer. No semantic or capacity certification.",world?.SettlementEventCounts,world?.RecentSettlementEvents.ToArray());
            if(unexplained is not null and not 0){error=(error==null?"":error+" | ")+"Unexplained timber conservation delta: "+unexplained;complete=false;}
        }
        return new(stage.Name,minds.Preset,stage.Ground,stage.Sun,initialGround,initialSun,world?.Creatures.Count(f=>!f.IsDead)??0,stage.Seconds,timer.Elapsed.TotalSeconds,world?.Time??0,request.Acceleration,minds.InferencePermits,peakPermits,peakPending,peakTalkers,sampledSeconds>0?permitWork/(sampledSeconds*minds.InferencePermits):null,provider?.PeakClientHttp??0,setup.Profiles.ToDictionary(p=>p.RegistryId,p=>provider?.PeakClientHttpFor(p.RegistryId)??0),setup.Profiles.Select(RequestedModelSettings.From).ToArray(),minds,setup.DecisionIntervalSeconds,setup.MaxConversationParticipants,observed,fingerprint,metrics.Snapshot(),memory.ToArray(),gpuRows,gpuErrors.Distinct().ToArray(),growth,checkpoints,error,complete,cooldownSeconds,settlementReport);
    }
    internal static LabRecommendation[] Recommendations(List<LabStageReport> stages,CapacityLabRequest request,bool incomplete)
    {
        return new[]{"fast","normal","slow"}.Select(name=>
        {
            var s=stages.LastOrDefault(x=>x.Name=="sustained candidate "+name);var m=s?.Metrics.FirstOrDefault(x=>x.Profile=="overall");
            if(incomplete||s==null||m==null||!s.Completed||s.WallSeconds<120||m.DecisionsReceived<100)return new LabRecommendation(name,false,"No complete sustained sample with at least 100 received decisions.",s?.Fingerprint,null);
            if(CapacityLabPolicy.CapacityFailure(s.Metrics) is {} capacity)return new LabRecommendation(name,false,"Confirmed capacity failure: "+capacity,s.Fingerprint,null);
            if(!CapacityLabPolicy.HasCompleteBindings(s))return new LabRecommendation(name,false,"Missing, incompatible or ambiguous backend evidence for represented profiles.",s.Fingerprint,null);
            bool cpuMemory=s.Memory.Any()&&s.Memory.All(x=>x.AvailablePhysicalMiB is >1024)&&s.PostWarmupPrivateDelta is {} growth&&growth<100*1024*1024;
            bool gpu=s.Gpu.Length>0&&s.Gpu.All(x=>x.UsedMemoryMiB is {} used&&x.TotalMemoryMiB is {} total&&total>0&&used/total<=.85);
            bool eligible=m.LogicalValid>=m.DecisionsReceived*.99&&m.Accepted>=m.DecisionsReceived*.95&&m.ValidHttp>=m.HttpAttempts*.99&&m.HttpAttempts>0&&m.Reaction.P95 is <=5000&&m.Logical.P95 is <=3000&&s.SampledPermitUtilization is <=.75&&s.PeakPending<request.Population&&s.FinalLiving==request.Population&&s.InitialGround==request.Ground&&s.InitialSun==request.Sun&&cpuMemory&&gpu&&s.Error==null;
            return new LabRecommendation(name,eligible,eligible?"Conditional tested candidate: observed client headroom and local memory thresholds met; semantic quality, runtime build, GPU placement and external load remain unverified. Rerun preflight on apply.":"Insufficient validity, latency, client headroom, survival or observed memory/backend evidence; inspect the retained sample. No safe preset claimed.",s.Fingerprint,eligible?s.Minds:null);
        }).ToArray();
    }
    private async Task CleanupCoreAsync()
    {
        if(_scheduler!=null){await _scheduler.DrainAsync(_runtime.DrainTimeout).ConfigureAwait(false);_scheduler=null;}
        if(_workload==null)return;
        using var cleanup=new CancellationTokenSource(TimeSpan.FromSeconds(45));await _runtime.Release(cleanup.Token).ConfigureAwait(false);if(_runtime.PendingCleanup())throw new IOException("Unresolved model lease ledger; retry cleanup or review preserved intent.");
        _workload.Dispose();_workload=null;
    }
    public async Task RetryCleanupAsync()
    {
        if(Interlocked.Exchange(ref _busy,1)!=0)throw new InvalidOperationException("Cancel and await the active Benchmark run before cleanup.");
        try{await CleanupCoreAsync().ConfigureAwait(false);}finally{Volatile.Write(ref _busy,0);}
    }
}
