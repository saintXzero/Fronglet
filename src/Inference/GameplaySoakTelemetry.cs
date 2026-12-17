namespace Fronglet.Inference;

public sealed record GameplaySoakHttpActivity(string Profile,int Active,int Peak);
public sealed record GameplaySoakProviderSnapshot(GameplaySoakHttpActivity[] Http,int PeakHttp,int SocialPlanCacheEntries,int TrackedRequests);

public sealed partial class LocalInferenceProvider
{
    // Independent instantaneous observations, not an atomic scheduler/provider transaction.
    public GameplaySoakProviderSnapshot ObserveGameplaySoakTelemetry()
    {
        GameplaySoakHttpActivity[] rows;int peak;
        lock(_labHttpLock)
        {
            rows=_profiles.Keys.Order(StringComparer.Ordinal).Select(p=>new GameplaySoakHttpActivity(p,_labHttpActive.GetValueOrDefault(p),_labHttpPeak.GetValueOrDefault(p))).ToArray();
            peak=_labPeak;
        }
        int plans;lock(_socialPlanCacheGate)plans=_socialPlans.Count;
        return new(rows,peak,plans,_requestStages.Count);
    }
}

// Opt-in, bounded metadata counters. The fixture enables collection before constructing its provider.
// No per-request history, prompts, model output, file names, or URLs are retained.
public sealed record GameplayAttemptCounter(string Profile,long Started,long Finished,long RetryStarted,long HardFailures);
public sealed partial class LocalInferenceProvider
{
    private static readonly AsyncLocal<bool> BenchContext=new();
    private readonly Dictionary<string,long[]>? _benchCounters=BenchContext.Value?new(StringComparer.Ordinal):null;
    private sealed class BenchScope(bool old):IDisposable{public void Dispose()=>BenchContext.Value=old;}
    public static IDisposable StartGameplayBenchmarkScope(){bool old=BenchContext.Value;BenchContext.Value=true;return new BenchScope(old);}
    private void BenchmarkDispatch(string profile,int ordinal)
    {
        if(_benchCounters is not {} rows)return;
        lock(rows){if(!rows.TryGetValue(profile,out var c))rows[profile]=c=new long[4];c[0]++;if(ordinal>1)c[2]++;}
    }
    private void BenchmarkFinish(string profile,int ordinal,bool dispatched,string outcome)
    {
        if(_benchCounters is not {} rows)return;
        lock(rows){if(!rows.TryGetValue(profile,out var c))rows[profile]=c=new long[4];if(dispatched)c[1]++;if(CapacityLabPolicy.IsHard(outcome))c[3]++;}
    }
    // Read one atomic boundary for both profiles. Other logical/provider counters are independent observations.
    public GameplayAttemptCounter[] ReadGameplayAttemptCounters()
    {
        if(_benchCounters is not {} rows)throw new InvalidOperationException("Native benchmark counters not armed on this provider.");
        lock(rows)return _profiles.Keys.Order(StringComparer.Ordinal).Select(p=>{
            rows.TryGetValue(p,out var c);return new GameplayAttemptCounter(p,c?[0]??0,c?[1]??0,c?[2]??0,c?[3]??0);
        }).ToArray();
    }
}
