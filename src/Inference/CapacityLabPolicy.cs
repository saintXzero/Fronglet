namespace Fronglet.Inference;

internal static class CapacityLabPolicy
{
    // Deliberately stricter than the repeated-KV minimum: even one confirmed
    // capacity failure invalidates a recommendation and stops escalation.
    private static readonly string[] Hard=["ContextExceeded","ContextBudget","KvCapacity","ContextMismatch"];
    internal static bool IsHard(string? category)=>category!=null&&Hard.Contains(category);
    internal static string? CapacityFailure(IEnumerable<LabModelMetrics> metrics)
    {
        foreach(var m in metrics)
        {
            foreach(string category in Hard)
                if(m.AttemptOutcomes.GetValueOrDefault(category)>0||m.DecisionOutcomes.GetValueOrDefault(category)>0||m.DecisionOutcomes.GetValueOrDefault("after-window:"+category)>0)return category;
            if(m.Budgets.Any(b=>b.ContextLimited))return "ContextBudget";
        }
        return null;
    }
    internal static string? PreflightCapacityFailure(PreflightReport report)
    {
        foreach(var probe in report.Probes)
        {
            if(probe.Error is {} error&&Hard.Contains(error))return error;
            foreach(var attempt in probe.Attempts)
            {
                if(Hard.Contains(attempt.Outcome))return attempt.Outcome;
                if(attempt.Budget?.ContextLimited==true)return "ContextBudget";
            }
        }
        return null;
    }
    internal static bool HasCompleteBindings(LabStageReport stage)
    {
        // Registry coverage is separate from physical model count: two profiles
        // may legitimately share one verified resource/instance on one endpoint.
        if(stage.InitialGround!=stage.PlannedGround||stage.InitialSun!=stage.PlannedSun||stage.InitialGround<0||stage.InitialSun<0)return false;
        if(stage.Requested.Any(p=>p.RegistryId is not ("ground-default" or "sun-default"))||stage.Requested.Select(p=>p.RegistryId).Distinct(StringComparer.Ordinal).Count()!=stage.Requested.Length)return false;
        if(stage.Observed.Select(o=>o.RegistryId).Distinct(StringComparer.Ordinal).Count()!=stage.Observed.Length||stage.Observed.Any(o=>!stage.Requested.Any(p=>p.RegistryId==o.RegistryId)))return false;
        var represented=new List<string>();if(stage.InitialGround>0)represented.Add("ground-default");if(stage.InitialSun>0)represented.Add("sun-default");if(represented.Count==0)return false;
        foreach(string id in represented)
        {
            var requested=stage.Requested.SingleOrDefault(p=>p.RegistryId==id);var actual=stage.Observed.SingleOrDefault(o=>o.RegistryId==id);
            if(requested==null||actual==null||requested.ContextLength is <512 or >32768||requested.BackendSlots<1||requested.ClientLimit<1||string.IsNullOrWhiteSpace(requested.Endpoint)||string.IsNullOrWhiteSpace(requested.ApiModelId)||actual.ContextLength is not int context||context<requested.ContextLength||actual.BackendSlots is not int slots||slots<1||string.IsNullOrWhiteSpace(actual.ResourceKey)||string.IsNullOrWhiteSpace(actual.InstanceId)||actual.Transport!=requested.Transport)return false;
            // The exact selection can be a downloaded resource or a borrowed API
            // instance identifier. Owned aliases must match the selected resource.
            if(actual.ResourceKey!=requested.ApiModelId&&(actual.Ownership!="borrowed"||actual.InstanceId!=requested.ApiModelId))return false;
            // A later good inventory snapshot must not hide an observed smaller
            // context (or a missing context observation) during actual requests.
            if(stage.Metrics.Where(m=>m.Profile==id).SelectMany(m=>m.Budgets).Any(b=>!b.ContextObserved||b.Context<requested.ContextLength))return false;
        }
        foreach(var group in stage.Observed.Where(o=>represented.Contains(o.RegistryId)).GroupBy(o=>(Endpoint:stage.Requested.Single(p=>p.RegistryId==o.RegistryId).Endpoint.TrimEnd('/'),o.InstanceId)))
            if(group.Select(o=>(o.ResourceKey,o.ContextLength,o.BackendSlots)).Distinct().Count()!=1)return false;
        return true;
    }
}
