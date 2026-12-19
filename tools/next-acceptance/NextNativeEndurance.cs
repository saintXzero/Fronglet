using System.Diagnostics;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Fronglet.Inference;
using Fronglet.Persistence;
using Fronglet.Simulation;
using Godot;

namespace Fronglet.World;

// Explicit benchmark entry point only; FrongletApp supplies its ordinary world/hub lifecycle.
// No performance inference from headless runs. No contact with a model in mock mode.
public partial class FrongletApp
{
    // Installed only during an explicit acceptance measurement, never for a normal game.
    private Action<DecisionResult,bool>? _v004MeasuredApply;
    private sealed class ReplyStats
    {
        public long Received,Accepted,AcceptedSpeech,Rejected,Cancelled;
        public double QueueTotal,ActiveTotal;
        public long QueueN,ActiveN;
        public void Add(DecisionResult result,bool applied)
        {
            Received++;
            if(result.Error==null&&applied){Accepted++;if(result.Decision.Action=="speak"&&!string.IsNullOrWhiteSpace(result.Decision.Message))AcceptedSpeech++;}
            else {Rejected++;if(result.Error=="Cancelled")Cancelled++;}
            if(result.Timing is {} t)
            {
                if(double.IsFinite(t.QueueMilliseconds)&&t.QueueMilliseconds>=0){QueueTotal+=t.QueueMilliseconds;QueueN++;}
                if(t.ProviderMilliseconds is double ms&&double.IsFinite(ms)&&ms>=0){ActiveTotal+=ms;ActiveN++;}
            }
        }
        public object Receipt(string profile)=>new{profile,received=Received,accepted=Accepted,acceptedSpeech=AcceptedSpeech,rejected=Rejected,cancelled=Cancelled,
            queuedReads=QueueN,admissionMeanMs=QueueN>0?(double?)(QueueTotal/QueueN):null,providerReads=ActiveN,activeProviderMeanMs=ActiveN>0?(double?)(ActiveTotal/ActiveN):null};
    }
    private sealed record NextRunPlan(string Mode,string Output,int Seconds,int Warmup,int Cycles,int Ground,int Sun,int Seed,
        string BackgroundLoad,string? Setup=null,string? Snapshot=null,bool Headless=false,int Width=960,int Height=640,
        bool ExpectPreview=false,string? Backend=null,string? DirectSpecHash=null,string? SourceFingerprint=null,bool CancelInMeasurement=false);
    private sealed class FrameHistogram
    {
        private readonly long[] bins=new long[10001]; // 0.1 ms bins to one second; overflow is unknown.
        internal long Count {get;private set;}
        internal void Add(double ms){Count++;bins[Math.Min(bins.Length-1,(int)Math.Ceiling(Math.Min(1e6,Math.Max(ms,0))*10))]++;}
        internal double? Percentile(double fraction){long n=(long)Math.Ceiling(Count*fraction),sum=0;if(n==0)return null;
            for(int i=0;i<bins.Length;i++)if((sum+=bins[i])>=n)return i==bins.Length-1?null:i/10d;return null;}
    }
    private static string NextDigest<T>(T value)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value))).ToLowerInvariant();
    private static string NextAssemblyHash(System.Reflection.Assembly module)
    {
        // Godot can load managed assemblies from memory and return an empty Location.
        var moduleId=module.ManifestModule.ModuleVersionId;
        var candidates=new List<string>();
        if(!string.IsNullOrEmpty(module.Location))candidates.Add(module.Location);
        foreach(var config in new[]{"Debug","Release","ExportDebug","ExportRelease"})candidates.Add(ProjectSettings.GlobalizePath("res://.godot/mono/temp/bin/"+config+"/"+module.GetName().Name+".dll"));
        foreach(var path in candidates.Distinct())
        {
            if(!File.Exists(path))continue;
            using var file=File.OpenRead(path);
            using(var pe=new PEReader(file,PEStreamOptions.LeaveOpen)){var metadata=pe.GetMetadataReader();if(metadata.GetGuid(metadata.GetModuleDefinition().Mvid)!=moduleId)continue;}
            file.Position=0;return Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant();
        }
        throw new InvalidDataException("A matching on-disk build for the executing module MVID was not found. Rebuild before certifying.");
    }
    private static long? NextProcessBytes(){try{using var p=Process.GetCurrentProcess();return p.PrivateMemorySize64;}catch(PlatformNotSupportedException){return null;}catch(System.ComponentModel.Win32Exception){return null;}}
    private static object NextBoundary(GameplayAttemptCounter[] counts)=>counts.Select(c=>new{profile=NextDigest(c.Profile),c.Started,c.Finished,c.RetryStarted,c.HardFailures}).ToArray();
    private void ConfigureNextEnduranceFixture(string[] args)
    {
        const string prefix="--next-endurance=";
        string config=args.Single(a=>a.StartsWith(prefix,StringComparison.Ordinal))[prefix.Length..];
        if(!Path.IsPathFullyQualified(config)||!File.Exists(config)||new FileInfo(config).Length>32768)
            throw new InvalidDataException("Expected a small explicit private run plan.");
        // Preserve the actual WorldLibrary used by both the hub and world. Never store copied world/model data in the checkout.
        _p6FixtureRoot=Path.Combine(Path.GetDirectoryName(config)!,"native-library-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_p6FixtureRoot);_setupStore=new(Path.Combine(_p6FixtureRoot,"setups"));
    }
    private async Task RunNextEnduranceAsync(string[] args)
    {
        const string prefix="--next-endurance=";
        string config=Path.GetFullPath(args.Single(a=>a.StartsWith(prefix,StringComparison.Ordinal))[prefix.Length..]);
        if(new FileInfo(config).Length>32768)throw new InvalidDataException("Endurance setup is too large.");
        var plan=JsonSerializer.Deserialize<NextRunPlan>(await File.ReadAllTextAsync(config),
            new JsonSerializerOptions{PropertyNameCaseInsensitive=true,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow})??throw new InvalidDataException("Missing plan.");
        bool display=DisplayServer.GetName()!="headless";bool isLive=plan.Mode=="live";
        if(plan.Mode is not ("live" or "mock") || plan.Headless==display || (isLive && !display) || plan.ExpectPreview&&!display
           ||plan.Ground<1||plan.Sun<1||plan.Ground+plan.Sun>40||plan.Cycles is <1 or >5||plan.Warmup is <0 or >120
           ||!(plan.Seconds is >=5 and <=180 or >=1800 and <=7200)||plan.BackgroundLoad is not ("idle" or "shared" or "unknown")
           ||plan.Width is <320 or >7680||plan.Height is <240 or >4320)
            throw new InvalidDataException("Bad benchmark plan, unavailable display, or invalid live/headless combination.");
        if(!Path.IsPathFullyQualified(plan.Output)||Path.GetFullPath(plan.Output)==config)throw new InvalidDataException("Expected new absolute report path.");
        if(isLive && (plan.Snapshot==null||plan.Setup==null))throw new InvalidDataException("Explicit frozen setup and world copy are required for live inference.");
        if(!isLive && (plan.Snapshot!=null||plan.Setup!=null))throw new InvalidDataException("Synthetic lane cannot read private inputs.");
        if(plan.SourceFingerprint is not {Length:64} || !plan.SourceFingerprint.All(Uri.IsHexDigit))throw new InvalidDataException("A verified working-source fingerprint from the acceptance runner is required.");
        if(plan.CancelInMeasurement&&(isLive||display||plan.Cycles!=1))throw new InvalidDataException("Injected cancellation is restricted to one isolated mock/headless cycle.");
        string backend=plan.Backend??(isLive?"bionic":"mock");
        const string directPrefix="--llama-cpp-spec=";
        string? directPath=args.SingleOrDefault(a=>a.StartsWith(directPrefix,StringComparison.Ordinal))?[directPrefix.Length..];
        if((backend=="direct")!=(directPath!=null)||(!isLive&&backend!="mock")||(isLive&&backend is not ("bionic" or "direct")))
            throw new InvalidDataException("Backend selection mismatch; silent substitution forbidden.");
        if(directPath!=null)
        {
            if(!Path.IsPathFullyQualified(directPath)||new FileInfo(directPath).Length>1_048_576)
                throw new InvalidDataException("A verified integrated direct adapter and explicit local spec are required.");
            using var spec=File.OpenRead(directPath);
            if(!string.Equals(Convert.ToHexString(SHA256.HashData(spec)),plan.DirectSpecHash,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Direct runtime spec changed.");
        }
        else if(plan.DirectSpecHash!=null)throw new InvalidDataException("Unexpected direct-sidecar digest.");
        var encoding=new JsonSerializerOptions{PropertyNamingPolicy=JsonNamingPolicy.CamelCase};
        using var output=new StreamWriter(new FileStream(plan.Output,FileMode.CreateNew,System.IO.FileAccess.Write,FileShare.Read));
        long seq=0;void Row(string kind,object data){output.WriteLine(JsonSerializer.Serialize(new{version=1,seq=++seq,kind,data},encoding));output.Flush();}
        var wall=Stopwatch.StartNew();
        GetWindow().ContentScaleAspect=Window.ContentScaleAspectEnum.Expand;
        long delivered=0;Guid? activeCopy=null;bool closeAttempted=false;
        async Task Frame()=>await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        try
        {
            WorldSave snapshot;ModelProfile[] profiles;
            if(isLive)
            {
                if(!Path.IsPathFullyQualified(plan.Snapshot!)||!Path.IsPathFullyQualified(plan.Setup!))throw new InvalidDataException("Use fully qualified private copies.");
                snapshot=await Task.Run(()=>SqliteWorldStore.Load(plan.Snapshot!));
                var setup=NamedSetupStore.ReadExport(plan.Setup!);
                profiles=ModelConfigurationStore.NormalizeAndValidate(snapshot.ModelProfiles??throw new InvalidDataException("Missing exact saved profiles."));
                if(!profiles.SequenceEqual(setup.Profiles)||snapshot.Settings.Minds!=setup.Minds||snapshot.Settings.Mode!="real"||snapshot.Settings.Seed!=plan.Seed
                    ||snapshot.Settings.DecisionIntervalSeconds!=setup.DecisionIntervalSeconds||snapshot.Settings.MaxConversationParticipants!=setup.MaxConversationParticipants)
                    throw new InvalidDataException("Frozen world and setup differ.");
            }
            else
            {
                var settings=new WorldSettings{Seed=plan.Seed,Mode="mock",StartWithEgg=false,InitialPopulation=plan.Ground+plan.Sun,PopulationCap=plan.Ground+plan.Sun,
                    GroundPopulationCap=plan.Ground,SunPopulationCap=plan.Sun,AutosaveEnabled=false,VoiceVolume=0};
                profiles=ModelConfigurationStore.NormalizeAndValidate([new(){RegistryId="ground-default",ApiModelId="bench-mock-ground",MaxFrongs=plan.Ground},new(){RegistryId="sun-default",ApiModelId="bench-mock-sun",MaxFrongs=plan.Sun}]);
                snapshot=WorldSnapshots.Capture(new SimulationWorld(settings)) with{ModelProfiles=profiles};
            }
            var worldId=snapshot.SaveId??Guid.NewGuid().ToString("N");
            if(!Guid.TryParseExact(worldId,"N",out var copyId))throw new InvalidDataException("Invalid fixture identity.");
            var restored=WorldSnapshots.Restore(snapshot);
            if(restored.Creatures.Count(f=>!f.IsDead&&f.Species=="ground")!=plan.Ground||restored.Creatures.Count(f=>!f.IsDead&&f.Species=="sun")!=plan.Sun)
                throw new InvalidDataException("Actual mixed population differs from requested.");
            var fingerprint=SetupFingerprint.Compute(profiles,snapshot.Settings.Minds);
            Row("header",new{evidenceRevision=3,v004WindowAccounting=1,sourceFingerprint=plan.SourceFingerprint,assemblySha256=NextAssemblyHash(typeof(FrongletApp).Assembly),
                coreAssemblySha256=NextAssemblyHash(typeof(SimulationWorld).Assembly),selectedProfiles=profiles.Select(p=>NextDigest(p.RegistryId)).Order().ToArray(),
                plan.Mode,backend,directSpecSha256=plan.DirectSpecHash,synthetic=!isLive,rendered=display,plan.Seconds,plan.Warmup,plan.Cycles,plan.Ground,plan.Sun,plan.BackgroundLoad,
                plan.ExpectPreview,setupFingerprint=fingerprint,inputFingerprint=NextDigest(snapshot),plan.Width,plan.Height,
                version=Engine.GetVersionInfo()["string"].AsString(),renderer=display?RenderingServer.GetCurrentRenderingMethod().ToString():null,
                graphicsScope="Godot tracked only; excludes external runtime",deviceWideVram=(long?)null});
            for(int cycle=1;cycle<=plan.Cycles;cycle++)
            {
                // A fresh library directory is bound in _Ready; no owner database is updated. Every cycle uses the same initial world bytes.
                GD.Print($"FRONGLET_NEXT_CYCLE_BEGIN {cycle}");
                await Task.Run(()=>_library.Save(worldId,"Endurance fixture",snapshot,profiles));
                activeCopy=copyId;
                using(LocalInferenceProvider.StartGameplayBenchmarkScope()){await LoadWorldAsync(worldId);}
                if(!_started||!_modelReady||_cognition==null||(_provider is MockInferenceProvider)==isLive||!_profiles.SequenceEqual(profiles))
                    throw new InvalidOperationException("Mode, readiness or saved profile not verified.");
                if(display&&RenderingServer.GetCurrentRenderingMethod().ToString()!="forward_plus")throw new InvalidOperationException("Rendered endurance requires actual Forward+.");
                string observedBackend=_provider is MockInferenceProvider?"mock":_directLlamaFleet!=null?"direct":"bionic";
                if(observedBackend!=backend)throw new InvalidOperationException("Actual loaded backend differs from explicit selection.");
                var born=wall.Elapsed.TotalSeconds;
                while(wall.Elapsed.TotalSeconds-born<plan.Warmup)await Frame();
                await Frame();
                if(display)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                int? imageW=null,imageH=null;
                if(display){using var image=GetViewport().GetTexture().GetImage()??throw new InvalidOperationException("No framebuffer image.");imageW=image.GetWidth();imageH=image.GetHeight();}
                if(display&&(imageW!=plan.Width||imageH!=plan.Height))throw new InvalidOperationException("Actual framebuffer differs from the requested size.");
                if(_view.Hd2dActive!=plan.ExpectPreview)throw new InvalidOperationException("Requested view not active after warmup.");
                if(_world==null)throw new InvalidOperationException("No active world after warmup.");
                var frames=new FrameHistogram();var guard=new V004StabilityGuard();double start=wall.Elapsed.TotalSeconds,prev=start,next=0,sim=_world.Time;delivered=0;
                long frozenKnown=0;
                var sessionTotals=new Dictionary<Guid,int>();
                foreach(var c in _world.Conversations)sessionTotals[c.Id]=c.Lines.Count(l=>l.Delivery=="delivered");
                var live=_provider as LocalInferenceProvider;var activeProfiles=new HashSet<string>();double nextObservation=0;
                long complete0=live?.Completed??0;
                var boundary0=live?.ReadGameplayAttemptCounters();
                var replies=profiles.ToDictionary(p=>p.RegistryId,_=>new ReplyStats());
                long? directPosts0=_directLlamaFleet?.Receipts.Sum(r=>r.Dispatched);
                var usage0=(Input:live?.InputTokens,Output:live?.TotalOutputTokens,Reasoning:live?.ReasoningTokens);
                long? inconsistentUsage0=live?.WarningReasons.GetValueOrDefault("InconsistentReasoningUsage");
                _v004MeasuredApply=(r,a)=>replies[r.Context.ModelProfile].Add(r,a);
                static long? Delta(long? a,long? b)=>a.HasValue&&b.HasValue&&b.Value>=a.Value?b-a:null;
                Row("window",new{cycle,observedBackend,actualPresentation=_view.Hd2dActive?"hd2d":"original-2d",requestBoundary=boundary0==null?null:NextBoundary(boundary0),imageW,imageH,canvasWidth=GetViewportRect().Size.X,canvasHeight=GetViewportRect().Size.Y,
                    internalWidth=_view.Hd2dScene?.InternalSize.X,internalHeight=_view.Hd2dScene?.InternalSize.Y,preview=_view.Hd2dActive,simStart=sim});
                while(wall.Elapsed.TotalSeconds-start<plan.Seconds)
                {
                    await Frame();double now=wall.Elapsed.TotalSeconds;frames.Add((now-prev)*1000);prev=now;
                    if(plan.CancelInMeasurement&&now-start>=.5)throw new OperationCanceledException("Deliberate disposable cancellation test.");
                    if(_view.Hd2dActive!=plan.ExpectPreview||!_started||_paused||_menu.Visible||_cognition.PeakPermits>_cognition.PermitLimit)throw new InvalidOperationException("View, motion or permit contract no longer matches.");
                    if(live!=null&&now-start>=nextObservation&&activeProfiles.Count<profiles.Length)
                    {
                        nextObservation=now-start+.1;
                        foreach(var a in live.ObserveGameplaySoakTelemetry().Http)if(a.Active>0)activeProfiles.Add(a.Profile);
                    }
                    if(now-start>=next)
                    {
                        next+=5;
                        // Sampled session observations are deliberately a lower bound, not all generated/delivered lines.
                        foreach(var s in _world.Conversations){int n=s.Lines.Count(l=>l.Delivery=="delivered");int before=sessionTotals.GetValueOrDefault(s.Id);delivered+=Math.Max(0,n-before);sessionTotals[s.Id]=n;}
                        foreach(var id in sessionTotals.Keys.Where(id=>!_world.Conversations.Any(s=>s.Id==id)).ToArray())sessionTotals.Remove(id);
                        var freeMiB=PlayCalibration.ObservePc().AvailableRamMiB;
                        var privateBytes=NextProcessBytes();
                        if(isLive&&guard.Observe(now-start,live!.Completed,_cognition.Pending+_cognition.Active,freeMiB,privateBytes) is {} stop)
                            throw new InvalidOperationException("Stability stop: "+stop);
                        if(isLive&&live!.ReadGameplayAttemptCounters().Any(c=>c.HardFailures>0))throw new InvalidOperationException("Context/KV failure; stop window before escalating.");
                        var graphics=_graphicsMemory.SampleNow();
                        if(graphics.Available)frozenKnown++;var providerSample=live?.ObserveGameplaySoakTelemetry();
                        Row("sample",new{cycle,elapsed=now-start,simSeconds=_world.Time-sim,alive=_world.Creatures.Count(x=>!x.IsDead),_cognition.ActivePermits,_cognition.PeakPermits,
                            _cognition.PermitLimit,_cognition.Active,_cognition.Pending,_cognition.PeakPending,oldestQueueAgeMs=(double?)null,
                            availablePhysicalMiB=freeMiB,processPrivateBytes=privateBytes,externalModelAllocationBytes=(long?)null,managedHeapBytes=GC.GetTotalMemory(false),gen2Collections=GC.CollectionCount(2),socialPlanCacheEntries=providerSample?.SocialPlanCacheEntries,graphicsBytes=graphics.Available?(ulong?)graphics.TotalBytes:null,
                            deviceWideVram=(ulong?)null,graphicsObserved=graphics.Available,attempts=live?.HttpRequests,completed=live?.Completed,retries=live?.Retries,inputTokens=live?.HttpRequests>0?live.InputTokens:null,outputTokens=live?.HttpRequests>0?live.TotalOutputTokens:null,
                            reasoningTokens=live?.HttpRequests>0?live.ReasoningTokens:null,visibleTokens=live?.HttpRequests>0?live.VisibleOutputTokens:null,activeGenerationMs=(double?)null,deliveredLowerBound=delivered});
                    }
                }
                _v004MeasuredApply=null;
                double elapsed=wall.Elapsed.TotalSeconds-start;
                var inputDelta=Delta(usage0.Input,live?.InputTokens);var outputDelta=Delta(usage0.Output,live?.TotalOutputTokens);
                var reasoningDelta=Delta(usage0.Reasoning,live?.ReasoningTokens);
                var inconsistentUsage=Delta(inconsistentUsage0,live?.WarningReasons.GetValueOrDefault("InconsistentReasoningUsage"));
                long acceptedSpeech=replies.Values.Sum(r=>r.AcceptedSpeech);
                long? totalTokens=inputDelta+outputDelta;
                var boundary1=live?.ReadGameplayAttemptCounters();
                if(boundary1!=null&&boundary1.Any(b=>b.HardFailures!=0))throw new InvalidOperationException("Context/KV capacity failure during readiness, warmup or measurement.");
                long? dispatched=boundary0==null||boundary1==null?null:boundary1.Sum(b=>b.Started)-boundary0.Sum(b=>b.Started);
                bool both=boundary0!=null&&boundary1!=null&&boundary1.All(b=>{var before=boundary0.Single(x=>x.Profile==b.Profile);return b.Started>before.Started&&b.Finished>before.Finished;});
                if(_world.Time<=sim||_world.Creatures.All(f=>f.IsDead)||isLive&&(live==null||live.Completed-complete0<1||!both))
                    throw new InvalidOperationException("No moving/live workload established, on both selected profiles, or all actors died.");
                var beforeClose=_world.Time;PauseForInterface();var known=WorldSnapshots.Capture(_world);
                Row("measured",new{cycle,applicationDecisions=replies.OrderBy(p=>p.Key).Select(p=>p.Value.Receipt(NextDigest(p.Key))).ToArray(),
                    acceptedSpeech,nativeGenerationPosts=Delta(directPosts0,_directLlamaFleet?.Receipts.Sum(r=>r.Dispatched)),measuredInputTokens=inputDelta,measuredOutputTokens=outputDelta,measuredReasoningTokens=reasoningDelta,measuredInconsistentReasoningUsages=inconsistentUsage,
                    // All workload tokens in window / actually applied visible speak actions; not causal attribution to a single request.
                    workloadTokensPerAcceptedSpeech=acceptedSpeech>0&&totalTokens.HasValue&&inconsistentUsage==0?(double?)totalTokens.Value/acceptedSpeech:null,monetaryCostPerAcceptedSpeech=(double?)null,
                    actualPresentation=_view.Hd2dActive?"hd2d":"original-2d",requestBoundary=boundary1==null?null:NextBoundary(boundary1),observedProfileDigests=activeProfiles.Select(id=>NextDigest(id)).Order().ToArray(),seconds=elapsed,simulatedSeconds=beforeClose-sim,frames=frames.Count,p50LoopMs=frames.Percentile(.5),p95LoopMs=frames.Percentile(.95),
                    p99LoopMs=frames.Percentile(.99),rendered=display,frameTimesAreGpuTimes=false,deliveredLowerBound=delivered,validGraphicsSamples=frozenKnown,
                    measuredHttpAttempts=dispatched,measuredCompleted=live==null?(long?)null:live.Completed-complete0,profilesObservedInFlight=live==null?(int?)null:activeProfiles.Count});
                closeAttempted=true;ReturnToHub();
                double until=wall.Elapsed.TotalSeconds+120;
                while((_entry!=null||_interfaceBusy)&&wall.Elapsed.TotalSeconds<until)await Frame();
                if(_entry!=null||_world!=null||_cognition!=null||_worldBackendLock!=null||!_hub.Visible||_interfaceBusy)
                    throw new InvalidOperationException("Ordinary return/cleanup unresolved; do not retry automatically.");
                bool hubProviderDetached=_provider==null;
                if(!hubProviderDetached)throw new InvalidOperationException("Hub still holds the retired world's inference provider.");
                var copy=await Task.Run(()=>_library.Load(worldId));
                if(copy.World.Time!=beforeClose||!copy.Profiles.SequenceEqual(profiles)||copy.World.RandomState!=known.RandomState||
                    !copy.World.Creatures.Select(f=>f.Id).SequenceEqual(known.Creatures.Select(f=>f.Id)))throw new InvalidDataException("Saved time, actors, RNG or profiles differ after hub return.");
                activeCopy=null;closeAttempted=false;GD.Print($"FRONGLET_NEXT_CYCLE_END {cycle}");
                var drained=live?.ReadGameplayAttemptCounters();
                if(drained!=null&&drained.Any(b=>b.HardFailures!=0||b.Started!=b.Finished))throw new InvalidOperationException("Client reads still outstanding, or hard capacity failure during drain.");
                Row("retired",new{cycle,requestBoundary=drained==null?null:NextBoundary(drained),worldReturnedToHub=true,schedulerGone=true,hubProviderDetached,clientLockReleased=true,saveReload=true,untrackedServerActivity=(bool?)null});
            }
            Row("footer",new{success=true,complete=true,plan.Cycles});GD.Print("FRONGLET_NEXT_NATIVE_ENDURANCE_OK");GetTree().Quit();
        }
        catch(Exception ex)
        {
            _v004MeasuredApply=null;
            // Do not print raw profile, speech, model file, or private snapshot fields to the shareable report.
            Row("failure",new{error=ex.GetType().Name,complete=false,worldMayNeedCleanup=activeCopy.HasValue,hubProviderDetached=_world==null&&_entry==null&&_hub.Visible?(bool?)(_provider==null):null});GD.PushWarning("Next endurance stopped: "+ex.Message);
            if(plan.CancelInMeasurement&&ex is OperationCanceledException&&!closeAttempted&&_cognition!=null)
            {
                closeAttempted=true;ReturnToHub();double deadline=wall.Elapsed.TotalSeconds+120;
                while((_entry!=null||_interfaceBusy)&&wall.Elapsed.TotalSeconds<deadline)await Frame();
                bool hubProviderDetached=_provider==null;
                bool retired=hubProviderDetached&&_entry==null&&_world==null&&_cognition==null&&_worldBackendLock==null&&_hub.Visible&&!_interfaceBusy;
                Row("negative_cleanup",new{expected="cancel-in-measurement",observed=retired,hubProviderDetached,scope="mock-client-hub",borrowedTermination=false});
                Row("footer",new{success=false,complete=false,canceled=true});GetTree().Quit(retired?3:1);return;
            }
            if(!closeAttempted&&_cognition!=null){try{await _cognition.DisposeAsync();_cognition=null!;}catch{GD.PushWarning("Unresolved scheduler drain; preserving owned lease for review.");}}
            if(!closeAttempted&&_cognition==null&&_worldBackendLock!=null){var unresolved=await ReleaseWorldModelsAsync();if(unresolved!=null)GD.PushWarning("Model cleanup unresolved.");}
            GetTree().Quit(1);
        }
    }
}
