using System.Net;
using System.Text;
using System.Text.Json;
using Fronglet.Inference;

// Synthetic model/actor state only. No sockets, disk saves, or native inference.
int checks=0;
void Need(bool value,string label) {if(!value)throw new Exception("FAIL "+label);Console.WriteLine("PASS "+label);checks++;}
static async Task Until(Func<bool> ok) {using var cts=new CancellationTokenSource(8000);while(!ok())await Task.Delay(5,cts.Token);}
static DecisionContext New(string key="ground-default")=>new(Guid.NewGuid(),Guid.NewGuid(),0,30,70,default,null,default,ModelProfile:key);

var b=new Controlled();
await using(var sch=new CognitionScheduler(b,2,4,timeoutSeconds:15,queueTimeoutSeconds:1)){
  var running=New() with{MeditationMode=true}; var waiting=New("sun-default");
  Need(sch.TryEnqueue(running),"weighted request admitted"); await b.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
  Need(sch.ActivePermits==2&&sch.Active==1,"one meditation holds two real scheduler permits");
  Need(!sch.TryEnqueue(running with{RequestId=Guid.NewGuid()}),"same actor cannot queue another request");
  Need(sch.TryEnqueue(waiting),"second profile can wait");
  DecisionResult? expired=null;await Until(()=>sch.TryTake(out expired));
  Need(expired!.Context.RequestId==waiting.RequestId&&expired.Error=="QueueExpired"&&expired.Timing!.ProviderMilliseconds is null&&b.Starts==1,"queue expired before dispatch, no active timing");
  sch.CancelObsolete(new HashSet<Guid>());
  Need(sch.Active==1&&sch.ActivePermits==2,"cancel does not release a noncooperative provider");
  b.Return.TrySetResult();await Until(()=>sch.Active==0);
  Need(!sch.TryEnqueue(running with{RequestId=Guid.NewGuid()}),"identity retained after completion until terminal result consumed");
  Need(sch.TryTake(out var dead)&&dead!.Context.RequestId==running.RequestId&&dead.Error=="Cancelled"&&dead.Decision.Action=="wait","late success after invalidation cannot mutate next world");
  Need(!sch.TryTake(out _),"invalidation produces precisely one terminal result");
  Need(sch.TryEnqueue(running with{RequestId=Guid.NewGuid(),MeditationMode=false}),"actor eligible after terminal consumption");
  await Until(()=>sch.Active==0&&b.Starts==2); Need(sch.TryTake(out var newr)&&newr!.Error==null,"replacement succeeds after stale request drains");
}
using(var permits=new InferencePermits(2)){
  using var single=await permits.AcquireAsync(1,CancellationToken.None);
  using var stop=new CancellationTokenSource();
  var two=permits.AcquireAsync(2,stop.Token).AsTask();await Until(()=>permits.InUse==2);stop.Cancel();
  try{await two;Need(false,"cancel rejected");}catch(OperationCanceledException){Need(permits.InUse==1,"cancelling partial weighted reservation refunds only what it took");}
}

var profiles=new[]{"ground-default","sun-default"}.Select(id=>new ModelProfile{RegistryId=id,ApiModelId="review-logical",Endpoint="http://127.0.0.1:19034/v1",ConcurrencyLimit=1,RequestTimeoutSeconds=2,ContextLength=8192,MaxOutputTokens=48}).ToArray();
using(var handler=new Endpoint())using(var client=new HttpClient(handler)){
 var provider=new LocalInferenceProvider(profiles,client);
 handler.Push("not JSON",new{prompt_tokens=21,completion_tokens=2});
 handler.Push("{\"action\":\"wait\"}",new{prompt_tokens=22,completion_tokens=4,completion_tokens_details=new{reasoning_tokens=0}});
 Need((await provider.DecideAsync(New(),default)).Action=="wait","invalid visible JSON repaired once");
 Need(provider.HttpRequests==2&&provider.Retries==1&&provider.Completed==1&&provider.Failed==0&&handler.Calls==2,"retry is an actual POST, only one logical decision completed");
 Need(provider.InputTokens==43&&provider.TotalOutputTokens==6&&provider.ReasoningTokens==null,"usage totals include the rejected attempt; incomplete reasoning coverage remains unknown");
 handler.Push("{\"action\":\"wait\"}",null);
 await provider.DecideAsync(New(),default);
 Need(provider.InputTokens==null&&provider.TotalOutputTokens==null&&provider.ReportedInputTokens==43,"an unmetered request invalidates exact totals, preserving reported subtotal");
}
using(var handler=new Endpoint())using(var client=new HttpClient(handler)){
 var provider=new LocalInferenceProvider(profiles,client);
 handler.Push("{\"action\":\"wait\"}",new{prompt_tokens=11,completion_tokens=2,completion_tokens_details=new{reasoning_tokens=9}});
 await provider.DecideAsync(New(),default);
 Console.WriteLine("CONTRADICTORY_USAGE_COMPLETION="+provider.TotalOutputTokens+" REASONING="+(provider.ReasoningTokens?.ToString()??"unknown")+" VISIBLE="+(provider.VisibleOutputTokens?.ToString()??"unknown"));
 // The model's corrupt token breakdown cannot support exact billed hidden work.
 Need(provider.ReasoningTokens is null,"contradictory reasoning breakdown is not published as known usage");
}
Console.WriteLine("B2 checks="+checks);
sealed class Controlled: IInferenceProvider{ public string Label=>"B2 fixture";
 public TaskCompletionSource Entered=new(TaskCreationOptions.RunContinuationsAsynchronously),Return=new(TaskCreationOptions.RunContinuationsAsynchronously);public int Starts;
 public async Task<Decision> DecideAsync(DecisionContext c,CancellationToken token){Interlocked.Increment(ref Starts);Entered.TrySetResult();await Return.Task;return new("explore",default,"review fixture");}
}
sealed class Endpoint:HttpMessageHandler{
 readonly Queue<string> _answers=new();public int Calls;
 public void Push(string v,object? usage)=>_answers.Enqueue(JsonSerializer.Serialize(new{model="review-logical",usage,choices=new[]{new{finish_reason="stop",message=new{content=v}}}}));
 protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken token){
  if(req.Method!=HttpMethod.Post||req.RequestUri?.AbsolutePath!="/v1/chat/completions")throw new Exception("unexpected route");
  Calls++;return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(_answers.Dequeue(),Encoding.UTF8,"application/json")});}
}
