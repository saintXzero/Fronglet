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
