using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
using Fronglet.Simulation;

namespace Fronglet.Inference;

public sealed record PerceivedFrong(Guid Id, string Name, string Species);
public sealed record DecisionContext(Guid CreatureId, Guid RequestId, int Revision, float Hunger, float Energy, Vector2 Position, Vector2? NearestFood, Vector2 ExploreTarget, PerceivedFrong? Nearby = null, bool SocialOpportunity = false, string? RecentMemory = null, string ModelProfile = "ground-default", string Name = "Frong", string Species = "ground", bool ConversationMode = false, string? ConversationMessage = null, bool WorkOpportunity = false, bool Night = false,string Awareness="",string Personality="",IReadOnlyList<EconomyOption>? Economy=null,string Possessions="",Guid? NearbyConversationId=null,Guid? ConversationSessionId=null,IReadOnlyList<PerceivedFrong>? GroupMembers=null,bool Listening=false,PerceptionEvent? Concern=null,string SocialMemory="",string RecentOwnSpeech="",string SocialNovelty="",IReadOnlyList<RetrievedMemory>? Evidence=null,bool PlanSocialTurn=false,string PlanningKey="",bool MeditationMode=false,string ReviewContext="",IReadOnlyList<string>? ReviewGoals=null,bool CanLeaveConversation=true,int ConversationRevision=0,SocialTurnIntent? SocialIntent=null,IReadOnlyList<SettlementOffer>? SettlementOffers=null,FriendVisitOffer? FriendToVisit=null,int SpeechCharacterLimit=SpeechLimits.GameplayCharacters,bool SummaryMode=false,bool CanGatherFood=false,string ActionOutcome="",bool PreviewMode=false,ConversationTurnState? TurnState=null,TypedSpeechPacket? SpeechPacket=null);
public sealed record Decision(string Action, Vector2 Target, string Intent, Guid? RecipientId = null, string? Message = null,string? ReflectionSummary=null,string? ReflectionGoal=null);
// Admission waits are sampled by the dispatcher; provider time includes all sequential HTTP attempts and parsing, not GPU latency.
public sealed record DecisionTiming(double QueueMilliseconds,double? PermitWaitMilliseconds,double? ProviderMilliseconds,double? ModelWaitMilliseconds=null)
{
    // Subdivisions are samples of a provider admission gate, not native execution time.
    public double? ModelCooldownWaitMilliseconds {get;init;}
    public double? ModelSaturationWaitMilliseconds {get;init;}
}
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
        if(c.SummaryMode)return new("reflect",c.Position,"Remembering.",ReflectionSummary:"I listened to my companions and will remember what they told me.",ReflectionGoal:"remember");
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
/// <summary>Nonblocking model admission. The returned reservation covers the entire logical decision (including planning/retries).</summary>
public interface IModelAdmission
{
    bool RepresentsProfile(string id)=>true;
    string? ModelWaitReason(DecisionContext context)=>null;
    bool ModelAvailable(DecisionContext context);
    IDisposable? TryReserveModel(DecisionContext context);
    Task<Decision> DecideReservedAsync(DecisionContext context,CancellationToken token);
}
public sealed class CognitionScheduler : IAsyncDisposable
{
    private sealed class QueuedDecision(DecisionContext context)
    {
        public DecisionContext Context {get;}=context;
        public long Enqueued {get;}=Stopwatch.GetTimestamp();
        public long Sampled=Stopwatch.GetTimestamp();
        public double ModelWait,PermitWait,CooldownWait,SaturationWait;
        public bool WaitReasonObserved;
        public CancellationTokenSource? ActiveStop;
        public Task? Cancellation;
        public int Weight=>Context.MeditationMode?2:1;
    }
    private readonly object _gate=new();
    private readonly List<QueuedDecision> _queue=[];
    private readonly Queue<DecisionResult> _results=new();
    private readonly HashSet<Guid> _actors=[],_requests=[],_obsolete=[];
    // Identity remains reserved through terminal delivery, including the completion-to-consumption gap.
    private readonly Dictionary<Guid,QueuedDecision> _running=[];
    private readonly ConcurrentDictionary<Guid,byte> _executing=[];
    private readonly CancellationTokenSource _stop=new();
    private readonly Task _dispatcher;
    private readonly IInferenceProvider _provider;
    private readonly IModelAdmission? _admission;
    private readonly IInferenceActivity? _providerActivity;
    private readonly int _capacity,_timeoutSeconds,_queueTimeoutSeconds;
    private bool _closing;
    private Task? _shutdownCancellation;
    private int _disposed;
    private int _active,_used;
    private int _peakPermits,_peakPending;
    public int PeakPermits{get{lock(_gate)return _peakPermits;}}
    public int PeakPending{get{lock(_gate)return _peakPending;}}
    public string RequestStage(Guid requestId)=>_executing.ContainsKey(requestId)?_providerActivity?.RequestStage(requestId)??"generating":"queued";
    public int Pending {get{lock(_gate)return _queue.Count;}}
    public int Active {get{lock(_gate)return _active;}}
    public int ActivePermits {get{lock(_gate)return _used;}}
    public int PermitLimit {get;}
    public CognitionScheduler(IInferenceProvider provider,int concurrency,int capacity,int timeoutSeconds=10,int queueTimeoutSeconds=120)
    {
        if(concurrency<1||capacity<1||timeoutSeconds<1||queueTimeoutSeconds<1)throw new ArgumentOutOfRangeException();
        _provider=provider;_admission=provider as IModelAdmission;_providerActivity=provider as IInferenceActivity;
        PermitLimit=concurrency;_capacity=capacity;_timeoutSeconds=timeoutSeconds;_queueTimeoutSeconds=queueTimeoutSeconds;
        _dispatcher=Task.Run(DispatchAsync);
    }
    // Aging outranks new work after a finite wait; oldest eligible work wins ties.
    private static double Priority(QueuedDecision e,long now)=>Stopwatch.GetElapsedTime(e.Enqueued,now).TotalSeconds+
        (e.Context.Hunger>=78||e.Context.Energy<20||e.Context.Concern!=null?15:e.Context.ConversationMode?10:e.Context.MeditationMode?0:5);
    private DecisionTiming Timing(QueuedDecision e,long admitted,double? providerMs)=>new(Stopwatch.GetElapsedTime(e.Enqueued,admitted).TotalMilliseconds,e.PermitWait,providerMs,_admission==null?null:e.ModelWait)
    {ModelCooldownWaitMilliseconds=e.WaitReasonObserved?e.CooldownWait:null,ModelSaturationWaitMilliseconds=e.WaitReasonObserved?e.SaturationWait:null};
    private void Reject(QueuedDecision e,string category,string detail,long now)
    {
        _queue.Remove(e);_results.Enqueue(new(e.Context,new("wait",e.Context.Position,"Waiting."),category,detail,Timing(e,now,null)));
    }
    private async Task DispatchAsync()
    {
        while(true)
        {
            lock(_gate)
            {
                long now=Stopwatch.GetTimestamp();
                foreach(var e in _queue.ToArray())
                {
                    double elapsed=Stopwatch.GetElapsedTime(e.Sampled,now).TotalMilliseconds;e.Sampled=now;
                    if(_admission!=null&&!_admission.ModelAvailable(e.Context))
                    {
                        e.ModelWait+=elapsed;
                        switch(_admission.ModelWaitReason(e.Context))
                        {
                            case "cooldown":e.CooldownWait+=elapsed;e.WaitReasonObserved=true;break;
                            case "saturated":e.SaturationWait+=elapsed;e.WaitReasonObserved=true;break;
                        }
                    }
                    else if(PermitLimit-_used<e.Weight)e.PermitWait+=elapsed;
                    if(_closing)Reject(e,"Cancelled","Local cognition stopped before admission.",now);
                    else if(Stopwatch.GetElapsedTime(e.Enqueued,now).TotalSeconds>=_queueTimeoutSeconds)Reject(e,"QueueExpired","Decision expired before admission.",now);
                }
                if(_closing&&_active==0)return;
                if(!_closing)
                {
                    foreach(var e in _queue.OrderByDescending(e=>Priority(e,now)).ThenBy(e=>e.Enqueued).ToArray())
                    {
                        if(_admission!=null&&!_admission.ModelAvailable(e.Context))continue;
                        // Once an eligible meditation is oldest/highest priority, let existing work drain.
                        if(PermitLimit-_used<e.Weight)break;
                        IDisposable? model=_admission?.TryReserveModel(e.Context);
                        if(_admission!=null&&model==null)continue;
                        _queue.Remove(e);_used+=e.Weight;_peakPermits=Math.Max(_peakPermits,_used);_active++;_executing[e.Context.RequestId]=0;
                        e.ActiveStop=CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);_running[e.Context.RequestId]=e;
                        long admitted=Stopwatch.GetTimestamp();_ = Task.Run(()=>ExecuteAsync(e,model,admitted));
                    }
                }
            }
            await Task.Delay(10).ConfigureAwait(false);
        }
    }
    private async Task ExecuteAsync(QueuedDecision e,IDisposable? model,long admitted)
    {
        var c=e.Context;DecisionResult result;
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(e.ActiveStop!.Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(_timeoutSeconds));
        try
        {
            // Await the actual provider task. A provider ignoring cancellation continues to occupy its reservation.
            var decision=await (_admission==null?_provider.DecideAsync(c,timeout.Token):_admission.DecideReservedAsync(c,timeout.Token)).ConfigureAwait(false);
            timeout.Token.ThrowIfCancellationRequested();
            result=new(c,decision,Timing:Timing(e,admitted,Stopwatch.GetElapsedTime(admitted).TotalMilliseconds));
        }
        catch(Exception ex)
        {
            string category=e.ActiveStop!.IsCancellationRequested?"Cancelled":timeout.IsCancellationRequested?"Timeout":ex is ModelResponseException response?response.Category:ex is OperationCanceledException?"Cancelled":ex is HttpRequestException?"ConnectionFailed":ex.GetType().Name;
            string detail=category=="Cancelled"?"Local cognition stopped.":timeout.IsCancellationRequested?$"Admitted decision deadline exceeded ({_timeoutSeconds} seconds).":ex.Message;
            result=new(c,new("wait",c.Position,"Waiting."),category,detail.Length>600?detail[..600]:detail,Timing(e,admitted,Stopwatch.GetElapsedTime(admitted).TotalMilliseconds));
        }
        Task? cancellation;
        lock(_gate)
        {
            cancellation=e.Cancellation;_running.Remove(c.RequestId);
            // Obsolescence can race a successful response; never publish that success after invalidation.
            if(e.ActiveStop!.IsCancellationRequested&&result.Error==null)result=new(c,new("wait",c.Position,"Waiting."),"Cancelled","Request invalidated.",result.Timing);
        }
        if(cancellation!=null)try{await cancellation.ConfigureAwait(false);}catch(Exception){}
        e.ActiveStop!.Dispose();
        lock(_gate)
        {
            model?.Dispose();_executing.TryRemove(c.RequestId,out _);_active--;_used-=e.Weight;_results.Enqueue(result);
        }
    }
    /// <summary>Simulation supplies its authoritative pending IDs. Results still undergo world revision validation.</summary>
    public void CancelObsolete(IReadOnlySet<Guid> currentRequests)
    {
        lock(_gate)
        {
            if(_closing)return;
            long now=Stopwatch.GetTimestamp();
            foreach(var request in _requests)if(!currentRequests.Contains(request))_obsolete.Add(request);
            foreach(var e in _queue.Where(e=>!currentRequests.Contains(e.Context.RequestId)).ToArray())Reject(e,"Cancelled","Request invalidated before admission.",now);
            foreach(var e in _running.Values.Where(e=>!currentRequests.Contains(e.Context.RequestId)))e.Cancellation??=e.ActiveStop!.CancelAsync();
        }
    }
    internal Action<DecisionContext>? DecisionQueued {get;init;}
    public bool TryEnqueue(DecisionContext context)
    {
        lock(_gate)
        {
            if(_closing||(_admission!=null&&!_admission.RepresentsProfile(context.ModelProfile))||_queue.Count>=_capacity||_actors.Count>=_capacity+PermitLimit||context.MeditationMode&&PermitLimit<2||_actors.Contains(context.CreatureId)||_requests.Contains(context.RequestId))return false;
            _actors.Add(context.CreatureId);_requests.Add(context.RequestId);_queue.Add(new(context));_peakPending=Math.Max(_peakPending,_queue.Count);
        }
        DecisionQueued?.Invoke(context);return true;
    }
    public bool TryTake(out DecisionResult? result)
    {
        lock(_gate)
        {
            if(!_results.TryDequeue(out result))return false;
            var context=result.Context;_actors.Remove(context.CreatureId);_requests.Remove(context.RequestId);
            bool obsolete=_obsolete.Remove(context.RequestId);
            if(result.Error==null&&(obsolete||_closing))result=new(context,new("wait",context.Position,"Waiting."),
                "Cancelled","Result became obsolete before delivery.",result.Timing);
            return true;
        }
    }
    public ValueTask DisposeAsync()=>DrainAsync(TimeSpan.FromSeconds(10));
    internal async ValueTask DrainAsync(TimeSpan timeout)
    {
        Task cancel;
        lock(_gate){_closing=true;cancel=_shutdownCancellation??=_stop.CancelAsync();}
        // If a non-cooperative provider fails to drain, the caller must keep this scheduler and must not unload its models.
        await Task.WhenAll(_dispatcher,cancel).WaitAsync(timeout).ConfigureAwait(false);
        if(Interlocked.Exchange(ref _disposed,1)==0)_stop.Dispose();
    }
}
