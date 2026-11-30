using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using Fronglet.Inference;

internal static class BackendStabilityChecks
{
    private static DecisionContext Context(string profile="ground-default",bool meditation=false)=>new(Guid.NewGuid(),Guid.NewGuid(),0,30,90,default,null,default,ModelProfile:profile,MeditationMode:meditation);
    private static async Task Until(Func<bool> predicate,int milliseconds=3000)
    {
        using var stop=new CancellationTokenSource(milliseconds);
        while(!predicate())await Task.Delay(10,stop.Token);
    }
    private static async Task<DecisionResult[]> Results(CognitionScheduler scheduler,int count,int milliseconds=4000)
    {
        var results=new List<DecisionResult>();await Until(()=>{while(scheduler.TryTake(out var result))results.Add(result!);return results.Count>=count;},milliseconds);return results.ToArray();
    }
    public static async Task RunAsync(Action<bool,string> check)
    {
        var held=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var provider=new FixtureProvider(async(c,t)=>{if(c.ModelProfile=="ground-default")await held.Task.WaitAsync(t);return new("wait",c.Position,"fixture");});
        await using(var scheduler=new CognitionScheduler(provider,2,8,5))
        {
            var first=Context();var second=Context();var ready=Context("sun-default");
            check(scheduler.TryEnqueue(first),"first model admitted");await Until(()=>provider.Entered.Contains(first.RequestId));
            check(scheduler.TryEnqueue(second)&&scheduler.TryEnqueue(ready),"mixed models enter bounded backlog");
            var result=(await Results(scheduler,1)).Single();
            check(result.Context.RequestId==ready.RequestId&&result.Error==null&&!provider.Entered.Contains(second.RequestId)&&scheduler.ActivePermits==1,"saturated model A does not reserve a global permit or block ready model B");
            check(!scheduler.TryEnqueue(first with{RequestId=Guid.NewGuid()}),"duplicate creature work is refused even when the queue has room");
            held.SetResult();var rest=await Results(scheduler,2);
            check(rest.Select(r=>r.Context.RequestId).ToHashSet().SetEquals(new[]{first.RequestId,second.RequestId})&&rest.All(r=>r.Error==null)&&rest.Single(r=>r.Context.RequestId==second.RequestId).Timing?.ModelWaitMilliseconds>0&&scheduler.ActivePermits==0,"model wait is tracked, both admitted decisions return exactly once, and all permits release");
        }
        var shared=new FixtureProvider(async(c,t)=>{await Task.Delay(40,t);return new("wait",c.Position,"fixture");},shared:true);
        await using(var scheduler=new CognitionScheduler(shared,4,8,3))
        {
            foreach(var c in new[]{Context(),Context("sun-default"),Context(),Context("sun-default")})scheduler.TryEnqueue(c);
            check((await Results(scheduler,4)).All(r=>r.Error==null)&&shared.Peak==1,"two profile names bound to one resource share its model admission limit");
        }
        var medHeld=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var medProvider=new FixtureProvider(async(c,t)=>{if(c.MeditationMode)await medHeld.Task.WaitAsync(t);return new("wait",c.Position,"fixture");});
        await using(var scheduler=new CognitionScheduler(medProvider,2,4,4))
        {
            var meditation=Context(meditation:true);var ordinary=Context("sun-default");scheduler.TryEnqueue(meditation);await Until(()=>medProvider.Entered.Contains(meditation.RequestId));scheduler.TryEnqueue(ordinary);
            check(scheduler.ActivePermits==2&&scheduler.Active==1&&!medProvider.Entered.Contains(ordinary.RequestId),"meditation reserves exactly two permits and one model slot");
            medHeld.SetResult();check((await Results(scheduler,2)).All(r=>r.Error==null)&&scheduler.ActivePermits==0,"weighted completion releases both permits for ordinary work");
        }
        var never=new FixtureProvider(async(c,t)=>{await Task.Delay(Timeout.Infinite,t);return new("wait",c.Position,"fixture");});
        await using(var scheduler=new CognitionScheduler(never,2,4,2,1))
        {
            var active=Context();var waiting=Context();scheduler.TryEnqueue(active);await Until(()=>never.Entered.Contains(active.RequestId));scheduler.TryEnqueue(waiting);
            var expired=(await Results(scheduler,1,2500)).Single();
            check(expired.Context.RequestId==waiting.RequestId&&expired.Error=="QueueExpired"&&expired.Timing?.ProviderMilliseconds==null&&!never.Entered.Contains(waiting.RequestId),"queue-age expiry is distinct from active generation timeout and dispatches no HTTP work");
            var timed=(await Results(scheduler,1,3500)).Single();check(timed.Context.RequestId==active.RequestId&&timed.Error=="Timeout"&&timed.Timing?.ProviderMilliseconds>=1000&&scheduler.ActivePermits==0,"active deadline starts after admission, cancels and frees the held reservation");
        }
        var delayed=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ignoring=new FixtureProvider(async(c,t)=>{await delayed.Task;return new("wait",c.Position,"late");});
        await using(var scheduler=new CognitionScheduler(ignoring,1,2,1,5))
        {
            var a=Context();var b=Context("sun-default");scheduler.TryEnqueue(a);await Until(()=>ignoring.Entered.Contains(a.RequestId));scheduler.TryEnqueue(b);await Task.Delay(1200);
            check(scheduler.ActivePermits==1&&!ignoring.Entered.Contains(b.RequestId)&&!scheduler.TryTake(out _),"noncooperative timed-out provider retains its permit until the task actually returns");
            scheduler.CancelObsolete(new HashSet<Guid>());delayed.SetResult();var results=await Results(scheduler,2);
            check(results.All(r=>r.Error=="Cancelled")&&scheduler.ActivePermits==0&&results.Select(r=>r.Context.RequestId).Distinct().Count()==2,"queued and active obsolete work cancels without duplicate results or leaked reservations");
        }
        var failureProvider=new FixtureProvider((c,t)=>throw new ModelResponseException("ConnectionFailed","fixture","simulated failure"));
        await using(var scheduler=new CognitionScheduler(failureProvider,2,2,2))
        {
            scheduler.TryEnqueue(Context());scheduler.TryEnqueue(Context("sun-default"));var results=await Results(scheduler,2);
            check(results.All(r=>r.Error=="ConnectionFailed")&&scheduler.ActivePermits==0&&scheduler.Pending==0,"provider failure returns categorized results and releases every reservation");
        }
        // Actual provider admission and transport identity, using a local fake HTTP handler only.
        var ground=new ModelProfile{RegistryId="ground-default",ApiModelId="resource",Endpoint="http://127.0.0.1:1244/v1",ConcurrencyLimit=1};
        var sun=ground with{RegistryId="sun-default",ConcurrencyLimit=4};
        var binding=new RuntimeModelBinding(ground.Endpoint,ground.ApiModelId,"fixture-alias",true);
        using var handler=new AliasTransport();using var http=new HttpClient(handler);
        var live=new LocalInferenceProvider([ground,sun],http,_=>binding);
        using(var reservation=live.TryReserveModel(Context()))
            check(reservation!=null&&!live.ModelAvailable(Context("sun-default"))&&live.TryReserveModel(Context("sun-default"))==null,"actual LocalInferenceProvider shares the conservative client limit across bound profiles");
        var decision=await live.DecideAsync(Context(),default);
        check(decision.Action=="wait"&&handler.Posts==1&&handler.RequestedModel==binding.InstanceId&&live.EffectiveBackend.All(b=>b.ApiModelId==ground.ApiModelId)&&live.LastRequestBudget?.ContextObserved==true,"provider dispatches verified runtime alias, retains saved resource key and records actual context");
        handler.Present=false;bool missing=false;try{await live.DecideAsync(Context(),default);}catch(ModelResponseException e){missing=e.Category=="MissingInstance";}
        check(missing&&handler.Posts==1,"stale managed alias prevents any POST or fallback JIT load");
        handler.Present=true;handler.ReturnedModel="wrong";var mismatched=new LocalInferenceProvider([ground,sun],http,_=>binding);bool mismatch=false;
        try{await mismatched.DecideAsync(Context(),default);}catch(ModelResponseException e){mismatch=e.Category=="ModelMismatch";}
        check(mismatch&&handler.Posts==2&&mismatched.Retries==0,"wrong returned runtime identity is rejected without substitution or retry");
        var old=JsonSerializer.Deserialize<ModelProfile>(JsonSerializer.Serialize(ground with{BackendParallelPredictions=null}))!;
        var normalized=ModelConfigurationStore.NormalizeAndValidate([old,sun]);
        check(normalized[0].RequestedBackendParallel==1&&(normalized[0] with{ConcurrencyLimit=8}).RequestedBackendParallel==1&&!JsonSerializer.Serialize(normalized).Contains(binding.InstanceId),"legacy profile migration preserves old requested load slots independently and never serializes runtime alias");
    }
    private sealed class FixtureProvider(Func<DecisionContext,CancellationToken,Task<Decision>> decide,bool shared=false):IInferenceProvider,IModelAdmission
    {
        private readonly ModelAdmissionGate _a=new(1),_b=new(1);private int _active,_peak;
        public ConcurrentBag<Guid> Entered {get;}=new();public int Peak=>Volatile.Read(ref _peak);
        public string Label=>"controlled test provider";
        private ModelAdmissionGate Gate(DecisionContext c)=>shared||c.ModelProfile=="ground-default"?_a:_b;
        public bool ModelAvailable(DecisionContext c)=>Gate(c).Available;
        public IDisposable? TryReserveModel(DecisionContext c)=>Gate(c).TryReserve();
        public Task<Decision> DecideAsync(DecisionContext c,CancellationToken t)=>throw new InvalidOperationException("Scheduler must use reserved dispatch.");
        public async Task<Decision> DecideReservedAsync(DecisionContext c,CancellationToken t)
        {
            int active=Interlocked.Increment(ref _active),previous;do{previous=Volatile.Read(ref _peak);if(previous>=active)break;}while(Interlocked.CompareExchange(ref _peak,active,previous)!=previous);
            Entered.Add(c.RequestId);try{return await decide(c,t);}finally{Interlocked.Decrement(ref _active);}
        }
    }
    private sealed class AliasTransport:HttpMessageHandler
    {
        public bool Present=true;public int Posts;public string? RequestedModel;public string ReturnedModel="fixture-alias";
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            string payload;
            if(request.Method==HttpMethod.Get)
                payload=Present?"{\"models\":[{\"key\":\"resource\",\"loaded_instances\":[{\"id\":\"fixture-alias\",\"config\":{\"context_length\":4096,\"parallel\":1}}]}]}":"{\"models\":[]}";
            else
            {
                Posts++;using var body=JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));RequestedModel=body.RootElement.GetProperty("model").GetString();
                payload=JsonSerializer.Serialize(new{model=ReturnedModel,choices=new[]{new{finish_reason="stop",message=new{content="{\"action\":\"wait\"}"}}}});
            }
            return new(HttpStatusCode.OK){Content=new StringContent(payload)};
        }
    }
}
