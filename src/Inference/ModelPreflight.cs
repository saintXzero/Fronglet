using System.Diagnostics;
using System.Numerics;
using Fronglet.Simulation;

namespace Fronglet.Inference;

public sealed record RequestedModelSettings(string RegistryId,string ApiModelId,string Endpoint,int ContextLength,int BackendSlots,int ClientLimit,bool Thinking,int ReasoningTokens,int MaxOutputTokens,float Temperature,float TopP,string Transport,int TimeoutSeconds,int MaxFrongs)
{
    public static RequestedModelSettings From(ModelProfile p)=>new(p.RegistryId,p.ApiModelId,p.Endpoint,p.ContextLength,p.RequestedBackendParallel,p.ConcurrencyLimit,p.EnableThinking,p.ReasoningTokenBudget,p.MaxOutputTokens,p.Temperature,p.TopP,ModelRequestPolicy.ResponseModeFor(p),p.RequestTimeoutSeconds,p.MaxFrongs);
}
public sealed record PreflightAttempt(string Stage,bool Dispatched,string Outcome,string? FinishReason,ModelRequestBudget? Budget,long? InputTokens,long? CachedTokens,long? OutputTokens,long? ReasoningTokens,double? HttpMs);
public sealed record PreflightProbe(string Profile,string Scenario,bool Passed,string? Action,double Seconds,string? Error,string? Detail,PreflightAttempt[] Attempts);
public sealed record PreflightReport(DateTimeOffset StartedUtc,bool Passed,bool Canceled,string Stage,string? Error,string? Detail,double WallSeconds,string Fingerprint,RequestedModelSettings[] Requested,RuntimeBindingObservation[] Observed,PcObservation Pc,string? RuntimeIdentity,PreflightProbe[] Probes,string Interpretation);

/// <summary>Disposable contexts only. Never captures or advances a personal world.
/// Caller owns the workload lock, model lifetime and cleanup. Sequential requests
/// use production model admission and response validators, not the benchmark transport.</summary>
public static class ModelPreflight
{
    public static void WriteReport(string path,PreflightReport report)=>NamedSetupStore.WriteAtomic(path,report,false);
    public static Task<PreflightReport> RunAsync(NamedModelSetup source,IProgress<ModelLoadProgress>? progress,CancellationToken token)=>RunCoreAsync(source,progress,token,
        (profiles,trace)=>new(profiles){RequireFullAllowance=true,EvaluationTrace=trace},
        async (profiles,t,p)=>{await LocalModelSetup.EnsureLoadedAsync(profiles,t,p).ConfigureAwait(false);});
    /// <summary>The caller already owns and verified this fleet; do not acquire a second lease or probe Bionic.</summary>
    public static Task<PreflightReport> RunBoundAsync(NamedModelSetup source,Backends.LlamaCppFleet fleet,IProgress<ModelLoadProgress>? progress,CancellationToken token,bool readinessOnly=false)
        =>RunCoreAsync(source with{Profiles=EffectiveDirectLimits(source.Profiles,fleet.RuntimeProfiles)},progress,token,(_,trace)=>new(fleet){RequireFullAllowance=true,EvaluationTrace=trace},(_,_,_)=>Task.CompletedTask,readinessOnly:readinessOnly);

    // A reviewed machine mapping can legitimately differ from the portable world in context/slots.
    // Scope those two limits to the measurement, without copying runtime URLs/aliases to portable state.
    internal static ModelProfile[] EffectiveDirectLimits(ModelProfile[] portable,ModelProfile[] actual)=>portable.Select(p=>
    {
        var runtime=actual.Single(r=>r.RegistryId==p.RegistryId);
        if(runtime.ApiModelId!=p.ApiModelId||runtime.EnableThinking!=p.EnableThinking)
            throw new InvalidDataException("The selected backend does not match the saved profile.");
        return p with{ContextLength=runtime.ContextLength,BackendParallelPredictions=runtime.RequestedBackendParallel};
    }).ToArray();

    internal static async Task<PreflightReport> RunCoreAsync(NamedModelSetup source,IProgress<ModelLoadProgress>? progress,CancellationToken token,
        Func<ModelProfile[],Action<PromptAttempt>?,LocalInferenceProvider> createProvider,Func<ModelProfile[],CancellationToken,IProgress<ModelLoadProgress>?,Task> prepare,bool synthetic=false,bool readinessOnly=false)
    {
        var setup=source.Validated();var profiles=setup.Profiles;var started=DateTimeOffset.UtcNow;var timer=Stopwatch.StartNew();var pc=synthetic?new PcObservation("fixture",1,null,null,"synthetic — not hardware evidence"):PlayCalibration.ObservePc();
        var probes=new List<PreflightProbe>();var attempts=new List<PreflightAttempt>();var observed=Array.Empty<RuntimeBindingObservation>();var backend=Array.Empty<BackendModelObservation>();
        string stage="Endpoint discovery";string? error=null,detail=null;bool canceled=false;
        void Report(string s,string model,string message){stage=s;progress?.Report(new(s,model,message));}
        var provider=createProvider(profiles,null);
        try
        {
            Report(stage,"","Checking exact API model choices; managed models use native inventory.");
            await provider.ValidateAsync(token,beforeManagedLoad:true).ConfigureAwait(false);
            Report("Model preparation","","Preparing missing authorized local instances; existing instances are borrowed.");
            await prepare(profiles,token,progress).ConfigureAwait(false);
            provider=createProvider(profiles,a=>attempts.Add(new(a.Stage,a.WasDispatched,a.Outcome,a.FinishReason,a.Budget,a.InputTokens,a.CachedInputTokens,a.OutputTokens,a.ReasoningTokens,a.HttpMilliseconds)));
            Report("Identity / configuration","","Verifying bound instances and observed context/backend slots.");
            await provider.ValidateAsync(token).ConfigureAwait(false);observed=provider.ObserveBindings();backend=provider.EffectiveBackend.ToArray();
            foreach(var p in profiles)
            {
                var actual=observed.Single(x=>x.RegistryId==p.RegistryId);
                Report("Observed configuration",p.ApiModelId,$"{actual.Ownership}; context {actual.ContextLength?.ToString()??"unknown"}/{p.ContextLength} requested; backend slots {actual.BackendSlots?.ToString()??"unknown"}/{p.RequestedBackendParallel} requested; client {p.ConcurrencyLimit}; transport {actual.Transport}");
                if(actual.ContextLength is {} observedContext&&observedContext<p.ContextLength)throw new ModelResponseException("ContextMismatch","preflight",$"{p.RegistryId}: requested {p.ContextLength}, observed {observedContext}. Select the actual context or explicitly prepare a compatible instance; borrowed settings are unchanged.");
                foreach(string scenario in readinessOnly?new[]{"survival"}:new[]{"survival","first meeting","independent reply"})
                {
                    token.ThrowIfCancellationRequested();Report("Preflight · "+scenario,p.ApiModelId,"Checking visible response and engine acceptance; no personal state used.");
                    attempts.Clear();var watch=Stopwatch.StartNew();string? action=null,probeError=null,probeDetail=null;
                    try
                    {
                        var (world,actor,context)=Fixture(setup,p.RegistryId,scenario);
                        var decision=await provider.DecideAsync(context,token).ConfigureAwait(false);action=decision.Action;
                        if(scenario!="survival"&&decision.Action!="speak")throw new ModelResponseException("MissingSpeech","preflight","No visible conversational reply was produced.");
                        if(!world.Apply(new(context,decision)))throw new ModelResponseException("EngineRejected","preflight","Visible response was rejected by the disposable world.");
                        if(attempts.Any(a=>a.Budget?.ContextLimited==true))throw new ModelResponseException("ContextBudget","preflight","A production subrequest required a reduced budget. Review exact context and thinking settings.");
                        if(!p.EnableThinking&&attempts.Any(a=>a.ReasoningTokens is >0))throw new ModelResponseException("ThinkingMismatch","preflight","Backend reported reasoning tokens despite Thinking off; requested policy was not verified.");
                    }
                    catch(Exception ex){probeError=Category(ex,token);probeDetail=Bounded(ex.Message);throw;}
                    finally{probes.Add(new(p.RegistryId,scenario,probeError==null,action,watch.Elapsed.TotalSeconds,probeError,probeDetail,attempts.ToArray()));}
                }
                Report("Verified",p.ApiModelId,readinessOnly?"One disposable readiness decision accepted.":"Three independent visible-response probes accepted. Semantic quality and sustained capacity are not verified.");
            }
        }
        catch(Exception ex){error=Category(ex,token);detail=Bounded(ex.Message);canceled=token.IsCancellationRequested;observed=provider.ObserveBindings();backend=provider.EffectiveBackend.ToArray();}
        var fingerprint=SetupFingerprint.Compute(profiles,setup.Minds,new{setup.DecisionIntervalSeconds,setup.MaxConversationParticipants,Kind="preflight-v1",ResourceKeys=observed.Select(o=>o.ResourceKey).ToArray()},backend,pc);
        return new(started,error==null,canceled,stage,error,detail,timer.Elapsed.TotalSeconds,fingerprint,profiles.Select(RequestedModelSettings.From).ToArray(),observed,pc,null,probes.ToArray(),(synthetic?"SYNTHETIC READINESS FIXTURE — no hardware evidence. ":"")+"Readiness only. Runtime build/incarnation, native reasoning enforcement and first-token timing are unknown; requested Thinking is preserved. Scripted peer utterances are fixtures, not measured model outputs. No semantic or sustained-capacity claim.");
    }
    internal static string Category(Exception ex,CancellationToken token)=>token.IsCancellationRequested?"Cancelled":ex is ModelResponseException model?model.Category:ex is HttpRequestException?"ConnectionFailed":ex is OperationCanceledException?"Timeout":ex.GetType().Name;
    internal static string Bounded(string value)=>value.Length>500?value[..500]:value;
    internal static (SimulationWorld World,Frong Actor,DecisionContext Context) Fixture(NamedModelSetup setup,string profile,string scenario)
    {
        // Both profiles are probed even for egg/zero-actor worlds. Lab population
        // counters never include these disposable actors.
        var world=new SimulationWorld(new(){Mode="real",InitialPopulation=2,PopulationCap=2,GroundPopulationCap=1,SunPopulationCap=1,Minds=setup.Minds,DecisionIntervalSeconds=setup.DecisionIntervalSeconds,MaxConversationParticipants=setup.MaxConversationParticipants,StartingHunger=0,StartingEnergy=90});
        world.Props.Clear();world.Foods.Clear();var actor=world.Creatures.Single(f=>f.ModelProfile==profile);var peer=world.Creatures.Single(f=>f!=actor);
        actor.Position=actor.PreviousPosition=actor.Target=world.FindLand(new Vector2(760,490));peer.Position=peer.PreviousPosition=peer.Target=world.FindLand(new Vector2(796,490));
        foreach(var f in world.Creatures){f.NextDecision=1000;f.Personality=new(.4f,.7f,.8f,.6f,.5f,.8f,.8f);}
        if(scenario=="survival")
        {
            actor.Hunger=75;actor.NextSocialTime=1000;world.PlaceFood(world.FindLand(actor.Position+new Vector2(12,0)));var c=world.Capture(actor);actor.PendingRequest=c.RequestId;return(world,actor,c);
        }
        peer.FaceTarget=actor.Position;var opening=world.Capture(peer);peer.PendingRequest=opening.RequestId;
        string text=scenario=="first meeting"?"My name is "+peer.Name+". What is your name?":"I feel lonely when nobody plays with me. What do you enjoy?";
        if(!world.Apply(new(opening,new("speak",peer.Position,"Disposable preflight fixture",actor.Id,text))))throw new InvalidOperationException("Preflight fixture invitation rejected.");
        var session=world.Conversations.Single();for(int i=0;i<500&&world.Conversations.Contains(session)&&!world.ConversationReadySpeaker(session.NextSpeakerId);i++)world.Step(.05f);
        if(!world.Conversations.Contains(session)||session.NextSpeakerId!=actor.Id||!world.ConversationReadySpeaker(actor.Id))throw new InvalidOperationException("Preflight fixture did not reach a ready reply.");
        var context=world.Capture(actor);actor.PendingRequest=context.RequestId;session.ReservedRequestId=context.RequestId;session.RequestStage="queued";return(world,actor,context);
    }
}
