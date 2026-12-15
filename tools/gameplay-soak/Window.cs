using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
using Fronglet.Inference;
using Fronglet.Simulation;

namespace Fronglet.GameplaySoak;

// Only the simulation thread calls Enqueue/Taken. No historical request-ID list.
internal sealed class RequestTracker
{
    internal sealed record Entry(Guid Actor,string Profile,long Timestamp,string Phase,bool Summary,bool Meditation,bool Conversation,bool Planning);
    internal readonly Dictionary<Guid,Entry> Outstanding=[];
    internal string Phase="warmup";
    internal long Queued,Taken;
    internal readonly Dictionary<string,long> QueuedByProfile=[];
    internal int Peak;
    internal void Enqueue(DecisionContext c)
    {
        if(Outstanding.Values.Any(e=>e.Actor==c.CreatureId)||!Outstanding.TryAdd(c.RequestId,new(c.CreatureId,c.ModelProfile,Stopwatch.GetTimestamp(),Phase,c.SummaryMode,c.MeditationMode,c.ConversationMode,c.PlanSocialTurn)))throw new InvalidOperationException("Duplicate outstanding actor/request.");
        Queued++;QueuedByProfile[c.ModelProfile]=QueuedByProfile.GetValueOrDefault(c.ModelProfile)+1;Peak=Math.Max(Peak,Outstanding.Count);
        if(Outstanding.Count>40)throw new InvalidOperationException("Outstanding actor bound exceeded.");
    }
    internal Entry Take(DecisionResult r)
    {
        if(!Outstanding.Remove(r.Context.RequestId,out var e)||e.Actor!=r.Context.CreatureId||e.Profile!=r.Context.ModelProfile)throw new InvalidOperationException("Unmatched result.");
        Taken++;return e;
    }
}
internal sealed class Window(SimulationWorld world,CognitionScheduler scheduler,LocalInferenceProvider? provider,Report report,int cycle,LabMetrics warm,LabMetrics measured,LabMetrics after,RequestTracker tracker,bool live)
{
    private readonly Stopwatch _wall=Stopwatch.StartNew();
    private readonly Dictionary<string,long> _outcomes=[];
    private readonly ConcurrentBag<GpuSample> _gpu=[];
    private readonly ConcurrentBag<string> _gpuErrors=[];
    private string _phase="warmup";
    private double _distance,_discardedWall,_physicsMs,_sampleMs,_tickMaxMs;
    private long _steps,_applied,_crossed,_summaryApplied,_conversationApplied,_meditationApplied;
    private int _maxGroup,_maxTalkers,_maxRoute;
    private bool _measurementEnded;
    private readonly Dictionary<Guid,int> _deliveredByActiveSession=[];
    private long _observedDelivered,_observedGroupDelivered,_observedPairDelivered;
    private double _simStart=world.Time;
    private long _startAllocated=GC.GetTotalAllocatedBytes(false);
    private int _sampleCount;
    internal void Consume(bool afterWindow=false)
    {
        while(scheduler.TryTake(out var result)&&result!=null)
        {
            var e=tracker.Take(result);
            string phase=afterWindow?"drain":_phase;
            if(e.Phase!=phase)_crossed++;
            bool applied=!afterWindow&&world.Apply(result);
            string outcome=afterWindow?"not_applied_after_window":world.CognitionDiagnostics.LastOrDefault()?.Outcome??"unknown";
            if(!afterWindow&&applied){_applied++;if(e.Summary)_summaryApplied++;if(e.Meditation)_meditationApplied++;if(e.Conversation)_conversationApplied++;}
            string key=phase+":"+(afterWindow?result.Error??"completed_not_applied":applied?"applied":outcome.StartsWith("stale",StringComparison.Ordinal)?outcome:result.Error??"engine_rejected");
            _outcomes[key]=_outcomes.GetValueOrDefault(key)+1;
            (afterWindow?after:_phase=="warmup"?warm:measured).Decision(result,applied,outcome,Stopwatch.GetElapsedTime(e.Timestamp).TotalMilliseconds);
        }
    }
    internal async Task Measure(int seconds,string phase,CancellationToken token)
    {
        _phase=phase;tracker.Phase=phase;
        if(_steps==0)foreach(var c in world.Conversations)_deliveredByActiveSession[c.Id]=c.Lines.Count(l=>l.Delivery=="delivered");
        double start=_wall.Elapsed.TotalSeconds,initialSim=world.Time,last=start,nextSample=start,accumulator=0,stepsBefore=_steps,discardedBefore=_discardedWall;
        using var gpuStop=new CancellationTokenSource(TimeSpan.FromSeconds(seconds+10));
        Task? gpuTask=live?ProcessObservation.GpuAsync(_wall,_gpu,_gpuErrors,gpuStop.Token):null;
        report.Row("window_start",new{cycle,phase,wallSeconds=start,simSeconds=initialSim,crossingOutstanding=tracker.Outstanding.Count,requestedSeconds=seconds});
        try
        {
            while(_wall.Elapsed.TotalSeconds-start<seconds)
            {
                token.ThrowIfCancellationRequested();var tick=Stopwatch.StartNew();double now=_wall.Elapsed.TotalSeconds,delta=Math.Max(0,now-last);last=now;
                double usable=Math.Min(delta,.25);_discardedWall+=delta-usable;
                Consume();
                // Physical simulation continues while inference is in flight. Presentation uses wall time.
                world.AdvanceConversationPresentation(usable);
                // Observe actual delivery markers while sessions are present, never infer speech from model responses.
                foreach(var session in world.Conversations)
                {
                    int n=session.Lines.Count(l=>l.Delivery=="delivered");int previous=_deliveredByActiveSession.GetValueOrDefault(session.Id);
                    if(n>previous){_observedDelivered+=n-previous;if(session.Participants.Count>2)_observedGroupDelivered+=n-previous;else if(session.Participants.Count==2)_observedPairDelivered+=n-previous;}
                    _deliveredByActiveSession[session.Id]=n;
                }
                foreach(var id in _deliveredByActiveSession.Keys.Where(id=>!world.Conversations.Any(c=>c.Id==id)).ToArray())_deliveredByActiveSession.Remove(id);
                accumulator+=usable*world.Settings.SimulationSpeed;
                while(accumulator>=.05)
                {
                    world.Step(.05f,false);_steps++;accumulator-=.05;
                    foreach(var f in world.Creatures)if(!f.IsDead)_distance+=Vector2.Distance(f.Position,f.PreviousPosition);
                }
                world.QueueDecisions(scheduler);
                if(scheduler.PeakPermits>scheduler.PermitLimit||tracker.Outstanding.Count>40||world.Creatures.Count>40||world.ActiveTalkers>world.Settings.Minds.ActiveTalkers)throw new InvalidOperationException("Simulation/permit/actor cap exceeded.");
                if(world.Creatures.Any(f=>f.ModelProfile!=f.Species+"-default"||!float.IsFinite(f.Health)||!float.IsFinite(f.Position.X)||!float.IsFinite(f.Position.Y)||!f.IsDead&&!world.CanWalk(f.Position)||f.SocialEpisodes.Count>128||f.EventJournal.Count>160||f.RecentOwnSpeech.Count>24||f.Perceptions.Count>24||f.MemoryTermIndex.Count>512))throw new InvalidDataException("Invalid physical, species or bounded memory state.");
                _maxGroup=Math.Max(_maxGroup,world.Conversations.Select(c=>c.Participants.Count).DefaultIfEmpty().Max());_maxTalkers=Math.Max(_maxTalkers,world.ActiveTalkers);_maxRoute=Math.Max(_maxRoute,world.Creatures.Select(f=>f.Route.Count).DefaultIfEmpty().Max());
                tick.Stop();_physicsMs+=tick.Elapsed.TotalMilliseconds;_tickMaxMs=Math.Max(_tickMaxMs,tick.Elapsed.TotalMilliseconds);
                if(now>=nextSample){Sample("periodic");nextSample=now+5;}
                if(world.Creatures.All(f=>f.IsDead))throw new InvalidOperationException("All actors dead: endurance window ended early.");
                if(measured.HardCapacityFailure!=null||warm.HardCapacityFailure!=null)throw new InvalidOperationException("Observed hard capacity failure.");
                await Task.Delay(20,token);
            }
            Consume();if(phase=="measurement")_measurementEnded=true;
        }
        finally
        {
            gpuStop.Cancel();if(gpuTask!=null)try{await gpuTask;}catch(Exception e){_gpuErrors.Add(e.GetType().Name);}
            Sample("window_end");
            double elapsed=_wall.Elapsed.TotalSeconds-start;
            report.Row("window_end",new{cycle,phase,wallSeconds=elapsed,simulatedSeconds=world.Time-initialSim,timeDilation=(world.Time-initialSim)/elapsed,steps=_steps-stepsBefore,discardedWallSeconds=_discardedWall-discardedBefore,remainingAccumulatorSeconds=accumulator,pendingAtBoundary=tracker.Outstanding.Count});
        }
    }
    private void Sample(string stage)
    {
        var overhead=Stopwatch.StartNew();
        var observation=provider?.ObserveGameplaySoakTelemetry();
        if(observation!=null&&observation.SocialPlanCacheEntries>512)throw new InvalidOperationException("Social plan cache cap exceeded.");
        report.Row("sample",new{cycle,phase=_phase,stage,wallSeconds=_wall.Elapsed.TotalSeconds,simSeconds=world.Time-_simStart,
            scheduler=new{scheduler.Pending,scheduler.Active,scheduler.ActivePermits,scheduler.PermitLimit,scheduler.PeakPermits,scheduler.PeakPending,outstanding=tracker.Outstanding.Count,tracker.Queued,tracker.Taken,queuedByProfile=tracker.QueuedByProfile,outstandingByProfile=tracker.Outstanding.Values.GroupBy(e=>e.Profile).ToDictionary(g=>g.Key,g=>g.Count()),worldPending=world.Creatures.Count(f=>f.PendingRequest.HasValue)},provider=observation,
            http=provider==null?null:new{provider.HttpRequests,provider.DiscoveryRequests,provider.Completed,provider.Failed,provider.Retries,provider.SocialPlanRequests,provider.InputTokens,provider.TotalOutputTokens,provider.ReasoningTokens,provider.VisibleOutputTokens},
            memory=ProcessObservation.Capture(),allocatedBytesSinceCycleStart=GC.GetTotalAllocatedBytes(false)-_startAllocated,
            world=new{population=world.Creatures.Count,living=world.Creatures.Count(f=>!f.IsDead),ground=world.Creatures.Count(f=>!f.IsDead&&f.Species=="ground"),sun=world.Creatures.Count(f=>!f.IsDead&&f.Species=="sun"),world.ActiveTalkers,pairs=world.Conversations.Count(c=>c.Participants.Count==2),groups=world.Conversations.Count(c=>c.Participants.Count>2),talking=world.Conversations.Count(c=>c.Phase=="talk"),observedDeliveredLowerBound=_observedDelivered,observedPairDeliveredLowerBound=_observedPairDelivered,observedGroupDeliveredLowerBound=_observedGroupDelivered,deliveredLinesRetained=world.Conversations.Sum(c=>c.Lines.Count(l=>l.Delivery=="delivered")),routes=world.Creatures.Count(f=>f.Route.Count>0),routePoints=world.Creatures.Sum(f=>f.Route.Count),distance=_distance,foodSupply=world.FoodSupplyForDiagnostics(),foodConsumed=world.FoodConsumedForDiagnostics,foodProduced=world.FoodProducedForDiagnostics,world.RejectedActions,actors=world.Creatures.Select(f=>new{f.Id,f.Species,f.ModelProfile,x=f.Position.X,y=f.Position.Y,f.Hunger,f.Energy,f.Health,f.Action,f.IsDead,route=f.Route.Count,memories=f.Memories.Count,episodes=f.SocialEpisodes.Count,journal=f.EventJournal.Count,perceptions=f.Perceptions.Count,ownSpeech=f.RecentOwnSpeech.Count,termCache=f.MemoryTermIndex.Count,f.MeditationCount}),timber=world.TimberTotals()},
            totalApplied=_applied,summaryApplied=_summaryApplied,conversationApplied=_conversationApplied,meditationApplied=_meditationApplied,steps=_steps,discardedWallSeconds=_discardedWall});
        while(_gpu.TryTake(out var gpu))report.Row("gpu",new{cycle,phase=_phase,sample=gpu,sampleUtc=DateTimeOffset.UtcNow-TimeSpan.FromSeconds(Math.Max(0,_wall.Elapsed.TotalSeconds-gpu.ElapsedSeconds)),scope="device-wide, not per-game or simultaneous prediction evidence"});
        while(_gpuErrors.TryTake(out var error))report.Row("gpu_status",new{cycle,phase=_phase,error});
        overhead.Stop();_sampleMs+=overhead.Elapsed.TotalMilliseconds;_sampleCount++;
    }
    internal void Censor()
    {
        report.Row("measurement_boundary",new{cycle,measurementCompleted=_measurementEnded,censored=tracker.Outstanding.Select(p=>new{requestId=p.Key,p.Value.Actor,p.Value.Profile,p.Value.Phase,ageMs=Stopwatch.GetElapsedTime(p.Value.Timestamp).TotalMilliseconds,stage=scheduler.RequestStage(p.Key)}),scheduler.Pending,scheduler.Active,scheduler.ActivePermits});
    }
    internal void Unresolved()
    {
        report.Row("undrained",new{cycle,scheduler.Pending,scheduler.Active,scheduler.ActivePermits,outstanding=tracker.Outstanding.Count,provider=provider?.ObserveGameplaySoakTelemetry(),releaseAuthorized=false});
    }
    internal void Finish()
    {
        _phase="drain";Sample("drained_retained_state");
        bool accounting=tracker.Queued==tracker.Taken&&tracker.Outstanding.Count==0&&scheduler.Pending==0&&scheduler.Active==0&&scheduler.ActivePermits==0;
        // One explicit in-memory v3 round-trip after drain, not per frame and not an owner save write.
        var checkpointWatch=Stopwatch.StartNew();var before=WorldSnapshots.Capture(world);var restore=WorldSnapshots.Restore(before);var post=WorldSnapshots.Capture(restore);checkpointWatch.Stop();
        bool parity=before.Time==post.Time&&before.RandomState==post.RandomState&&before.Creatures.Select(f=>new{f.Id,f.Species,f.ModelProfile,f.Hunger,f.Energy,f.Health}).SequenceEqual(post.Creatures.Select(f=>new{f.Id,f.Species,f.ModelProfile,f.Hunger,f.Energy,f.Health}))&&before.Foods.SequenceEqual(post.Foods)&&world.TimberTotals()==restore.TimberTotals()&&Math.Abs(world.FoodSupplyForDiagnostics()-restore.FoodSupplyForDiagnostics())<.001&&world.Creatures.Select(f=>(f.Id,f.Memories.Count,f.SocialEpisodes.Count,f.EventJournal.Count,f.MeditationCount)).SequenceEqual(restore.Creatures.Select(f=>(f.Id,f.Memories.Count,f.SocialEpisodes.Count,f.EventJournal.Count,f.MeditationCount)));
        parity=parity&&world.Inventory.OrderBy(p=>p.Key).SequenceEqual(restore.Inventory.OrderBy(p=>p.Key))
            &&world.DroppedItems.Select(x=>new{x.Id,x.Kind,x.Quantity,x.Position}).SequenceEqual(restore.DroppedItems.Select(x=>new{x.Id,x.Kind,x.Quantity,x.Position}))
            &&world.Buildings.Count==restore.Buildings.Count&&world.Buildings.Zip(restore.Buildings).All(p=>p.First.Id==p.Second.Id&&p.First.Stock.OrderBy(x=>x.Key).SequenceEqual(p.Second.Stock.OrderBy(x=>x.Key)))
            &&world.Creatures.Zip(restore.Creatures).All(p=>p.First.Position==p.Second.Position&&p.First.IsDead==p.Second.IsDead&&p.First.Memories.SequenceEqual(p.Second.Memories)&&p.First.SocialEpisodes.SequenceEqual(p.Second.SocialEpisodes)&&p.First.EventJournal.SequenceEqual(p.Second.EventJournal)&&p.First.RecentOwnSpeech.SequenceEqual(p.Second.RecentOwnSpeech)&&p.First.PersonalInventory.Items.SequenceEqual(p.Second.PersonalInventory.Items));
        var local=provider?.ObserveGameplaySoakTelemetry();
        var warmRows=warm.Snapshot();var measuredRows=measured.Snapshot();var afterRows=after.Snapshot();
        var hardFailure=CapacityLabPolicy.CapacityFailure(warmRows.Concat(measuredRows).Concat(afterRows));
        report.Row("cycle_summary",new{cycle,measurementCompleted=_measurementEnded,accounting,roundTripSelectedFields=parity,tracker.Queued,tracker.Taken,tracker.Peak,queuedByProfile=tracker.QueuedByProfile,crossedPhaseResults=_crossed,outcomes=_outcomes,maxGroup=_maxGroup,maxTalkers=_maxTalkers,maxRoute=_maxRoute,distance=_distance,observedDeliveredLowerBound=_observedDelivered,observedPairDeliveredLowerBound=_observedPairDelivered,observedGroupDeliveredLowerBound=_observedGroupDelivered,checkpointMs=checkpointWatch.Elapsed.TotalMilliseconds,hardFailure,steps=_steps,physicsAndQueueMs=_physicsMs,maxTickMs=_tickMaxMs,sampleAndFlushMs=_sampleMs,samples=_sampleCount,provider=local,metricsAtCompletionPhase=new{warmup=warmRows,measurement=measuredRows,drain=afterRows},tokenInterpretation="Known subtotals and covered/dispatched attempts; missing = dispatched minus covered. Attempts attributed by completion phase, not start; drain results never applied. Percentiles null when sample cap exceeded.",gpuStatus=live?"see timestamped gpu/gpu_status rows; absent is unknown":"synthetic: not measured"});
        if(hardFailure!=null)throw new InvalidDataException("Observed hard capacity failure: "+hardFailure);
        if(!accounting||!parity||local is {TrackedRequests:>0}||local?.Http.Any(h=>h.Active!=0)==true)throw new InvalidDataException("Drain/result or selected snapshot parity failure.");
    }
}
