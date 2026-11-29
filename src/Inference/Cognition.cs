using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
using System.Threading.Channels;
using Fronglet.Simulation;

namespace Fronglet.Inference;

public sealed record PerceivedFrong(Guid Id, string Name, string Species);
public sealed record DecisionContext(Guid CreatureId, Guid RequestId, int Revision, float Hunger, float Energy, Vector2 Position, Vector2? NearestFood, Vector2 ExploreTarget, PerceivedFrong? Nearby = null, bool SocialOpportunity = false, string? RecentMemory = null, string ModelProfile = "ground-default", string Name = "Frong", string Species = "ground", bool ConversationMode = false, string? ConversationMessage = null, bool WorkOpportunity = false, bool Night = false,string Awareness="",string Personality="",IReadOnlyList<EconomyOption>? Economy=null,string Possessions="",Guid? NearbyConversationId=null,Guid? ConversationSessionId=null,IReadOnlyList<PerceivedFrong>? GroupMembers=null,bool Listening=false,PerceptionEvent? Concern=null,string SocialMemory="",string RecentOwnSpeech="",string SocialNovelty="",IReadOnlyList<RetrievedMemory>? Evidence=null,bool PlanSocialTurn=false,string PlanningKey="",bool MeditationMode=false,string ReviewContext="",IReadOnlyList<string>? ReviewGoals=null,bool CanLeaveConversation=true,int ConversationRevision=0);
public sealed record Decision(string Action, Vector2 Target, string Intent, Guid? RecipientId = null, string? Message = null,string? ReflectionSummary=null,string? ReflectionGoal=null);
// ProviderElapsed includes provider-side admission; it is not GPU generation latency.
public sealed record DecisionTiming(double QueueMilliseconds,double? PermitWaitMilliseconds,double? ProviderMilliseconds);
public sealed record DecisionResult(DecisionContext Context, Decision Decision, string? Error = null,string? ErrorDetail=null,DecisionTiming? Timing=null);
public interface IInferenceProvider
{
    string Label { get; }
    Task<Decision> DecideAsync(DecisionContext context, CancellationToken cancellationToken);
}
public interface IInferenceActivity
{
    string RequestStage(Guid requestId);
}
public sealed class MockInferenceProvider : IInferenceProvider
{
    public string Label => "MOCK · rule-based decisions · no LLM";
    public async Task<Decision> DecideAsync(DecisionContext c, CancellationToken cancellationToken)
    {
        await Task.Delay(35, cancellationToken);
        if(c.MeditationMode)return new("reflect",c.Position,"Reflecting.",ReflectionSummary:"I will explore and learn something new about my companions.",ReflectionGoal:c.ReviewGoals?.FirstOrDefault()??"wait");
        if(c.ConversationMode && c.Nearby is {} partner)return c.Hunger>78||c.Energy<20?new("leave",c.Position,"I need food or rest."):new("speak",c.Position,"Answering "+partner.Name+".",c.GroupMembers?.Count>2?null:partner.Id,c.ConversationMessage?.Contains("found",StringComparison.OrdinalIgnoreCase)==true?"I found food and a quiet place. Want to explore?":"That sounds good. We can help each other here.");
        if(c.Economy is {} belongings)
        {
            int index=belongings.ToList().FindIndex(o=>o.Action=="consume"&&c.Hunger>45||o.Action=="accept"&&o.Label.Contains("acceptable",StringComparison.OrdinalIgnoreCase));
            if(index>=0)return new("item"+index,c.Position,"Considering my belongings.");
        }
        if (c.Energy < 25) return new("sleep", c.Position, "A quiet patch of grass. Time to rest.");
        if (c.Hunger > 45 && c.NearestFood is { } food) return new("eat", food, "Something sweet nearby. Going to find it.");
        if(c.NearbyConversationId!=null&&!c.Listening&&c.Hunger<55&&c.Energy>35)return new("join",c.Position,"There is a conversation nearby.");
        if (c.SocialOpportunity && c.Nearby is { } other) return new("speak", c.Position, "Saying hello to " + other.Name + ".", other.Id, "Hello! What have you found here?");
        if(c.WorkOpportunity && c.Hunger<60 && c.Energy>30)return new("work",c.Position,"I can help with the work available here.");
        return new("explore", c.ExploreTarget, "There is a little more world to discover.");
    }
}
public sealed class CognitionScheduler : IAsyncDisposable
{
    private sealed record QueuedDecision(DecisionContext Context,long Enqueued);
    private readonly Channel<QueuedDecision> _queue;
    private readonly ConcurrentQueue<DecisionResult> _results = new();
    private readonly CancellationTokenSource _stop = new();
    private readonly Task[] _workers;
    private readonly InferencePermits _permits;
    private readonly ConcurrentDictionary<Guid,byte> _executing=[];
    private readonly IInferenceActivity? _providerActivity;
    public string RequestStage(Guid requestId)=>_executing.ContainsKey(requestId)?_providerActivity?.RequestStage(requestId)??"generating":"queued";
    private int _pending, _active;
    public int Pending => Volatile.Read(ref _pending);
    public int Active => Volatile.Read(ref _active);
    public int ActivePermits=>_permits.InUse;
    public int PermitLimit=>_permits.Capacity;
    public CognitionScheduler(IInferenceProvider provider, int concurrency, int capacity, int timeoutSeconds = 10)
    {
        _providerActivity=provider as IInferenceActivity;
        _permits=new(concurrency);
        _queue = Channel.CreateBounded<QueuedDecision>(new BoundedChannelOptions(capacity) { FullMode = BoundedChannelFullMode.Wait });
        _workers = Enumerable.Range(0, concurrency).Select(_ => Task.Run(async () =>
        {
            try
            {
                await foreach (var entry in _queue.Reader.ReadAllAsync(_stop.Token))
                {
                    var context=entry.Context;
                    long dequeued=Stopwatch.GetTimestamp(),admitted=0;
                    DecisionTiming Timing()=>new(Stopwatch.GetElapsedTime(entry.Enqueued,dequeued).TotalMilliseconds,
                        admitted==0?Stopwatch.GetElapsedTime(dequeued).TotalMilliseconds:Stopwatch.GetElapsedTime(dequeued,admitted).TotalMilliseconds,
                        admitted==0?null:Stopwatch.GetElapsedTime(admitted).TotalMilliseconds);
                    bool started=false;
                    try
                    {
                        using var permits=await _permits.AcquireAsync(context.MeditationMode?2:1,_stop.Token);
                        _executing[context.RequestId]=0;admitted=Stopwatch.GetTimestamp();Interlocked.Decrement(ref _pending); Interlocked.Increment(ref _active);started=true;
                        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
                        timeout.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
                        var decision = await provider.DecideAsync(context, timeout.Token).WaitAsync(timeout.Token);
                        _results.Enqueue(new(context, decision,Timing:Timing()));
                    }
                    catch (Exception e)
                    {
                        string category=e is ModelResponseException responseError?responseError.Category:e is OperationCanceledException?_stop.IsCancellationRequested?"Cancelled":"Timeout":e is HttpRequestException?"ConnectionFailed":e.GetType().Name;
                        string detail=e is OperationCanceledException?category=="Cancelled"?"Local cognition stopped.":$"Decision deadline exceeded ({timeoutSeconds} seconds).":e.Message;
                        _results.Enqueue(new(context,new("wait",context.Position,"Waiting."),category,detail.Length>600?detail[..600]:detail,Timing()));
                    }
                    finally {_executing.TryRemove(context.RequestId,out var ignored);if(started)Interlocked.Decrement(ref _active);else Interlocked.Decrement(ref _pending);}
                }
            }
            catch (OperationCanceledException) { }
        })).ToArray();
    }
    public bool TryEnqueue(DecisionContext context)
    {
        Interlocked.Increment(ref _pending);
        if (_queue.Writer.TryWrite(new(context,Stopwatch.GetTimestamp()))) return true;
        Interlocked.Decrement(ref _pending); return false;
    }
    public bool TryTake(out DecisionResult? result) => _results.TryDequeue(out result);
    public async ValueTask DisposeAsync()
    {
        _queue.Writer.TryComplete(); _stop.Cancel();
        await Task.WhenAll(_workers); _stop.Dispose();_permits.Dispose();
    }
}
