namespace Fronglet.Inference;

// Internal test seam: real simulation, scheduler, provider validators and ownership
// manager can be exercised with a private lock directory and fake HTTP/model control.
// A non-production session is never eligible for hardware recommendations.
internal sealed class CapacityLabRuntime
{
    internal required Func<FileStream> Acquire {get;init;}
    internal required Func<NamedModelSetup,IProgress<ModelLoadProgress>?,CancellationToken,Task<PreflightReport>> Preflight {get;init;}
    internal required Func<ModelProfile[],Action<PromptAttempt>,Dictionary<string,ModelAdmissionCooldown>,LocalInferenceProvider> Provider {get;init;}
    internal required Func<CancellationToken,Task> Release {get;init;}
    internal required Func<bool> PendingCleanup {get;init;}
    internal bool Synthetic {get;init;}=true;
    internal double? FixtureStageSeconds {get;init;}
    internal TimeSpan DrainTimeout {get;init;}=TimeSpan.FromSeconds(10);
    internal static CapacityLabRuntime Production()=>new()
    {
        Acquire=BackendWorkloadLock.Acquire,Preflight=ModelPreflight.RunAsync,
        Provider=(profiles,trace,cooldowns)=>new(profiles,null,LocalModelSetup.BindingFor,cooldowns){RequireFullAllowance=true,EvaluationTrace=trace},
        Release=async token=>{await LocalModelSetup.ReleaseOwnedAsync(token).ConfigureAwait(false);},PendingCleanup=()=>LocalModelSetup.HasPendingCleanup,Synthetic=false
    };
}
