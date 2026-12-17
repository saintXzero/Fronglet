using System.Diagnostics;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Simulation;

// Private, explicit evaluation only; never alters an owner setup or opens a world library.
internal static class StateHallEvaluation
{
    private static object Usage(LocalInferenceProvider p)=>new{p.Completed,p.Failed,p.HttpRequests,p.DiscoveryRequests,p.Retries,p.SocialPlanRequests,p.ReportedInputTokens,p.OutputTokens,p.InputTokens,p.TotalOutputTokens,p.ReasoningTokens,p.VisibleOutputTokens};
    private sealed class RunContext(Action<object> row,NamedModelSetup setup,CancellationToken stop)
    {
        public Action<object> Row=>row;
        public NamedModelSetup Setup=>setup;
        public CancellationToken Stop=>stop;
        public bool SafeToRelease=true;
        public CognitionScheduler Scheduler(LocalInferenceProvider provider,Action<DecisionContext>? queued=null)=>new(provider,Setup.Minds.InferencePermits,8,Setup.Profiles.Max(p=>p.RequestTimeoutSeconds)*(Setup.Minds.Planning=="off"?4:6)+15){DecisionQueued=queued};
        public async Task Drain(CognitionScheduler scheduler)
        {
            await scheduler.DisposeAsync();SafeToRelease=true;
        }
        public LocalInferenceProvider Provider(string run,bool baseline=false,int? seed=null,Action<PromptAttempt>? attemptTrace=null)=>new(Setup.Profiles)
        {V035SpeechForEvaluation=baseline,EvaluationSeed=seed,CaptureRejectedSpeechForEvaluation=true,RequireFullAllowance=true,EvaluationTrace=attemptTrace??(attempt=>Row(new{kind="http_attempt",run,attempt}))};
    }
    private static async Task PrivateRun(string config,string output,string experiment,TimeSpan limit,Func<RunContext,Task> run,NamedModelSetup? frozenSetup=null,CancellationToken externalStop=default,Action? cleanupVerified=null)
    {
        var setup=frozenSetup??NamedSetupStore.ReadExport(config);using var workload=BackendWorkloadLock.Acquire();
        string path=Path.GetFullPath(output),relative=Path.GetRelativePath(Directory.GetCurrentDirectory(),path);
        if(!Path.IsPathRooted(relative)&&relative!=".."&&!relative.StartsWith(".."+Path.DirectorySeparatorChar,StringComparison.Ordinal)&&!relative.StartsWith("work"+Path.DirectorySeparatorChar,StringComparison.Ordinal))throw new ArgumentException("Output must be private: outside the repository or inside ignored work/.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var writer=new StreamWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read)){AutoFlush=true};
        object gate=new();void Row(object data){lock(gate)writer.WriteLine(JsonSerializer.Serialize(data));}
        using var stop=CancellationTokenSource.CreateLinkedTokenSource(externalStop);stop.CancelAfter(limit);ConsoleCancelEventHandler handler=(_,e)=>{e.Cancel=true;stop.Cancel();};Console.CancelKeyPress+=handler;
        using var http=new HttpClient{Timeout=TimeSpan.FromSeconds(15)};
        async Task<ModelInstanceEvidence[]> Inventory()=>setup.Profiles.Any(p=>LocalModelSetup.UsesManagedEndpoint(p.Endpoint))?(await LocalModelSetup.ReadInventoryAsync("http://127.0.0.1:1244/v1",http,default)).ToArray():[];
        var rc=new RunContext(Row,setup,stop.Token);
        ModelInstanceEvidence[] before=[];bool inventoryRead=false;
        try
        {
            before=await Inventory();inventoryRead=true;
            Row(new{kind="configuration",experiment,setup.Minds,setup.DecisionIntervalSeconds,setup.MaxConversationParticipants,profiles=setup.Profiles.Select(p=>new{p.RegistryId,p.ApiModelId,p.ContextLength,p.RequestedBackendParallel,p.ConcurrencyLimit,p.EnableThinking,p.ReasoningTokenBudget,p.MaxOutputTokens,p.Temperature,p.TopP,p.PresencePenalty,p.ResponseMode,p.RequestTimeoutSeconds,p.MaxFrongs}),fingerprint=SetupFingerprint.Compute(setup.Profiles,setup.Minds),before});
            await LocalModelSetup.EnsureLoadedAsync(setup.Profiles,stop.Token);await run(rc);
        }
        catch(Exception e){Row(new{kind="run_error",error=e.GetType().Name,detail=e.Message});throw;}
        finally
        {
            Console.CancelKeyPress-=handler;
            if(rc.SafeToRelease&&inventoryRead)
            {
                try{using var cleanup=new CancellationTokenSource(TimeSpan.FromSeconds(45));var released=await LocalModelSetup.ReleaseOwnedAsync(cleanup.Token);Row(new{kind="cleanup",released});}
                finally{var after=await Inventory();bool preserved=before.All(b=>after.Contains(b));Row(new{kind="inventory_after",preserved,after});if(!preserved)throw new IOException("Borrowed inventory changed; no further unload attempted.");}
            }
            else Row(new{kind="cleanup",outcome="Inventory unavailable or unresolved drain; no unload attempted."});
            if(cleanupVerified!=null&&rc.SafeToRelease&&inventoryRead&&!LocalModelSetup.HasPendingCleanup)cleanupVerified();
        }
        Console.WriteLine("Private evaluation: "+path);
    }
    public static Task HallAsync(string config,string output,int seconds,int simulatedSeconds,bool traceOpportunities=false,int traceCapacity=65536)
    {
        if(seconds is <30 or >300||simulatedSeconds is <15 or >300)throw new ArgumentOutOfRangeException(nameof(seconds),"Use 30–300 wall seconds and 15–300 simulated seconds.");
        if(traceCapacity is <1 or >65536)throw new ArgumentOutOfRangeException(nameof(traceCapacity));
        return PrivateRun(config,output,traceOpportunities?"living-hall-opportunity-trace-v1":"living-hall-adoption-v1",TimeSpan.FromMinutes(8),async rc=>
    {
        var snap=WorldSnapshots.Capture(HallProvisioningChecks.Fixture());
        var world=WorldSnapshots.Restore(snap with{Settings=rc.Setup.CopyInto(snap.Settings with{Mode="real"})});
        await HallTrialAsync(rc,world,seconds,simulatedSeconds,traceOpportunities,traceCapacity,"staged",null);
    });
    }
    internal static Task HallFrozenAsync(NamedModelSetup setup,string output,HallFrozenInput input,int seconds,int simulatedSeconds,int traceCapacity,CancellationToken stop,Action<RuntimeBindingObservation[]> observeBindings,Action cleanupVerified)
        =>PrivateRun("",output,"living-hall-matrix-v2",TimeSpan.FromMinutes(8),rc=>HallTrialAsync(rc,input.Restore(),seconds,simulatedSeconds,true,traceCapacity,input.Case,input.ModelSeed,observeBindings,input.Variant),setup,stop,cleanupVerified);
    private static async Task HallTrialAsync(RunContext rc,SimulationWorld world,int seconds,int simulatedSeconds,bool traceOpportunities,int traceCapacity,string fixtureCase,int? modelSeed,Action<RuntimeBindingObservation[]>? observeBindings=null,string variant="control")
    {
        if(world.Creatures.GroupBy(f=>f.Species).Any(g=>g.Count()>rc.Setup.Profiles.Single(p=>p.RegistryId==g.Key+"-default").MaxFrongs))throw new InvalidOperationException("Owner profile cap cannot support the three-actor fixture.");
        double initial=world.FoodSupplyForDiagnostics(),start=world.Time,initialProduced=world.FoodProducedForDiagnostics,initialConsumed=world.FoodConsumedForDiagnostics;int offered=0,selected=0,accepted=0,results=0;
        var hall=world.Buildings.Single(b=>b.Kind=="town_hall");
        rc.Row(new{kind="staged_fixture",generosityBiased=fixtureCase=="staged",fixtureCase,variant,startingHallKnowledgeHash=HallAcceptanceMatrix.HashObject(world.CaptureSettlements().HallKnowledge),mechanicalFixture="Explicit disposable fixture; no scripted decisions during measurement",hall.Id,hall.ConsumedTimber,hall.Stock,initialFood=initial,worldSeed=world.Settings.Seed,modelSeedRequested=modelSeed,world.RandomState,initialRestoredStateHash=HallAcceptanceMatrix.HashObject(WorldSnapshots.Capture(world)),actors=world.Creatures.Select(f=>new{f.Id,f.Name,f.Species,f.Personality,f.Hunger,f.Energy,f.Action,f.NextDecision,f.NextMeditation,f.NextSocialTime,x=f.Position.X,y=f.Position.Y}),world.Time});
        var trace=traceOpportunities?new HallOpportunityTrace(traceCapacity):null;
        world.HallOpportunityDiagnostics=trace;
        var provider=rc.Provider("hall",seed:modelSeed,attemptTrace:trace==null?null:attempt=>trace.Record("http_attempt",attempt));await provider.ValidateAsync(rc.Stop);var bindings=provider.ObserveBindings();rc.Row(new{kind="effective_backend",models=bindings});observeBindings?.Invoke(bindings);
        var scheduler=rc.Scheduler(provider,c=>
        {
            var choices=c.SettlementOffers?.Where(o=>o.Action=="provision_hall").ToArray()??[];offered+=choices.Length;
            if(trace!=null)trace.Queued(world.Time,c);
            else rc.Row(new{kind="decision_queued",c.RequestId,c.CreatureId,c.ModelProfile,provisionOffers=choices,summary=c.SummaryMode,meditation=c.MeditationMode});
        });
        rc.SafeToRelease=false;var clock=Stopwatch.StartNew();double trialWall=0;string ended="interrupted_or_error";
        try
        {
            while(clock.Elapsed.TotalSeconds<seconds&&world.Time-start<simulatedSeconds)
            {
                rc.Stop.ThrowIfCancellationRequested();
                if(trace==null)world.QueueDecisions(scheduler);
                else
                {
                    trace.BeginPass();
                    try{world.SampleHallOpportunityWindow();world.QueueDecisions(scheduler);}
                    finally{trace.EndPass();}
                }
                while(scheduler.TryTake(out var result))
                {
                    var d=result!;results++;string action=d.Decision.Action;
                    bool chose=action.StartsWith("settle",StringComparison.Ordinal)&&int.TryParse(action[6..],out int index)&&index>=0&&d.Context.SettlementOffers is{} offers&&index<offers.Count&&offers[index].Action=="provision_hall";
                    if(chose)selected++;bool applied=world.Apply(d);if(chose&&applied)accepted++;
                    if(trace!=null)trace.Result(world,d,applied);
                    else rc.Row(new{kind="decision_result",d.Context.RequestId,d.Context.CreatureId,action,chose,applied,d.Error,d.ErrorDetail,d.Timing});
                }
                world.Step(.05f);await Task.Delay(50,rc.Stop);
            }
            ended=clock.Elapsed.TotalSeconds>=seconds&&world.Time-start>=simulatedSeconds?"both_caps":clock.Elapsed.TotalSeconds>=seconds?"wall_cap":"sim_cap";
        }
        finally
        {
            trialWall=clock.Elapsed.TotalSeconds;world.CancelCognition();
            bool drained=false;
            try
            {
                await rc.Drain(scheduler);drained=true;
                while(scheduler.TryTake(out var discarded))
                {
                    if(trace!=null)trace.Result(world,discarded!,false,true);
                    else rc.Row(new{kind="post_trial_discard",discarded!.Context.RequestId,discarded.Error,discarded.Timing});
                }
            }
            finally
            {
                if(trace!=null)
                {
                    // No evaluation writer runs inside provider/simulation callbacks.
                    // Failure to write propagates as a failed private run, not a model error.
                    world.HallOpportunityDiagnostics=null;
                    var rows=trace.Rows;
                    HallOpportunityReport.WriteRows(rows,rc.Row);
                    rc.Row(new{kind="hall_trace_summary",traceComplete=trace.Complete&&drained&&ended!="interrupted_or_error",trace.Dropped,trace.Attempted,trace.CorrelationTruncated,trace.AttemptTextLimitExceeded,retained=rows.Count,drained,ended,wallCapSeconds=seconds,simCapSeconds=simulatedSeconds,trialWallSeconds=trialWall,simulatedSeconds=world.Time-start,report=HallOpportunityReport.Build(rows,world.Time,trace.Complete&&drained&&ended!="interrupted_or_error"),worldSeed=world.Settings.Seed,modelSeedRequested=modelSeed,finalHallStocks=world.Buildings.Where(b=>b.Kind=="town_hall").Select(b=>new{b.Id,food=b.Stock.Where(kv=>ItemCatalog.IsFood(kv.Key)).ToDictionary(kv=>kv.Key,kv=>kv.Value)}),usage=Usage(provider),note="Observed diagnostic only. Sampled stock-window durations, no refusal, adoption or efficiency inference. Writer/diagnostic overhead not a performance result."});
                }
            }
            var events=trace==null?world.RecentSettlementEvents:trace.Rows.Select(r=>r.Data).OfType<SettlementEvent>().ToArray();var deposits=events.Where(e=>e.Kind=="hall_food_deposited").ToArray();var meals=events.Where(e=>e.Kind=="hall_meal").ToArray();
            var beneficiaries=HallOpportunityReport.StrictBeneficiaries(events.Select((e,i)=>(Sequence:(long)i,Event:e)).ToArray());
            double final=world.FoodSupplyForDiagnostics(),delta=initial+(world.FoodProducedForDiagnostics-initialProduced)-(world.FoodConsumedForDiagnostics-initialConsumed)-final;
            rc.Row(new{kind="hall_result",trialWallSeconds=trialWall,cleanupInclusiveWallSeconds=clock.Elapsed.TotalSeconds,simulatedSeconds=world.Time-start,offered,selected,accepted,results,events=world.SettlementEventCounts,recentEvents=events,eventBufferComplete=world.SettlementEventCounts.Values.Sum()<=events.Count,plans=world.CaptureHallProvisions(),deposits,meals,beneficiaries=trace!=null||world.SettlementEventCounts.Values.Sum()>events.Count||ended=="interrupted_or_error"?null:beneficiaries,adoption=trace==null&&world.SettlementEventCounts.Values.Sum()<=events.Count&&ended!="interrupted_or_error"?(bool?)(world.SettlementEventCounts.GetValueOrDefault("hall_provision_completed")>0&&beneficiaries.Length>0):null,initial,final,consumed=world.FoodConsumedForDiagnostics-initialConsumed,produced=world.FoodProducedForDiagnostics-initialProduced,unexplainedFoodDelta=delta,conserved=Math.Abs(delta)<.001,usage=Usage(provider),scheduler.PeakPermits,scheduler.PeakPending});
            if(Math.Abs(delta)>=.001)throw new InvalidOperationException("Food conservation failed; inspect private evidence.");
        }
    }
    public static Task DialogueAsync(string config,string output,int freeTurns)
    {
        if(freeTurns is <2 or >12)throw new ArgumentOutOfRangeException(nameof(freeTurns));
        return PrivateRun(config,output,"v035-builder-control-v1",TimeSpan.FromMinutes(60),async rc=>
    {
        bool groupAllowed=rc.Setup.MaxConversationParticipants>=3&&rc.Setup.Minds.ActiveTalkers>=3&&rc.Setup.Profiles.All(p=>p.MaxFrongs>=1)&&rc.Setup.Profiles.Sum(p=>p.MaxFrongs)>=3;
        var cases=new[]{"self-preference","partner-preference","introduction","feeling","fresh-detail","group-ambiguous"};int pair=0;
        foreach(int seed in new[]{41,73,109})foreach(string scenario in cases)
        {
            if(scenario=="group-ambiguous"&&!groupAllowed){rc.Row(new{kind="skipped",scenario,seed,reason="Owner limits exclude a three-participant conversation"});continue;}
            var fixture=DialogueFixture(rc.Setup,scenario,seed);var snapshot=WorldSnapshots.Capture(fixture);
            var next=fixture.Creatures.Single(f=>f.Id==fixture.Conversations.Single().NextSpeakerId);
            if(scenario=="group-ambiguous"&&fixture.Capture(next).TurnState?.PlanningReason!="competing_questions")
            {rc.Row(new{kind="skipped",scenario,seed,reason="Actual delivered group fixture did not produce competing questions; no matched result claimed."});continue;}
            bool firstBaseline=(Array.IndexOf(cases,scenario)+Array.IndexOf(new[]{41,73,109},seed))%2==0;pair++;
            foreach(bool baseline in new[]{firstBaseline,!firstBaseline})await DialogueRun(rc,WorldSnapshots.Restore(snapshot),scenario,seed,baseline,1,true);
        }
        foreach(string scenario in groupAllowed?new[]{"free-pair","free-group"}:new[]{"free-pair"})
        {
            var snapshot=WorldSnapshots.Capture(DialogueFixture(rc.Setup,scenario,41));bool firstBaseline=pair++%2==0;
            foreach(bool baseline in new[]{firstBaseline,!firstBaseline})await DialogueRun(rc,WorldSnapshots.Restore(snapshot),scenario,41,baseline,freeTurns,false);
        }
    });
    }
    internal static SimulationWorld DialogueFixture(NamedModelSetup setup,string scenario,int seed)
    {
        string original=scenario switch{"self-preference" or "partner-preference"=>"preference","group-ambiguous" or "free-group"=>"group","fresh-detail"=>"followup","free-pair"=>"free",_=>scenario};
        var w=P2ConversationRun.MakeWorld(setup.Minds.Planning,original,firstSpeaker:seed==73?0:1);w.UpdatePreferences(setup.CopyInto(w.Settings));var s=w.Conversations.Single();
        void Deliver(string text)
        {
            ConversationFixture.UntilReady(w,s);var f=w.Creatures.Single(f=>f.Id==s.NextSpeakerId);var c=w.Capture(f);f.PendingRequest=c.RequestId;
            if(!w.Apply(new(c,new("speak",f.Position,"Matched delivered fixture",Message:text))))throw new InvalidOperationException("Fixture speech rejected: "+text);
            ConversationFixture.UntilReady(w,s);
        }
        if(scenario is "self-preference" or "partner-preference")
        {Deliver("I prefer mushrooms.");Deliver(scenario=="self-preference"?"What food do you prefer?":"Do you remember my favorite activity?");}
        else if(scenario=="feeling"){Deliver("I felt happy near the trees.");Deliver("How are you feeling now?");}
        else if(scenario=="group-ambiguous")
        {
            // Questions must pass actual hearing and delivery; never fabricate the derived state.
            foreach(string question in new[]{"What food do you prefer?","What would you make next?","How are you feeling now?","Where would you explore?","What is your favorite place?"})
            {
                Deliver(question);
                var f=w.Creatures.Single(f=>f.Id==s.NextSpeakerId);if(w.Capture(f).TurnState?.PlanningReason=="competing_questions")break;
            }
        }
        return w;
    }
    private static async Task DialogueRun(RunContext rc,SimulationWorld w,string scenario,int seed,bool baseline,int turns,bool matched)
    {
        string mode=baseline?"v0.03.5-builders-current-transport":"state-aware-candidate",run=$"{scenario}/{seed}/{mode}";
        var provider=rc.Provider(run,baseline,seed);await provider.ValidateAsync(rc.Stop);rc.Row(new{kind="effective_backend",run,models=provider.ObserveBindings()});
        var scheduler=rc.Scheduler(provider);rc.SafeToRelease=false;var original=w.Conversations.Single();
        try
        {
            for(int i=0;i<turns&&w.Conversations.Contains(original);i++)
            {
                if(!w.ConversationReadySpeaker(original.NextSpeakerId)){for(int tick=0;tick<500&&w.Conversations.Contains(original)&&!w.ConversationReadySpeaker(original.NextSpeakerId);tick++)w.Step(.05f);}
                if(!w.Conversations.Contains(original)||!w.ConversationReadySpeaker(original.NextSpeakerId))break;
                var actor=w.Creatures.Single(f=>f.Id==original.NextSpeakerId);var c=w.Capture(actor);
                rc.Row(new{kind="turn_context",run,matched,turn=i,c.RequestId,c.Name,c.ModelProfile,c.ConversationMessage,c.TurnState,c.Evidence,c.SocialIntent,c.RecentOwnSpeech,c.PlanSocialTurn,delivered=original.Lines.Where(l=>l.WasHeardBy(actor.Id)),ambiguousFixtureAchieved=scenario!="group-ambiguous"||c.TurnState?.PlanningReason=="competing_questions"});
                if(!scheduler.TryEnqueue(c))throw new InvalidOperationException("Matched turn admission failed.");
                actor.PendingRequest=c.RequestId;original.ReservedRequestId=c.RequestId;original.RequestStage="queued";
                var watch=Stopwatch.StartNew();DecisionResult? result;while(!scheduler.TryTake(out result))await Task.Delay(20,rc.Stop);
                bool accepted=w.Apply(result!);rc.Row(new{kind="turn_result",run,matched,turn=i,c.RequestId,accepted,result!.Decision,result.Error,result.ErrorDetail,result.Timing,wallMilliseconds=watch.Elapsed.TotalMilliseconds});
                for(int tick=0;tick<500&&w.Conversations.Contains(original)&&!w.ConversationReadySpeaker(original.NextSpeakerId);tick++)w.Step(.05f);
            }
        }
        finally
        {
            w.CancelCognition();await rc.Drain(scheduler);
            rc.Row(new{kind="session_result",run,matched,usage=Usage(provider),summariesRequested=false,diagnostics=w.ConversationDiagnostics,transcript=original.Lines,stillActive=w.Conversations.Contains(original)});
        }
    }
}

// Only the opt-in evaluator reads this report. All joins derive from recorded
// IDs/booleans, not a second copy of the world's eligibility/scheduler rules.
internal static class HallOpportunityReport
{
    internal static void WriteRows(IReadOnlyList<HallTraceRow> rows,Action<object> write)
    {foreach(var row in rows)write(new{kind="hall_trace",row.Sequence,stage=row.Kind,row.Data});}
    internal static (bool? Label,bool? Enum) Exposure(PromptAttempt attempt,int index,string label)
    {
        string key="settle"+index;
        bool? hasLabel=attempt.Prompt==null?null:attempt.Prompt.Split('\n').Any(line=>line.TrimEnd('\r')==key+": "+label);
        string? schema=attempt.Schema;bool inline=false;
        if(schema==null&&attempt.Prompt is {} prompt)
        {
            const string prefix="Conform exactly to this schema: ";
            int start=prompt.IndexOf(prefix,StringComparison.Ordinal);
            if(start>=0){int from=start+prefix.Length,end=prompt.IndexOf('\n',from);schema=(end<0?prompt[from..]:prompt[from..end]).TrimEnd('.','\r');inline=true;}
        }
        if(schema==null)return(hasLabel,null);
        try
        {
            using var doc=JsonDocument.Parse(schema);var root=doc.RootElement;
            if(!inline)root=root.GetProperty("json_schema").GetProperty("schema");
            return(hasLabel,root.GetProperty("properties").GetProperty("action").GetProperty("enum").EnumerateArray().Any(v=>v.GetString()==key));
        }
        catch(Exception e) when(e is JsonException or InvalidOperationException or KeyNotFoundException){return(hasLabel,null);}
    }
    private static string GateOutcome(HallOfferObservation c,Guid hall)
    {
        if(c.Offers.Any(o=>o.Action=="eat_hall"&&o.TargetId==hall))return "offered";
        if(c.Offers.Any(o=>o.Action=="check_hall"&&o.TargetId==hall))return "offered_remembered_unknown_stock";
        if(c.BlockedBy!=null&&c.BlockedBy!="commitment")return c.BlockedBy;
        var gate=c.Halls.Find(g=>g.HallId==hall);
        if(gate==null)return "hall_gate_not_observed";
        if(gate.Visible!=true&&gate.RememberedLocation==true)return c.BlockedBy=="commitment"?"commitment_below_urgent":gate.RememberedOutcome??"remembered_status_unknown";
        if(gate.Visible==false)return "not_visible";
        if(gate.Reachable==false)return "not_reachable";
        if(gate.Visible==true&&gate.Reachable==true&&gate.RetainedRank==null)return "outside_top_three";
        if(c.Hungry==false)return "hunger_gate";
        if(gate.StockTest==false)return "no_stock_at_gate";
        if(gate.StockTest==null)return "stock_not_evaluated";
        if(c.BlockedBy=="commitment")return "commitment_below_urgent";
        return "no_final_offer_unknown";
    }
    private static object TokenTotals(IEnumerable<long?> values)
    {
        var a=values.ToArray();int observed=a.Count(v=>v.HasValue);
        return new{reportedSubtotal=observed==0?(long?)null:a.Sum(v=>v??0),observed,missing=a.Length-observed};
    }
    internal static Guid[] StrictBeneficiaries(IReadOnlyList<(long Sequence,SettlementEvent Event)> ledger)
    {
        var deposits=ledger.Where(r=>r.Event.Kind=="hall_food_deposited"&&r.Event.Quantity>0&&r.Event.ActorId!=null&&ItemCatalog.IsFood(r.Event.Resource)).ToArray();
        var contributors=deposits.Select(r=>r.Event.ActorId!.Value).ToHashSet();
        return ledger.Where(m=>m.Event.Kind=="hall_meal"&&m.Event.Quantity>0&&m.Event.ActorId is {} actor&&!contributors.Contains(actor)
            &&deposits.Any(d=>d.Sequence<m.Sequence&&d.Event.TargetId==m.Event.TargetId&&d.Event.Resource==m.Event.Resource))
            .Select(m=>m.Event.ActorId!.Value).Distinct().ToArray();
    }
    private static Dictionary<string,int> Counts(IEnumerable<string> values)=>values.GroupBy(x=>x).OrderBy(g=>g.Key).ToDictionary(g=>g.Key,g=>g.Count());
    internal static object Build(IReadOnlyList<HallTraceRow> rows,double endTime,bool complete=true)
    {
        var samples=rows.Select(r=>r.Data).OfType<HallActorSample>().ToArray();
        var captures=rows.Select(r=>r.Data).OfType<HallOfferObservation>().ToLookup(c=>c.ActorId);
        var queued=rows.Select(r=>r.Data).OfType<HallQueued>().ToLookup(q=>q.ActorId);
        var queueObserved=rows.Select(r=>r.Data).OfType<HallQueueObservation>().ToLookup(q=>q.ActorId);
        var attempts=rows.Select(r=>r.Data).OfType<PromptAttempt>().ToArray();var byRequest=attempts.ToLookup(a=>a.RequestId);
        var results=rows.Select(r=>r.Data).OfType<HallResult>().ToLookup(r=>r.RequestId);
        var physical=rows.Select(r=>r.Data).OfType<HallPhysical>().ToArray();
        var ledger=rows.Where(r=>r.Data is SettlementEvent).Select(r=>(r.Sequence,Event:(SettlementEvent)r.Data)).ToArray();
        var deposits=ledger.Where(r=>r.Event.Kind=="hall_food_deposited").ToArray();var meals=ledger.Where(r=>r.Event.Kind=="hall_meal").ToArray();
        var contributors=deposits.Where(r=>r.Event.Quantity>0&&ItemCatalog.IsFood(r.Event.Resource)).Select(r=>r.Event.ActorId).OfType<Guid>().Distinct().ToHashSet();
        var beneficiaries=StrictBeneficiaries(ledger);
        var pairs=samples.Select(s=>(s.ActorId,s.HallId)).Concat(physical.Where(p=>p.ActorId!=null).Select(p=>(p.ActorId!.Value,p.HallId))).Distinct().ToArray();
        var funnels=pairs.Select(pair=>
        {
            var series=samples.Where(s=>s.ActorId==pair.Item1&&s.HallId==pair.Item2).OrderBy(s=>s.Pass).ToArray();
            var stocked=series.Where(s=>s.Stock>0).ToArray();var passes=stocked.Select(s=>s.Pass).ToHashSet();
            double duration=0;int windows=0;for(int i=0;i<series.Length;i++)if(series[i].Stock>0)
            {
                if(i==0||series[i-1].Stock<=0||series[i-1].Pass+1!=series[i].Pass)windows++;
                if(i+1<series.Length&&series[i+1].Pass==series[i].Pass+1)duration+=Math.Max(0,series[i+1].Time-series[i].Time);
                else if(i+1==series.Length&&complete)duration+=Math.Max(0,endTime-series[i].Time);
            }
            var allPasses=series.Select(s=>s.Pass).ToHashSet();
            var allCaptures=captures[pair.Item1].Where(c=>allPasses.Contains(c.Pass)).ToArray();
            var allQueue=queueObserved[pair.Item1].Where(q=>allPasses.Contains(q.Pass)).ToArray();
            var cs=allCaptures.Where(c=>passes.Contains(c.Pass)).ToArray();var observedPasses=cs.Select(c=>c.Pass).ToHashSet();
            var qo=queueObserved[pair.Item1].Where(q=>passes.Contains(q.Pass)).ToArray();
            var qs=queued[pair.Item1].Where(q=>q.Offers?.Any(o=>SimulationWorld.IsHallMealAction(o.Action)&&o.TargetId==pair.Item2)==true).ToArray();
            var requestEvidence=qs.Select(q=>
            {
                var offered=q.Offers!;int index=offered.ToList().FindIndex(o=>SimulationWorld.IsHallMealAction(o.Action)&&o.TargetId==pair.Item2);
                var evidence=byRequest[q.RequestId].Where(a=>a.Stage=="action").Select(a=>
                {
                    var exposure=Exposure(a,index,offered[index].Label);
                    return new{a.Attempt,a.WasDispatched,a.Outcome,labelPresent=exposure.Label,enumPresent=exposure.Enum};
                }).ToArray();
                var r=results[q.RequestId].LastOrDefault();
                bool dispatched=evidence.Any(a=>a.WasDispatched),verified=evidence.Any(a=>a.WasDispatched&&a.labelPresent==true&&a.enumPresent==true);
                bool validated=evidence.Any(a=>a.WasDispatched&&a.labelPresent==true&&a.enumPresent==true&&a.Outcome=="validated");
                string outcome=r==null||r.Censored?"censored":r.CognitionOutcome?.StartsWith("stale_",StringComparison.Ordinal)==true?"stale_application":r.Error!=null?dispatched?"request_failed_after_dispatch":"failed_without_observed_dispatch":!validated?"delivery_or_validation_unknown":r.Selected!=null&&SimulationWorld.IsHallMealAction(r.Selected.Action)&&r.Selected.TargetId==pair.Item2?r.Applied?"meal_goal_applied":"meal_goal_rejected":r.Applied?"validated_alternative_applied":"validated_alternative_rejected";
                return new{q.RequestId,q.CaptureId,q.Correlation,index,offer=offered[index].Action,evidence,dispatched,verified,validated,outcome,result=r};
            }).ToArray();
            var ph=physical.Where(p=>p.ActorId==pair.Item1&&p.HallId==pair.Item2).ToArray();
            var linked=ph.Where(p=>p.RequestId!=null).ToArray();
            return new{actorId=pair.Item1,hallId=pair.Item2,stockedWindows=windows,stockedSampledSeconds=duration,stockedSamples=stocked.Length,
                sampledPasses=series.Length,unstockedSamples=series.Count(s=>s.Stock<=0),allGateOutcomes=Counts(allCaptures.Select(c=>GateOutcome(c,pair.Item2))),allQueueOutcomes=Counts(allQueue.Select(q=>q.Outcome+":"+(q.Reason??q.Mode))),allUnobservedQueuePasses=allPasses.Except(allQueue.Select(q=>q.Pass)).Count(),allUnobservedCapturePasses=allPasses.Except(allCaptures.Select(c=>c.Pass)).Count(),
                noObservedSettlementCapture=stocked.Count(s=>!observedPasses.Contains(s.Pass)),pendingWithoutObservedSettlementCapture=stocked.Count(s=>s.PendingRequest!=null&&!observedPasses.Contains(s.Pass)),
                queuedNonSettlementInStockedWindow=queued[pair.Item1].Count(q=>passes.Contains(q.Pass)&&q.Offers==null),
                captures=cs.Length,retainedVisibleReachable=cs.Count(c=>c.Halls.Any(g=>g.HallId==pair.Item2&&g.RetainedRank!=null)),
                gateOutcomes=cs.GroupBy(c=>GateOutcome(c,pair.Item2)).ToDictionary(g=>g.Key,g=>g.Count()),
                offered=cs.Count(c=>c.Offers.Any(o=>SimulationWorld.IsHallMealAction(o.Action)&&o.TargetId==pair.Item2)),visibleStockOffers=allCaptures.Count(c=>GateOutcome(c,pair.Item2)=="offered"),rememberedUnknownStockOffers=allCaptures.Count(c=>GateOutcome(c,pair.Item2)=="offered_remembered_unknown_stock"),offerQueueUnknownOrRejected=cs.Count(c=>c.Offers.Any(o=>SimulationWorld.IsHallMealAction(o.Action)&&o.TargetId==pair.Item2)&&!qs.Any(q=>q.CaptureId==c.Id)),
                queued=qs.Length,unknownCaptureJoins=qs.Count(q=>q.CaptureId==null),dispatchObserved=requestEvidence.Count(r=>r.dispatched),verifiedExposure=requestEvidence.Count(r=>r.verified),validatedExposure=requestEvidence.Count(r=>r.validated),
                resultOutcomes=requestEvidence.GroupBy(r=>r.outcome).ToDictionary(g=>g.Key,g=>g.Count()),selected=requestEvidence.Count(r=>r.result is {Error:null,Censored:false,Selected:{} meal}&&SimulationWorld.IsHallMealAction(meal.Action)&&meal.TargetId==pair.Item2),
                applied=linked.Count(p=>p.Stage=="goal_accepted"),travel=linked.Count(p=>p.Stage=="travel"),arrived=linked.Count(p=>p.Stage=="arrived"),mealDebits=ph.Where(p=>p.Stage=="hall_meal").Sum(p=>p.Quantity),unlinkedMealDebits=ph.Where(p=>p.Stage=="hall_meal"&&p.RequestId==null).Sum(p=>p.Quantity),
                releasedBeforeObservedArrival=linked.Count(p=>p.Stage=="goal_released"&&p.ArrivalObserved==false),outstandingTrips=linked.Where(p=>p.Stage=="goal_accepted").Count(p=>!linked.Any(e=>e.RequestId==p.RequestId&&e.Stage=="goal_released")),physicalStages=ph.GroupBy(p=>p.Stage).ToDictionary(g=>g.Key,g=>g.Count()),
                observedQueueDecisions=qo.Length,unobservedQueuePasses=passes.Except(qo.Select(q=>q.Pass)).Count(),
                observedQueueAccepted=qo.Count(q=>q.Outcome=="queued"),observedQueueRejections=qo.Count(q=>q.Outcome=="not_admitted"),
                observedQueueSkips=qo.Where(q=>q.Outcome=="skipped").GroupBy(q=>q.Reason??"unspecified").ToDictionary(g=>g.Key,g=>g.Count()),
                observedQueueModes=qo.GroupBy(q=>q.Mode+":"+q.Outcome).ToDictionary(g=>g.Key,g=>g.Count()),requestEvidence};
        }).ToArray();
        var choices=rows.Select(r=>r.Data).OfType<HallQueued>().SelectMany(q=>(q.Offers??[]).Select((o,i)=>(q,o,i)))
            .Where(x=>x.o.Action is "provision_hall" or "eat_hall" or "check_hall" or SimulationWorld.ShareSpare).Select(x=>
        {
            var ev=byRequest[x.q.RequestId].Where(a=>a.Stage=="action"&&a.WasDispatched).ToArray();
            bool exposed=ev.Any(a=>Exposure(a,x.i,x.o.Label)==(true,true));
            bool validated=ev.Any(a=>a.Outcome=="validated"&&Exposure(a,x.i,x.o.Label)==(true,true));
            var r=results[x.q.RequestId].LastOrDefault();
            string outcome=r==null||r.Censored?"censored":r.CognitionOutcome?.StartsWith("stale_",StringComparison.Ordinal)==true?"stale_application":r.Error!=null?(ev.Length==0?"failed_without_observed_dispatch":"failed_after_dispatch"):
                !validated?"exposure_or_validation_unknown":r.Selected==x.o?(r.Applied?"selected_applied":"selected_rejected"):
                r.Applied?"alternative_applied":"alternative_rejected";
            return new{x.q.RequestId,x.q.ActorId,x.o.TargetId,offer=x.o.Action,x.o.FoodKind,x.q.CaptureId,dispatched=ev.Length>0,exposed,validated,outcome,result=r};
        }).ToArray();
        // A selected provision plus its observed start and completed deposit, then a different
        // never-contributing actor's validated meal goal and linked debit. This is a chain of
        // observed transactions, not proof of provenance of an individual food portion.
        var voluntary=meals.Where(m=>m.Event.Quantity>0&&m.Event.ActorId is {} eater&&beneficiaries.Contains(eater)
            &&physical.Any(p=>p.Stage=="hall_meal"&&p.ActorId==eater&&p.HallId==m.Event.TargetId&&p.Resource==m.Event.Resource&&p.Time==m.Event.Time&&p.Quantity==m.Event.Quantity
                &&choices.Any(c=>c.RequestId==p.RequestId&&c.ActorId==eater&&c.TargetId==p.HallId&&SimulationWorld.IsHallMealAction(c.offer)&&c.outcome=="selected_applied"))
            &&deposits.Any(d=>d.Event.Quantity>0&&d.Sequence<m.Sequence&&d.Event.TargetId==m.Event.TargetId&&d.Event.Resource==m.Event.Resource&&d.Event.ActorId is {} donor
                &&choices.Any(c=>c.ActorId==donor&&c.TargetId==d.Event.TargetId&&c.offer is ("provision_hall" or SimulationWorld.ShareSpare)&&c.FoodKind==d.Event.Resource&&c.outcome=="selected_applied"&&c.result!.Time<=d.Event.Time
                    &&ledger.Any(e=>e.Sequence<d.Sequence&&e.Event.Kind==(c.offer=="provision_hall"?"hall_provision_started":"daily_parcel_adopted")&&e.Event.ActorId==donor&&e.Event.TargetId==d.Event.TargetId&&e.Event.Resource==d.Event.Resource&&e.Event.Time==c.result.Time)
                    &&ledger.Any(e=>e.Sequence>=d.Sequence&&e.Sequence<m.Sequence&&e.Event.Kind==(c.offer=="provision_hall"?"hall_provision_completed":"daily_parcel_delivered")&&e.Event.Quantity==d.Event.Quantity&&e.Event.ActorId==donor&&e.Event.TargetId==d.Event.TargetId&&e.Event.Resource==d.Event.Resource&&e.Event.Time==d.Event.Time))))
            .Select(m=>m.Event.ActorId!.Value).Distinct().ToArray();
        // Count only precisely joined ordinary requests. Physical debit requires the same
        // accepted request, hall and actor; report no global beneficiary from a mere choice.
        var seen=rows.Select(r=>r.Data).OfType<HallWitnessObserved>().ToArray();
        var cueOptions=rows.Select(r=>r.Data).OfType<HallWitnessOption>().ToArray();
        var cueLookup=cueOptions.ToLookup(o=>(o.CaptureId,o.ActorId,o.HallId));
        var witnessRequests=choices.Where(c=>c.offer=="check_hall"&&c.CaptureId.HasValue)
            .Select(c=>(choice:c,matched:cueLookup[(c.CaptureId!.Value,c.ActorId,c.TargetId)].Take(2).ToArray()))
            .Where(x=>x.matched.Length==1).Select(x=>(c:x.choice,o:x.matched[0])).ToArray();
        var witnessFunnel=new{complete,observations=seen.Length,bystanderObservations=seen.Count(r=>!r.OwnTransfer),
            eligiblePreCommitmentOptions=cueOptions.Length,
            retainedOptions=cueOptions.Count(o=>captures[o.ActorId].Any(c=>c.Id==o.CaptureId&&c.Offers.Any(s=>s.Action=="check_hall"&&s.TargetId==o.HallId))),
            distinctQueuedRequests=witnessRequests.Length,verifiedExposures=witnessRequests.Count(x=>x.c.exposed),
            validatedExposures=witnessRequests.Count(x=>x.c.validated),validatedWithCueText=witnessRequests.Count(x=>x.o.Presented&&x.c.validated),
            validatedWithControlText=witnessRequests.Count(x=>!x.o.Presented&&x.c.validated),
            responseOutcomes=Counts(witnessRequests.Select(x=>x.c.outcome)),
            linkedJourneys=witnessRequests.Count(x=>x.c.outcome=="selected_applied"&&physical.Any(p=>p.RequestId==x.c.RequestId&&p.HallId==x.c.TargetId&&p.ActorId==x.c.ActorId&&p.Stage=="arrived")),
            linkedNoncontributorDebits=witnessRequests.Where(x=>x.c.outcome=="selected_applied"&&!contributors.Contains(x.c.ActorId)).Sum(x=>physical.Where(p=>p.RequestId==x.c.RequestId&&p.HallId==x.c.TargetId&&p.ActorId==x.c.ActorId&&p.Stage=="hall_meal").Sum(p=>p.Quantity)),
            note="Observed stage counts, not willingness or unique food provenance. Partial traces provide lower bounds, never evidence of absence; compare only complete, conserved pairs. A cue describes a prior witnessed deposit, not current stock."};
        var reasonCounts=new{witnessFunnel,rememberedKnowledge=Counts(captures.SelectMany(g=>g).SelectMany(c=>c.Halls.Where(h=>h.RememberedLocation==true).Select(h=>h.RememberedOutcome??"remembered_status_unknown"))),stockSamples=Counts(samples.Select(s=>s.Stock>0?"stocked":"no_stock")),
            gates=funnels.SelectMany(f=>f.allGateOutcomes).GroupBy(kv=>kv.Key).ToDictionary(g=>g.Key,g=>g.Sum(kv=>kv.Value)),
            noObservedQueuePasses=funnels.Sum(f=>f.allUnobservedQueuePasses),noObservedCapturePasses=funnels.Sum(f=>f.allUnobservedCapturePasses),
            noObservedSettlementCaptureInStockedWindows=funnels.Sum(f=>f.noObservedSettlementCapture),
            releasedBeforeObservedArrival=funnels.Sum(f=>f.releasedBeforeObservedArrival),outstandingTrips=funnels.Sum(f=>f.outstandingTrips),
            queue=Counts(queueObserved.SelectMany(g=>g).Select(q=>q.Outcome+":"+(q.Reason??q.Mode))),
            captures=Counts(captures.SelectMany(g=>g).Select(c=>c.BlockedBy??"capture_observed")),
            provisionOfferObservation=Counts(captures.SelectMany(g=>g).Select(c=>c.Offers.Any(o=>o.Action=="provision_hall")?"observed_offer":"absent_gate_reason_unknown")),
            offerAdmission=Counts(captures.SelectMany(g=>g).SelectMany(c=>c.Offers.Where(o=>o.Action is "eat_hall" or "check_hall" or "provision_hall" or SimulationWorld.ShareSpare).Select(o=>o.Action+":"+(queued[c.ActorId].Any(q=>q.CaptureId==c.Id)?"queued":queueObserved[c.ActorId].Any(q=>q.Pass==c.Pass&&q.Outcome=="not_admitted"&&q.ContextRevision==c.Revision)&&captures[c.ActorId].Count(x=>x.Pass==c.Pass&&x.Revision==c.Revision)==1?"observed_non_admission":"unknown_admission")))),
            request=Counts(choices.Select(c=>c.offer+":"+c.outcome)),requestErrors=Counts(choices.Where(c=>c.result?.Error!=null).Select(c=>c.offer+":"+c.result!.Error)),attemptOutcomes=Counts(attempts.Select(a=>a.Stage+":"+a.Outcome)),physical=Counts(physical.Select(p=>p.Stage)),settlementEvents=Counts(ledger.Select(e=>e.Event.Kind))};
        var hallBalance=samples.GroupBy(s=>s.HallId).Select(g=>new{hallId=g.Key,firstSampleStock=g.First().Stock,lastSampleStock=g.Last().Stock,deposited=deposits.Where(d=>d.Event.TargetId==g.Key).Sum(d=>d.Event.Quantity),mealDebits=meals.Where(m=>m.Event.TargetId==g.Key).Sum(m=>m.Event.Quantity)}).ToArray();
        return new{complete,funnels,hallBalance,reasonCounts,choices,contributors,strictNoncontributorBeneficiaries=complete?beneficiaries:null,observedVoluntaryChainBeneficiaries=complete?voluntary:null,physicalBeneficiariesWithoutVerifiedVoluntaryChain=complete?beneficiaries.Except(voluntary).ToArray():null,deposited=deposits.Sum(d=>d.Event.Quantity),mealDebits=meals.Sum(m=>m.Event.Quantity),noncontributorMealDebits=complete?(int?)meals.Where(m=>m.Event.ActorId is {} eater&&!contributors.Contains(eater)&&m.Event.Quantity>0&&ItemCatalog.IsFood(m.Event.Resource)).Sum(m=>m.Event.Quantity):null,
            attempts=attempts.Length,dispatchedAttempts=attempts.Count(a=>a.WasDispatched),retryAttempts=attempts.Count(a=>a.Attempt>1),actionAttempts=attempts.Count(a=>a.Stage=="action"),retryPredecessorOutcomes=attempts.Where(a=>a.Attempt>1).GroupBy(a=>byRequest[a.RequestId].FirstOrDefault(p=>p.Stage==a.Stage&&p.Attempt==a.Attempt-1)?.Outcome??"unknown").ToDictionary(g=>g.Key,g=>g.Count()),
            inputTokens=TokenTotals(attempts.Select(a=>a.InputTokens)),outputTokens=TokenTotals(attempts.Select(a=>a.OutputTokens)),reasoningTokens=TokenTotals(attempts.Select(a=>a.ReasoningTokens)),cachedTokens=TokenTotals(attempts.Select(a=>a.CachedInputTokens)),
            unknown="No settlement capture observed is not a queue refusal. Actual queue observations identify skips and admission results when present; otherwise admission remains unknown/rejected. Scheduler rejection does not establish capacity or model refusal. Missing observations stay unknown; no extra eligibility probes run. Schema/label unknown is not exposure. Deposits precede beneficiary meals by sequence; contributor meals excluded. Stock-window time is sampled, not exact. Other hall withdrawals are not traced at the settlement-event boundary; global food accounting remains authoritative. If complete=false, all counts are observed partial records, not negative evidence."};
    }
}
