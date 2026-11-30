using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Simulation;

// No sockets, owner paths, real models, host telemetry or personal worlds. The
// actual preflight, stage loop, scheduler, provider and lease manager run together.
internal static class P4LifecycleChecks
{
    private static LabModelMetrics Overall(LabStageReport stage)=>stage.Metrics.Single(m=>m.Profile=="overall");
    private static async Task MustFail(Func<Task> action,Action<bool,string> check,string label)
    {
        bool failed=false;try{await action();}catch(IOException){failed=true;}catch(InvalidOperationException){failed=true;}catch(TimeoutException){failed=true;}
        check(failed,label);
    }
    public static async Task RunAsync(Action<bool,string> check)
    {
        using(var f=new Fixture())
        {
            using var stop=new CancellationTokenSource();stop.Cancel();var r=await f.Run(new("quick",1,1),stop.Token);
            check(r.Canceled&&r.Preflight==null&&r.Stages.Length==0&&f.Acquisitions==0&&f.Releases==0&&f.Transport.Posts==0,"P4 lifecycle cancellation before readiness acquires nothing");f.AssertClean(check);
        }
        using(var f=new Fixture())
        {
            f.Control.BlockInventory=true;using var stop=new CancellationTokenSource();var task=f.Run(new("quick",1,1),stop.Token);
            await f.Control.InventoryEntered.Task.WaitAsync(TimeSpan.FromSeconds(10));stop.Cancel();var r=await task;
            check(r.Canceled&&r.Preflight is {Passed:false,Canceled:true}&&r.Stages.Length==0&&f.Releases==1&&f.Transport.Posts==0,"P4 lifecycle cancel during model readiness retains partial preflight and releases lock");f.AssertClean(check);
        }
        using(var f=new Fixture())
        {
            f.Transport.FailReadinessAfter=3;var r=await f.Run(new("extended",1,1),default);
            check(r.Preflight is {Passed:false,Probes.Length:4}&&r.Preflight.Probes.Take(3).All(p=>p.Passed)&&!r.Preflight.Probes[3].Passed&&r.Preflight.Probes[3].Error=="Http503"&&r.Stages.Length==0,"P4 lifecycle failed partial readiness retains passed and failed production probes and never enters a stage");
            check(f.Control.UnloadTargets.Count==1&&r.Cleanup.StartsWith("Verified"),"P4 partial readiness releases only the verified newly owned instance");f.AssertClean(check);
        }
        using(var f=new Fixture())
        {
            f.Control.AmbiguousSecond=true;var r=await f.Run(new("extended",1,1),default);
            check(r.Preflight is {Passed:false,Probes.Length:0}&&r.Stages.Length==0&&f.Transport.Posts==0&&f.Control.UnloadTargets.Count==1,"P4 first verified owned load is released when second exact resource is ambiguous; no inference or borrowed unload");f.AssertClean(check);
        }
        using(var f=new Fixture(contextLength:512))
        {
            var r=await f.Run(new("extended",1,1),default);
            var failed=r.Preflight!.Probes.Last();
            check(!r.Preflight.Passed&&r.Preflight.Error=="ContextBudget"&&r.Stages.Length==0&&failed.Attempts.Any(a=>a.Outcome=="ContextBudget"&&!a.Dispatched&&a.InputTokens==null&&a.OutputTokens==null&&a.ReasoningTokens==null)&&r.Preflight.Requested.All(p=>p.Thinking&&p.ContextLength==512&&p.ReasoningTokens==512),"P4 production strict-budget predispatch refusal retains unknown usage and prevents all stages without changing Thinking");f.AssertClean(check);
        }
        foreach(string category in new[]{"ContextExceeded","KvCapacity"})
        {
            using var f=new Fixture(seconds:4);f.Transport.CapacityFailure=category;var r=await f.Run(new("extended",1,1),default);
            var m=Overall(r.Stages.Single());
            check(r.Preflight?.Passed==true&&r.Stages.Length==1&&f.StageFactories==1&&r.Error?.Contains(category,StringComparison.Ordinal)==true&&!r.Stages[0].Completed&&r.Recommendations.All(x=>!x.Eligible),"P4 actual staged runner stops escalation on "+category);
            check(m.DecisionsReceived>=1&&m.DecisionOutcomes.GetValueOrDefault(category)>0&&m.AttemptOutcomes.GetValueOrDefault(category)>0&&m.LogicalValid<m.DecisionsReceived&&m.Examples.Any(x=>x.Error==category&&!x.Accepted),"P4 actual failed decision and dispatched attempt are retained: "+category);
            check(m.HttpAttempts>=2&&m.ValidHttp==1&&m.Input.KnownTokens==11&&m.Input.CoveredAttempts==1&&m.Input.DispatchedAttempts==m.HttpAttempts&&m.Input.Total==null&&m.Output.KnownTokens==3&&m.Output.CoveredAttempts==1&&m.Output.Total==null&&m.Reasoning.KnownTokens==0&&m.Reasoning.CoveredAttempts==1&&m.Reasoning.Total==null&&m.Visible.KnownTokens==3&&m.Visible.Total==null&&m.Cached.CoveredAttempts==0&&m.Cached.Total==null,"P4 live-path fixture token subtotals and exact missing coverage: "+category);
            string reportPath=Path.Combine(f.Root,"failed-stage.json");CapacityLabSession.WriteReport(reportPath,r);
            using(var doc=JsonDocument.Parse(File.ReadAllText(reportPath)))
            {
                var saved=doc.RootElement.GetProperty("stages")[0].GetProperty("metrics").EnumerateArray().Single(x=>x.GetProperty("profile").GetString()=="overall");
                check(saved.GetProperty("attemptOutcomes").GetProperty(category).GetInt64()>0&&saved.GetProperty("input").GetProperty("total").ValueKind==JsonValueKind.Null&&saved.GetProperty("input").GetProperty("coveredAttempts").GetInt64()==1&&saved.GetProperty("input").GetProperty("knownTokens").GetInt64()==11,"P4 serialized failed-stage report retains category and null/covered usage: "+category);
            }
            check(r.Stages[0].Requested.All(p=>p.Thinking&&p.ContextLength==4096&&p.ReasoningTokens==512)&&f.Setup.Profiles.All(p=>p.EnableThinking),"P4 hard failure leaves exact requested context and Thinking unchanged");f.AssertClean(check);
        }
        using(var f=new Fixture(seconds:3.5))
        {
            f.Transport.Hold="cooperative";using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(20));bool both=false;
            var r=await f.Run(new("extended",2,2),stop.Token,new InlineProgress<LabProgress>(p=>{if(p.Permits>0&&p.Pending>0){both=true;stop.Cancel();}}));
            var m=Overall(r.Stages.Single());
            check(both&&r.Canceled&&r.Stages[0].PeakPermits>0&&r.Stages[0].PeakPending>0&&m.DrainedAfterWindow>m.HttpAttempts&&m.DecisionOutcomes.GetValueOrDefault("after-window:Cancelled")==m.DrainedAfterWindow,"P4 cancellation drains both active and undispatched queued cognition without counting queued work as HTTP");f.AssertClean(check);
        }
        using(var f=new Fixture(seconds:3.5))
        {
            f.Transport.Hold="noncooperative";using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(20));var run=f.Run(new("extended",1,1),stop.Token);
            try
            {
                await f.Transport.StageEntered.Task.WaitAsync(TimeSpan.FromSeconds(10));stop.Cancel();var r=await run;
                check(r.Canceled&&f.Session.Undrained&&f.Session.CleanupPending&&r.Cleanup.StartsWith("UNRESOLVED")&&f.Releases==0&&f.Control.UnloadTargets.IsEmpty,"P4 failed drain retains scheduler and lock without attempting release");
                f.AssertLocked(check);await MustFail(()=>f.Session.RetryCleanupAsync(),check,"P4 retry while provider is still active fails closed");
                check(f.Releases==0&&f.Control.UnloadTargets.IsEmpty,"P4 repeated failed drain cannot authorize unload");
                await MustFail(()=>f.Session.RunAsync(f.Setup,new("quick",0,0),f.Root,null,default),check,"P4 unresolved session refuses a new workload");
            }
            finally{f.Transport.ReleaseHeld.TrySetResult();}
            // Return from the actual HTTP handler and scheduler before retrying cleanup.
            await f.Transport.StageReturned.Task.WaitAsync(TimeSpan.FromSeconds(10));await f.RetryAsync();f.AssertClean(check);
            check(f.Releases==1&&f.Control.UnloadTargets.Count==1,"P4 eventual drain allows one verified owned release and lock reuse");
        }
        using(var f=new Fixture())
        {
            f.Control.FailUnload=true;var r=await f.Run(new("quick",0,0),default);
            check(r.Preflight?.Passed==true&&r.Stages.Length==0&&!f.Session.Undrained&&f.Session.CleanupPending&&r.Cleanup.StartsWith("UNRESOLVED")&&f.Control.UnloadTargets.Count==1,"P4 failed release keeps ledger and exclusive workload lock even with no scheduler");f.AssertLocked(check);
            f.Control.FailUnload=false;await f.Session.RetryCleanupAsync();f.AssertClean(check);
            var again=await f.Run(new("quick",0,0),default);check(again.Preflight?.Passed==true&&again.Cleanup.StartsWith("Verified"),"P4 retry cleanup enables same session and lock reuse");f.AssertClean(check);
        }
        using(var f=new Fixture(seconds:2))
        {
            f.Transport.Hold="after-first";using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(20));bool sawCooldown=false;
            var r=await f.Run(new("quick",1,1),stop.Token,new InlineProgress<LabProgress>(p=>{if(p.Stage=="Admission cooldown"){sawCooldown=true;stop.Cancel();}}));
            check(sawCooldown&&f.StageFactories==2&&r.Stages.Length==2&&r.Stages[0].Completed&&Overall(r.Stages[0]).Accepted>=1&&Overall(r.Stages[0]).DrainedAfterWindow>=1&&Overall(r.Stages[1]).HttpAttempts==0&&r.Canceled,"P4 stage-boundary cancellation cooldown survives a new provider and blocks redispatch");f.AssertClean(check);
        }
        using(var f=new Fixture(seconds:2.5))
        {
            f.Control.UnknownSlots=true;var r=await f.Run(new("quick",1,1),default);
            check(r.Preflight?.Passed==true&&r.Stages.Length==3&&r.Stages.All(s=>s.Completed&&s.Observed.All(o=>o.BackendSlots==null)&&s.Memory.Length==0&&s.Gpu.Length==0)&&r.Recommendations.All(x=>!x.Eligible)&&r.Interpretation.StartsWith("SYNTHETIC"),"P4 missing actual backend slots and hardware observations remain unknown in the runner; no synthetic capacity recommendation");
            check(r.Overall.Single(m=>m.Profile=="overall").Input.Total is >0&&r.Overall.Single(m=>m.Profile=="overall").Cached.Total==null,"P4 full input coverage and unsupported cache metrics stay distinct");f.AssertClean(check);
        }
    }

    private sealed class Fixture:IDisposable
    {
        internal readonly string Root=Path.Combine(Path.GetTempPath(),"fronglet-p4-life-"+Guid.NewGuid().ToString("N"));
        internal readonly FakeControl Control=new();internal readonly FakeTransport Transport;private readonly HttpClient _http;private readonly ModelLeaseManager _leases;
        internal readonly CapacityLabSession Session;internal readonly NamedModelSetup Setup;internal int Acquisitions,Releases,StageFactories;
        internal Fixture(double seconds=2.5,int contextLength=4096)
        {
            Directory.CreateDirectory(Root);_leases=new(Control,Path.Combine(Root,"leases"));Transport=new(Control);_http=new(Transport){Timeout=Timeout.InfiniteTimeSpan};
            ModelProfile ground=new(){RegistryId="ground-default",ApiModelId="small",ContextLength=contextLength,BackendParallelPredictions=2,ConcurrencyLimit=1,EnableThinking=true,ReasoningTokenBudget=512,RequestTimeoutSeconds=5};
            Setup=NamedModelSetup.From("Synthetic P4 lifecycle",[ground,ground with{RegistryId="sun-default",ApiModelId="larger"}],new WorldSettings());
            LocalInferenceProvider Provider(ModelProfile[] profiles,Action<PromptAttempt>? trace,Dictionary<string,ModelAdmissionCooldown>? cooldown=null)=>new(profiles,_http,_leases.BindingFor,cooldown,id=>_leases.OwnedModelIds.Contains(id)){RequireFullAllowance=true,EvaluationTrace=trace};
            Session=new(new CapacityLabRuntime{
                Acquire=()=>{Acquisitions++;return BackendWorkloadLock.AcquireAt(Root);},
                Preflight=async (setup,p,t)=>{Transport.InStage=false;return await ModelPreflight.RunCoreAsync(setup,p,t,(profiles,trace)=>Provider(profiles,trace),async (profiles,token,progress)=>{await _leases.EnsureLoadedAsync(profiles,token,progress);},synthetic:true);},
                Provider=(profiles,trace,cooldown)=>{StageFactories++;Transport.InStage=true;return Provider(profiles,trace,cooldown);},
                Release=async t=>{Releases++;await _leases.ReleaseOwnedAsync(t);},PendingCleanup=()=>_leases.HasPendingCleanup,
                FixtureStageSeconds=seconds,DrainTimeout=TimeSpan.FromMilliseconds(500)
            });
        }
        internal Task<CapacityLabReport> Run(CapacityLabRequest request,CancellationToken token,IProgress<LabProgress>? progress=null)=>Session.RunAsync(Setup,request with{PrivateExamples=true},Root,progress,token);
        internal async Task RetryAsync(){using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(10));while(true){try{await Session.RetryCleanupAsync();return;}catch(TimeoutException){await Task.Delay(20,stop.Token);}}}
        internal void AssertLocked(Action<bool,string> check){bool held=false;try{using var file=BackendWorkloadLock.AcquireAt(Root);}catch(IOException){held=true;}check(held,"P4 unresolved cleanup retains exclusive private workload lock");}
        internal void AssertClean(Action<bool,string> check)
        {
            check(!Session.CleanupPending&&!Session.Undrained&&!_leases.HasPendingCleanup,"P4 no scheduler or owned lease remains after successful cleanup");
            using var file=BackendWorkloadLock.AcquireAt(Root);check(file.CanWrite,"P4 private workload lock reusable");
            check(Control.Current().SequenceEqual(Control.Borrowed())&&Control.UnloadTargets.All(id=>id.StartsWith("fronglet-owned-",StringComparison.Ordinal)),"P4 exact borrowed/owner inventory preserved; no borrowed unload target");
        }
        public void Dispose(){Transport.ReleaseHeld.TrySetResult();_http.Dispose();_leases.Dispose();if(!Session.CleanupPending)Directory.Delete(Root,true);}
    }
    private sealed class FakeControl:IModelControl
    {
        private readonly object _gate=new();private readonly List<ModelInstanceEvidence> _owned=[];
        internal bool BlockInventory,FailUnload,UnknownSlots,AmbiguousSecond;
        internal readonly TaskCompletionSource InventoryEntered=new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal readonly ConcurrentQueue<string> UnloadTargets=new();
        internal ModelInstanceEvidence[] Borrowed()=>AmbiguousSecond?
            [new("borrowed-larger-a","larger",4096,2),new("borrowed-larger-b","larger",4096,2),new("owner-4b","unrelated-owner-resource",16128,4)]:
            [new("borrowed-small","small",4096,UnknownSlots?null:2),new("owner-4b","unrelated-owner-resource",16128,4)];
        internal ModelInstanceEvidence[] Current(){lock(_gate)return [..Borrowed(),.._owned];}
        public async Task<IReadOnlyList<ModelInstanceEvidence>> InventoryAsync(CancellationToken token)
        {
            if(BlockInventory){InventoryEntered.TrySetResult();try{await Task.Delay(Timeout.Infinite,token);}finally{BlockInventory=false;}}
            token.ThrowIfCancellationRequested();return Current();
        }
        public Task LoadAsync(ModelProfile profile,string identifier,CancellationToken token,IProgress<string>? output=null)
        {token.ThrowIfCancellationRequested();lock(_gate)_owned.Add(new(identifier,profile.ApiModelId,profile.ContextLength,UnknownSlots?null:profile.RequestedBackendParallel));return Task.CompletedTask;}
        public Task UnloadAsync(string identifier,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();UnloadTargets.Enqueue(identifier);if(FailUnload)throw new IOException("Synthetic unload failure");
            lock(_gate){if(_owned.RemoveAll(x=>x.InstanceId==identifier)!=1)throw new InvalidOperationException("Fixture attempted non-owned unload");}return Task.CompletedTask;
        }
    }
    private sealed class FakeTransport(FakeControl control):HttpMessageHandler
    {
        internal volatile bool InStage;internal string? CapacityFailure,Hold;internal int FailReadinessAfter=int.MaxValue,Posts,StagePosts,ReadinessPosts;
        internal readonly TaskCompletionSource StageEntered=new(TaskCreationOptions.RunContinuationsAsynchronously),StageReturned=new(TaskCreationOptions.RunContinuationsAsynchronously),ReleaseHeld=new(TaskCreationOptions.RunContinuationsAsynchronously);
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            if(request.Method==HttpMethod.Get)
            {
                var inventory=control.Current();string json=request.RequestUri!.AbsolutePath=="/api/v1/models"?JsonSerializer.Serialize(new{models=inventory.GroupBy(i=>i.ModelKey).Select(g=>new{key=g.Key,loaded_instances=g.Select(i=>new{id=i.InstanceId,config=new{context_length=i.ContextLength,parallel=i.ParallelPredictions}})})}):JsonSerializer.Serialize(new{data=inventory.Select(i=>new{id=i.InstanceId})});return Reply(json);
            }
            Interlocked.Increment(ref Posts);bool stage=InStage;int n=stage?Interlocked.Increment(ref StagePosts):Interlocked.Increment(ref ReadinessPosts);
            using var body=JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));var root=body.RootElement;string model=root.GetProperty("model").GetString()!;
            if(!control.Current().Any(i=>i.InstanceId==model)||model=="owner-4b")throw new InvalidOperationException("Unexpected dispatch target");
            if(!stage&&n>FailReadinessAfter)return Reply("{\"error\":\"Synthetic unavailable\"}",HttpStatusCode.ServiceUnavailable);
            if(stage)
            {
                StageEntered.TrySetResult();
                if(Hold is "cooperative" or "noncooperative"||Hold=="after-first"&&n>1)
                {
                    try{if(Hold=="noncooperative")await ReleaseHeld.Task;else await Task.Delay(Timeout.Infinite,token);}finally{StageReturned.TrySetResult();}
                }
                if(CapacityFailure!=null&&n>1)return Reply(CapacityFailure=="KvCapacity"?"{\"error\":\"KV allocation failed\"}":"{\"error\":\"context exceeded\"}",HttpStatusCode.BadRequest);
            }
            string schema=root.GetProperty("response_format").GetProperty("json_schema").GetProperty("name").GetString()!;
            string visible=schema=="frong_speech"?"{\"speech\":\"I enjoy walking with friends.\",\"leave\":false,\"to\":\"all\"}":"{\"action\":\"wait\"}";
            return Reply(JsonSerializer.Serialize(new{model,choices=new[]{new{finish_reason="stop",message=new{content=visible}}},usage=new{prompt_tokens=11,completion_tokens=3,completion_tokens_details=new{reasoning_tokens=0}}}));
        }
        private static HttpResponseMessage Reply(string payload,HttpStatusCode status=HttpStatusCode.OK)=>new(status){Content=new StringContent(payload,System.Text.Encoding.UTF8,"application/json")};
    }
}
