using System.Net;
using System.Text;
using System.Text.Json;
using Fronglet.Inference;

internal static class V004ProviderChecks
{
    static DecisionContext C(string key="ground-default")=>new(Guid.NewGuid(),Guid.NewGuid(),0,30,95,default,null,default,ModelProfile:key);
    static ModelProfile[] Profiles(int seconds=2)=>new[]{"ground-default","sun-default"}.Select(id=>new ModelProfile{
        RegistryId=id,ApiModelId="fixture-shared",Endpoint="http://127.0.0.1:19099/v1",ConcurrencyLimit=1,
        RequestTimeoutSeconds=seconds,ContextLength=8192,MaxOutputTokens=80}).ToArray();
    static HttpResponseMessage Reply(string visible="{\"action\":\"wait\"}", int? total=null, int? hidden=null)=>
        new(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(new{model="fixture-shared",choices=new[]{
            new{finish_reason="stop",message=new{content=visible}}},usage=new{prompt_tokens=11,completion_tokens=total,completion_tokens_details=new{reasoning_tokens=hidden}}}),Encoding.UTF8,"application/json")};
    sealed class Wire(Func<HttpRequestMessage,CancellationToken,Task<HttpResponseMessage>> send):HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken token){Interlocked.Increment(ref Calls);return send(req,token);}
    }
    static async Task<string?> Failure(Task task)
    {
        try{await task;return null;}catch(ModelResponseException ex){return ex.Category;}catch(OperationCanceledException){return "Cancelled";}
    }
    static async Task Until(Func<bool> done)
    {using var stop=new CancellationTokenSource(3000);while(!done())await Task.Delay(5,stop.Token);}
    public static async Task RunAsync(Action<bool,string> check)
    {
        var original=Profiles()[0];const string guid="0123456789abcdef0123456789abcdef";
        foreach(string hex in new[]{guid,guid.ToUpperInvariant()})
        {
            bool refused=false;try{(original with{ApiModelId="fronglet-session-"+hex}).Validate();}catch(InvalidDataException){refused=true;}
            check(refused,"portable profile refuses an exact private direct-session GUID alias");
        }
        foreach(string id in new[]{"fronglet-session-release","fronglet-session-"+guid+"0","fronglet-session-"+guid[..31]+"z","org/fronglet-session-"+guid})
        {
            (original with{ApiModelId=id}).Validate();check(true,"ordinary logical ID outside the reserved alias grammar remains valid");
        }
        using(var permits=new InferencePermits(1))
        {
            foreach(int weight in new[]{0,2})
            {
                bool refused=false;
                try{using var lease=await permits.AcquireAsync(weight,default);}catch(ArgumentOutOfRangeException){refused=true;}
                check(refused&&permits.InUse==0,"invalid weighted reservation "+weight+" cannot silently consume one permit");
            }
        }
        using(var wire=new Wire((_,_)=>Task.FromResult(Reply())))
        using(var http=new HttpClient(wire))
        {
            var p=new LocalInferenceProvider(Profiles(),http);
            using(var reservation=p.TryReserveModel(C()))
            using(var cancelled=new CancellationTokenSource())
            {
                check(reservation!=null&&p.ModelWaitReason(C("sun-default"))=="saturated","both profile IDs observe one saturated binding");
                var waiting=Enumerable.Range(0,ModelAdmissionGate.MaxWaiters).Select(i=>p.DecideAsync(C(i%2==0?"ground-default":"sun-default"),cancelled.Token)).ToArray();
                check(await Failure(p.DecideAsync(C(),default))=="QueueFull"&&wire.Calls==0,"65th direct waiter fails before HTTP, independent of profile alias");
                cancelled.Cancel();var outcomes=await Task.WhenAll(waiting.Select(Failure));
                check(outcomes.All(o=>o=="Cancelled")&&!p.ModelAvailable(C())&&wire.Calls==0,"waiters cancel without spending a generation or losing the held slot");
            }
            check(p.ModelAvailable(C())&&p.ModelWaitReason(C())==null,"pre-admission cancellation does not cool the binding");
            using(var cancelled=new CancellationTokenSource())
            using(var reservation=p.TryReserveModel(C()))
            {
                cancelled.Cancel();
                check(await Failure(p.DecideReservedAsync(C(),cancelled.Token))=="Cancelled","cancellation after reservation but before dispatch is classified");
            }
            check(p.ModelAvailable(C())&&p.HttpRequests==0,"pre-dispatch cancellation while reserved does not poison the next request");
            var good=await p.DecideAsync(C(),default);check(good.Action=="wait"&&p.HttpRequests==1,"capacity immediately recovers after all cancelled direct waiters");

            await using var q=new CognitionScheduler(p,2,4,3);
            check(!q.TryEnqueue(C("not-bound"))&&await Failure(p.DecideAsync(C("not-bound"),default))=="UnknownProfile","unknown model IDs cannot kill the dispatcher or get substituted");
            var one=C();var two=C("sun-default");check(q.TryEnqueue(one)&&q.TryEnqueue(two),"valid profiles still enqueue");
            await Until(()=>p.Completed==3&&q.Pending==0&&q.Active==0);
            q.CancelObsolete(new HashSet<Guid>{two.RequestId});var outRows=new List<DecisionResult>();
            while(q.TryTake(out var item))outRows.Add(item!);
            check(outRows.Count==2&&outRows.Single(i=>i.Context.RequestId==one.RequestId).Error=="Cancelled"&&
                outRows.Single(i=>i.Context.RequestId==two.RequestId).Error==null,"completed but not-yet-consumed stale decision cannot be delivered as success");
            check(q.TryEnqueue(one with{RequestId=Guid.NewGuid()}),"stale actor/ID reservations release when terminal result is consumed");
        }
        using(var wire=new Wire((_,_)=>Task.FromResult(Reply("not JSON"))))
        using(var http=new HttpClient(wire))
        using(var stop=new CancellationTokenSource())
        {
            var p=new LocalInferenceProvider(Profiles(),http);var task=p.DecideAsync(C(),stop.Token);
            await Until(()=>p.ResponseFailures.ContainsKey("InvalidJson"));stop.Cancel();
            check(await Failure(task)=="Cancelled"&&p.HttpRequests==1&&p.Retries==0&&wire.Calls==1&&p.ModelAvailable(C()),"cancelled repair delay is not a dispatched retry or a busy native slot");
        }
        using(var wire=new Wire(async(_,_)=>{await Task.Delay(1150);return Reply();}))
        using(var http=new HttpClient(wire))
        {
            var p=new LocalInferenceProvider(Profiles(1),http);
            check(await Failure(p.DecideAsync(C(),default))=="Timeout"&&wire.Calls==1&&p.Completed==0&&p.Retries==0,"late transport success past active deadline is refused and not retried");
            check(!p.ModelAvailable(C("sun-default"))&&p.ModelWaitReason(C())=="cooldown","after-dispatch timeout backs off the exact shared instance, not a claimed native release");
        }
        foreach(var (body,status,expected) in new[]{
            ("",200,"InvalidEnvelope"),("not-json",200,"InvalidEnvelope"),("{}",200,"InvalidResponse"),
            ("{\"error\":{\"message\":\"KV cache allocation failed private-fixture\"}}",503,"KvCapacity"),
            ("{\"error\":\"Context size exceeded private-fixture\"}",400,"ContextExceeded"),
            ("{\"error\":\"reasoning_effort not supported private-fixture\"}",400,"UnsupportedSetting"),
            ("{\"error\":\"private-fixture\"}",500,"Http500")})
        {
            using var wire=new Wire((_,_)=>Task.FromResult(new HttpResponseMessage((HttpStatusCode)status){Content=new StringContent(body)}));
            using var http=new HttpClient(wire);var p=new LocalInferenceProvider(Profiles(),http);
            check(await Failure(p.DecideAsync(C(),default))==expected&&p.HttpRequests==1&&p.Retries==0&&p.Completed==0&&
                !p.LastFailure!.Message.Contains("private-fixture"),"no retry, substitution or unredacted server text for "+expected+" HTTP "+status);
        }
        using(var wire=new Wire((_,_)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){
            Content=new StringContent(JsonSerializer.Serialize(new{model="fixture-shared",choices=new[]{new{finish_reason="stop",
                message=new{content=" ",reasoning_content="private-fixture"}}}}))})))
        using(var http=new HttpClient(wire))
        {
            var p=new LocalInferenceProvider(Profiles(),http);
            check(await Failure(p.DecideAsync(C(),default))=="NoVisibleContent"&&wire.Calls==1&&p.Retries==0&&!p.LastFailure!.Message.Contains("private-fixture"),"empty visible answer cannot be inferred from hidden reasoning or repaired by repeated generation");
        }
        using(var wire=new Wire((_,_)=>throw new Fronglet.Inference.Backends.DirectBindingUnavailableException("fixture quarantined")))
        using(var http=new HttpClient(wire))
        {
            var p=new LocalInferenceProvider(Profiles(),http);
            check(await Failure(p.DecideAsync(C(),default))=="BindingUnavailable"&&wire.Calls==1&&p.Retries==0&&p.ModelWaitReason(C())=="cooldown","quarantined direct instance does not spin, retry or substitute another model");
        }
        using(var wire=new Wire((_,_)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){
            Content=new StringContent(JsonSerializer.Serialize(new{model="fixture-shared",choices=new[]{new{finish_reason="private-fixture-not-a-tag",message=new{content="{}"}}}}))})))
        using(var http=new HttpClient(wire))
        {
            string? observed=null;var p=new LocalInferenceProvider(Profiles(),http){EvaluationTrace=e=>observed=e.FinishReason};
            check(await Failure(p.DecideAsync(C(),default))=="InvalidResponse"&&observed=="unknown"&&
                !p.LastFailure!.Message.Contains("private-fixture")&&p.Retries==0,"arbitrary finish_reason strings cannot escape into diagnostics or trigger repairs");
        }
        foreach(bool chunked in new[]{false,true})
        {
            using var wire=new Wire((_,_)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){
                Content=chunked?new StreamContent(new UnknownSize(LocalInferenceProvider.CompletionPayloadLimit+32768)):
                    new ByteArrayContent(new byte[LocalInferenceProvider.CompletionPayloadLimit+1])}));
            using var http=new HttpClient(wire);var p=new LocalInferenceProvider(Profiles(),http);
            check(await Failure(p.DecideAsync(C(),default))=="ResponseTooLarge"&&wire.Calls==1&&p.TotalOutputTokens==null,
                (chunked?"streamed":"declared")+" over-limit envelope refused without a recovery generation");
        }
        using(var wire=new Wire((_,_)=>throw new IOException("private-fixture")))
        using(var http=new HttpClient(wire))
        {
            var p=new LocalInferenceProvider(Profiles(),http);
            check(await Failure(p.DecideAsync(C(),default))=="ConnectionFailed"&&p.Retries==0&&!p.LastFailure!.Message.Contains("private-fixture"),
                "mid-response disconnect is bounded and reported without private server text");
        }
        foreach(var (total,hidden,expected) in new (int?,int?,string?)[]{(123,42,"VisibleTokenBudget"),(122,42,null),(null,null,null)})
        {
            using var wire=new Wire((_,_)=>Task.FromResult(Reply("{\"speech\":\"Hello there. I found berries. Would you like some? Come see.\",\"to\":\"all\",\"leave\":false}",total,hidden)));
            using var http=new HttpClient(wire);var p=new LocalInferenceProvider(Profiles().Select(x=>x with{EnableThinking=true,ReasoningTokenBudget=128}),http);
            var context=C() with{ConversationMode=true,Nearby=new(Guid.NewGuid(),"Neighbor","sun"),SpeechCharacterLimit=1440};
            check(await Failure(p.DecideAsync(context,default))==expected&&p.Retries==0&&wire.Calls==1&&p.LastRequestBudget is{VisibleTokenAllowance:80,ReasoningTokenAllowance:128},
                expected!=null?"known excess non-reasoning output rejected at the lower configured allowance":
                total==null?"missing usage stays unknown; four sentences and valid visible JSON accepted":"within-budget four-sentence answer accepted without rewriting Thinking");
        }

        using(var wire=new Wire((_,_)=>Task.FromResult(Reply(total:2,hidden:9))))
        using(var http=new HttpClient(wire))
        {
            PromptAttempt? trace=null;var p=new LocalInferenceProvider(Profiles(),http){EvaluationTrace=row=>trace=row};
            var reply=await p.DecideAsync(C(),default);
            check(reply.Action=="wait"&&p.Completed==1&&p.Retries==0&&wire.Calls==1&&p.InputTokens==11&&p.TotalOutputTokens==2,
                "contradictory usage does not discard an otherwise valid decision or its known combined tokens");
            check(p.ReasoningTokens==null&&p.VisibleOutputTokens==null&&trace is {InputTokens:11,OutputTokens:2,ReasoningTokens:null,CachedInputTokens:null,Outcome:"validated"},
                "contradictory subcount is unknown in public and measurement counters; absent cache usage remains unknown");
            check(p.WarningReasons.GetValueOrDefault("InconsistentReasoningUsage")==1&&!p.WarningReasons.ContainsKey("BackendReasoningWhileDisabled"),
                "contradictory usage is an accounting warning, not evidence that Thinking ran");
        }
        foreach(var (output,reasoning) in new[]{(5,0),(5,5),(5,3)})
        {
            using var wire=new Wire((_,_)=>Task.FromResult(Reply(total:output,hidden:reasoning)));
            using var http=new HttpClient(wire);PromptAttempt? trace=null;
            var p=new LocalInferenceProvider(Profiles().Select(p=>p with {EnableThinking=true,ReasoningTokenBudget=32}),http){EvaluationTrace=row=>trace=row};
            await p.DecideAsync(C(),default);
            check(p.TotalOutputTokens==output&&p.ReasoningTokens==reasoning&&p.VisibleOutputTokens==output-reasoning&&trace?.ReasoningTokens==reasoning&&
                !p.WarningReasons.ContainsKey("InconsistentReasoningUsage"),"valid breakdown preserves exact hidden/visible usage even at zero or equality");
        }
        int nextReply=0;
        using(var wire=new Wire((_,_)=>Task.FromResult(Interlocked.Increment(ref nextReply)==1?Reply(total:2,hidden:9):Reply(total:5,hidden:2))))
        using(var http=new HttpClient(wire))
        {
            var p=new LocalInferenceProvider(Profiles(),http);
            await p.DecideAsync(C(),default);await p.DecideAsync(C(),default);
            check(p.HttpRequests==2&&p.InputTokens==22&&p.TotalOutputTokens==7&&p.ReasoningTokens==null&&p.VisibleOutputTokens==null&&
                p.WarningReasons.GetValueOrDefault("BackendReasoningWhileDisabled")==1,
                "later valid usage cannot certify an earlier corrupt breakdown or hide a real Thinking warning");
        }

        var runtime=Profiles().Select(p=>p with{ConcurrencyLimit=3,BackendParallelPredictions=null}).ToArray();
        var lower=runtime.Select(p=>p with{ConcurrencyLimit=1}).ToArray();
        var policy=LocalInferenceProvider.DirectPolicy(runtime,lower);
        check(policy.All(p=>p.RequestedBackendParallel==3&&p.ConcurrencyLimit==1)&&runtime.All(p=>p.BackendParallelPredictions==null),"a direct capacity trial lowers client concurrency without lowering implicit daemon slots or changing the original");
        foreach(var invalid in new[]{lower.Select(p=>p with{EnableThinking=true}),lower.Select(p=>p with{BackendParallelPredictions=1}),lower.Select(p=>p with{ApiModelId="other",ResponseMode="schema"}),lower.Select(p=>p with{ConcurrencyLimit=4})})
        {
            bool refused=false;try{_=LocalInferenceProvider.DirectPolicy(runtime,invalid.ToArray());}catch(InvalidDataException){refused=true;}
            check(refused,"capacity policy refuses altered Thinking, identity, slots, transport or raised client budget");
        }
    }
    sealed class UnknownSize(int length):MemoryStream(new byte[length])
    {public override bool CanSeek=>false;}
}
