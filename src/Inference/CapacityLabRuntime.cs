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
    internal Func<ModelProfile[],ModelProfile[]>? EffectiveProfiles {get;init;}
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

// Per disposable tool session. Selection happens under the same exclusive workload lease
// as world startup. Null means explicitly selected legacy route, never a fallback after error.
public sealed class SelectedToolBackend
{
    readonly Func<ModelProfile[],Backends.DirectRuntimeSetup?> resolve;
    readonly Func<FileStream> acquire;
    public SelectedToolBackend(Func<ModelProfile[],Backends.DirectRuntimeSetup?> resolve):this(resolve,BackendWorkloadLock.Acquire){}
    internal SelectedToolBackend(Func<ModelProfile[],Backends.DirectRuntimeSetup?> resolve,Func<FileStream> acquire){this.resolve=resolve;this.acquire=acquire;}
    private Backends.LlamaCppFleet? _fleet;
    private bool _legacy;
    internal async Task Prepare(ModelProfile[] profiles,IProgress<ModelLoadProgress>? progress,CancellationToken token)
    {
        if(_fleet!=null||_legacy)throw new InvalidOperationException("The preceding workload has not released its models.");
        token.ThrowIfCancellationRequested();
        var binding=resolve(profiles);
        if(binding==null){_legacy=true;await LocalModelSetup.EnsureLoadedAsync(profiles,token,progress).ConfigureAwait(false);return;}
        try{_fleet=await Backends.LlamaCppFleet.OpenAsync(binding.Profiles,binding.Specs,token,progress).ConfigureAwait(false);}
        catch(Backends.LlamaCppStartupCleanupException retained){_fleet=retained.Fleet;throw;}
    }
    internal LocalInferenceProvider Provider(ModelProfile[] profiles,Action<PromptAttempt>? trace=null,Dictionary<string,ModelAdmissionCooldown>? cooldowns=null)
    {
        if(_fleet is {} fleet)
        {
            // Only dial down the client limiter. Runtime endpoint, observed slots/context,
            // template, alias, guidance, Thinking and output policy come from the selected fleet.
            var runtime=fleet.RuntimeProfiles.Select(p=>p with{ConcurrencyLimit=Math.Min(p.ConcurrencyLimit,profiles.Single(x=>x.RegistryId==p.RegistryId).ConcurrencyLimit),BackendParallelPredictions=p.RequestedBackendParallel}).ToArray();
            return new(fleet,runtime,cooldowns){RequireFullAllowance=true,EvaluationTrace=trace};
        }
        if(!_legacy)throw new InvalidOperationException("No selected tool backend is ready.");
        return new(profiles,null,LocalModelSetup.BindingFor,cooldowns){RequireFullAllowance=true,EvaluationTrace=trace};
    }
    internal async Task Release(CancellationToken token)
    {
        if(_fleet is {} fleet){await fleet.ReleaseAsync(token).ConfigureAwait(false);fleet.Client.Dispose();_fleet=null;}
        if(_legacy){await LocalModelSetup.ReleaseOwnedAsync(token).ConfigureAwait(false);if(LocalModelSetup.HasPendingCleanup)throw new IOException("Unresolved legacy model lease.");_legacy=false;}
    }
    public ConversationPreviewSession Preview()=>new(new ConversationPreviewRuntime{Acquire=acquire,Prepare=Prepare,Provider=p=>Provider(p),Release=Release});
    public CapacityLabSession Capacity()=>new(new CapacityLabRuntime{
        Acquire=acquire,Preflight=async(setup,progress,token)=>{
            await Prepare(setup.Profiles,progress,token).ConfigureAwait(false);
            return _fleet is {} fleet?await ModelPreflight.RunBoundAsync(setup,fleet,progress,token).ConfigureAwait(false)
                :await ModelPreflight.RunCoreAsync(setup,progress,token,(p,t)=>Provider(p,t),(_,_,_)=>Task.CompletedTask).ConfigureAwait(false);
        },EffectiveProfiles=p=>_fleet is {} fleet?ModelPreflight.EffectiveDirectLimits(p,fleet.RuntimeProfiles):p,Provider=(p,t,c)=>Provider(p,t,c),Release=Release,PendingCleanup=()=>_fleet!=null||_legacy,Synthetic=false
    });
}
