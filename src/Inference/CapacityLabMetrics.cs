using System.Diagnostics;

namespace Fronglet.Inference;

public sealed record LabTokenCount(long KnownTokens,long CoveredAttempts,long DispatchedAttempts)
{
    public long? Total=>DispatchedAttempts>0&&CoveredAttempts==DispatchedAttempts?KnownTokens:null;
}
public sealed record LabLatency(long Samples,double? P50,double? P95,double? P99);
public sealed record LabModelMetrics(string Profile,long HttpAttempts,long RetryHttpAttempts,long ValidHttp,long PreDispatchFailures,long DecisionsReceived,long LogicalValid,long Accepted,long AcceptedNonWait,long Stale,long Cancelled,long DrainedAfterWindow,
    LabTokenCount Input,LabTokenCount Cached,LabTokenCount Output,LabTokenCount Reasoning,LabTokenCount Visible,LabLatency Http,LabLatency Queue,LabLatency ModelWait,LabLatency PermitWait,LabLatency Logical,LabLatency Reaction,
    IReadOnlyDictionary<string,long> AttemptOutcomes,IReadOnlyDictionary<string,long> DecisionOutcomes,IReadOnlyDictionary<string,long> Workload,IReadOnlyDictionary<string,long> FinishReasons,LabBudgetSample[] Budgets,LabExample[] Examples,LabAttemptExample[] AttemptExamples)
{
    public long FirstAttemptDispatches=>HttpAttempts-RetryHttpAttempts;
    // Mixture of actions, preparations, plans and speech; not the price of an individual utterance.
    public double? TokensPerAcceptedDecision=>Accepted>0&&Input.Total is long i&&Output.Total is long o?(i+(double)o)/Accepted:null;
    public double? MoneyPerAcceptedDecision=>null; // No trusted electricity or service tariff.
}
public sealed record LabBudgetSample(string Stage,int VisibleAllowance,int ReasoningAllowance,int CombinedLimit,int Context,bool ContextObserved,bool ContextLimited,bool ThinkingRequested);
public sealed record LabAttemptExample(string Stage,string Outcome,string? Prompt,string? ValidatedVisibleJson);
public sealed record LabExample(string Scenario,string? Action,string? VisibleSpeech,string? Error,string? Detail,bool Accepted);

internal sealed class LabMetrics(bool privateExamples)
{
    private sealed class Tokens
    {
        public long Sum,Covered;
        public void Add(long? n){if(n is {} value){Sum+=value;Covered++;}}
        public LabTokenCount Snapshot(long dispatched)=>new(Sum,Covered,dispatched);
    }
    private sealed class Latencies
    {
        private readonly List<double> _values=[];private long _count;
        public void Add(double? ms){if(ms is not {} n||!double.IsFinite(n)||n<0)return;_count++;if(_values.Count<100000)_values.Add(n);}
        public LabLatency Snapshot(){if(_count==0||_count!=_values.Count)return new(_count,null,null,null);var sorted=_values.Order().ToArray();double At(double p)=>sorted[Math.Clamp((int)Math.Ceiling(p*sorted.Length)-1,0,sorted.Length-1)];return new(_count,At(.5),At(.95),_count>=1000?At(.99):null);}
    }
    private sealed class Counter
    {
        public long Http,Retry,ValidHttp,PreDispatch,Received,Valid,Accepted,NonWait,Stale,Cancelled,Drained;
        public readonly Tokens Input=new(),Cached=new(),Output=new(),Reasoning=new(),Visible=new();
        public readonly Latencies HttpMs=new(),Queue=new(),ModelWait=new(),PermitWait=new(),Logical=new(),Reaction=new();
        public readonly Dictionary<string,long> Attempts=[],Decisions=[],Workload=[],Finish=[];
        public readonly HashSet<LabBudgetSample> Budgets=[];
        public readonly List<LabExample> Examples=[];
        public readonly List<LabAttemptExample> AttemptExamples=[];
        public LabModelMetrics Snapshot(string profile)=>new(profile,Http,Retry,ValidHttp,PreDispatch,Received,Valid,Accepted,NonWait,Stale,Cancelled,Drained,Input.Snapshot(Http),Cached.Snapshot(Http),Output.Snapshot(Http),Reasoning.Snapshot(Http),Visible.Snapshot(Http),HttpMs.Snapshot(),Queue.Snapshot(),ModelWait.Snapshot(),PermitWait.Snapshot(),Logical.Snapshot(),Reaction.Snapshot(),new Dictionary<string,long>(Attempts),new Dictionary<string,long>(Decisions),new Dictionary<string,long>(Workload),new Dictionary<string,long>(Finish),Budgets.OrderBy(b=>b.Stage).ThenBy(b=>b.CombinedLimit).ToArray(),Examples.ToArray(),AttemptExamples.ToArray());
    }
    private string? _hardCapacityFailure;
    internal string? HardCapacityFailure {get{lock(_gate)return _hardCapacityFailure;}}
    private readonly object _gate=new();private readonly Dictionary<string,Counter> _rows=new(){{"overall",new()},{"ground-default",new()},{"sun-default",new()}};
    private IEnumerable<Counter> Both(string profile){yield return _rows["overall"];yield return _rows[profile];}
    private static void Count(Dictionary<string,long> counts,string key)=>counts[key]=counts.GetValueOrDefault(key)+1;
    public void Attempt(PromptAttempt a)
    {
        lock(_gate)foreach(var row in Both(a.Profile))
        {
            if(CapacityLabPolicy.IsHard(a.Outcome)||a.Budget?.ContextLimited==true)_hardCapacityFailure??=CapacityLabPolicy.IsHard(a.Outcome)?a.Outcome:"ContextBudget";
            Count(row.Attempts,a.Outcome);
            if(privateExamples&&row.AttemptExamples.Count<40)row.AttemptExamples.Add(new(a.Stage,a.Outcome,a.Prompt is {} prompt?prompt[..Math.Min(prompt.Length,6000)]:null,a.VisibleJson is {} visible?visible[..Math.Min(visible.Length,500)]:null));
            if(a.WasDispatched)
            {
                row.Http++;if(a.Attempt>1)row.Retry++;if(a.Outcome=="validated")row.ValidHttp++;
                row.Input.Add(a.InputTokens);row.Cached.Add(a.CachedInputTokens);row.Output.Add(a.OutputTokens);row.Reasoning.Add(a.ReasoningTokens);row.Visible.Add(a.OutputTokens is {} output&&a.ReasoningTokens is {} reasoning&&output>=reasoning?output-reasoning:null);row.HttpMs.Add(a.HttpMilliseconds);Count(row.Finish,a.FinishReason??"unknown");
            }
            else row.PreDispatch++;
            if(a.Budget is {} b&&row.Budgets.Count<2048)row.Budgets.Add(new(b.Stage,b.VisibleTokenAllowance,b.ReasoningTokenAllowance,b.TotalTokenLimit,b.ContextLength,b.ContextObserved,b.ContextLimited,b.ThinkingRequested));
        }
    }
    public void Decision(DecisionResult result,bool accepted,string outcome,double? reactionMs,bool afterWindow=false)
    {
        var c=result.Context;string scenario=c.MeditationMode?"meditation":c.Concern!=null?"salient/urgent":c.ConversationMode?"conversation":c.Hunger>=65||c.Energy<25?"survival":c.WorkOpportunity?"work available":"routine";
        lock(_gate)foreach(var row in Both(c.ModelProfile))
        {
            if(afterWindow){row.Drained++;Count(row.Decisions,"after-window:"+(result.Error??"completed"));continue;}
            if(CapacityLabPolicy.IsHard(result.Error))_hardCapacityFailure??=result.Error;
            row.Received++;if(result.Error==null)row.Valid++;if(accepted){row.Accepted++;if(result.Decision.Action!="wait")row.NonWait++;}if(outcome.StartsWith("stale",StringComparison.Ordinal))row.Stale++;if(result.Error=="Cancelled")row.Cancelled++;
            Count(row.Decisions,result.Error??(accepted?"accepted":outcome.StartsWith("stale",StringComparison.Ordinal)?outcome:"engine-rejected"));Count(row.Workload,scenario);if(c.Evidence is {Count:>0})Count(row.Workload,"retrieved evidence");if(c.PlanSocialTurn)Count(row.Workload,"planning requested");if(c.ConversationMode&&c.SocialIntent is {Emotion.Length:>0})Count(row.Workload,"emotional context");
            if(result.Timing is {} timing){row.Queue.Add(timing.QueueMilliseconds);row.ModelWait.Add(timing.ModelWaitMilliseconds);row.PermitWait.Add(timing.PermitWaitMilliseconds);row.Logical.Add(timing.ProviderMilliseconds);}row.Reaction.Add(reactionMs);
            if(privateExamples&&row.Examples.Count<40&&(result.Error!=null||result.Decision.Message!=null))row.Examples.Add(new(scenario,result.Decision.Action,result.Decision.Message,result.Error,result.ErrorDetail==null?null:ModelPreflight.Bounded(result.ErrorDetail),accepted));
        }
    }
    public LabModelMetrics[] Snapshot(){lock(_gate)return _rows.Select(p=>p.Value.Snapshot(p.Key)).ToArray();}
}

public sealed record LabProcessSample(string Name,int Pid,DateTimeOffset? StartedUtc,long? WorkingSetBytes,long? PrivateBytes,double? CpuMilliseconds);
public sealed record LabMemorySample(double WallSeconds,LabProcessSample Game,long ManagedBytes,long? AvailablePhysicalMiB,LabProcessSample[] CandidateRuntimeProcesses);
internal static class LabMemory
{
    private static T? Try<T>(Func<T> read) where T:struct{try{return read();}catch(Exception){return null;}}
    private static LabProcessSample Sample(Process p,string name)=>new(name,p.Id,Try(()=>new DateTimeOffset(p.StartTime.ToUniversalTime())),Try(()=>p.WorkingSet64),Try(()=>p.PrivateMemorySize64),Try(()=>p.TotalProcessorTime.TotalMilliseconds));
    public static LabMemorySample Capture(double wall)
    {
        using var game=Process.GetCurrentProcess();var candidates=new List<LabProcessSample>();
        try{foreach(var p in Process.GetProcesses()){using(p){try{string name=p.ProcessName;if(p.Id!=game.Id&&candidates.Count<32&&(name.Contains("llama",StringComparison.OrdinalIgnoreCase)||name.Contains("bionic",StringComparison.OrdinalIgnoreCase)||name.Contains("lmstudio",StringComparison.OrdinalIgnoreCase)||name.Contains("lm studio",StringComparison.OrdinalIgnoreCase)))candidates.Add(Sample(p,name));}catch(Exception){}}}}catch(Exception){}
        return new(wall,Sample(game,"Fronglet lab process"),GC.GetTotalMemory(false),PlayCalibration.ObservePc().AvailableRamMiB,candidates.ToArray());
    }
}
