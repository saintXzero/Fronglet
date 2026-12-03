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
        public LocalInferenceProvider Provider(string run,bool baseline=false,int? seed=null)=>new(Setup.Profiles)
        {V035SpeechForEvaluation=baseline,EvaluationSeed=seed,CaptureRejectedSpeechForEvaluation=true,RequireFullAllowance=true,EvaluationTrace=attempt=>Row(new{kind="http_attempt",run,attempt})};
    }
    private static async Task PrivateRun(string config,string output,string experiment,TimeSpan limit,Func<RunContext,Task> run)
    {
        var setup=NamedSetupStore.ReadExport(config);using var workload=BackendWorkloadLock.Acquire();
        string path=Path.GetFullPath(output),relative=Path.GetRelativePath(Directory.GetCurrentDirectory(),path);
        if(!Path.IsPathRooted(relative)&&relative!=".."&&!relative.StartsWith(".."+Path.DirectorySeparatorChar,StringComparison.Ordinal)&&!relative.StartsWith("work"+Path.DirectorySeparatorChar,StringComparison.Ordinal))throw new ArgumentException("Output must be private: outside the repository or inside ignored work/.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var writer=new StreamWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read)){AutoFlush=true};
        object gate=new();void Row(object data){lock(gate)writer.WriteLine(JsonSerializer.Serialize(data));}
        using var stop=new CancellationTokenSource(limit);ConsoleCancelEventHandler handler=(_,e)=>{e.Cancel=true;stop.Cancel();};Console.CancelKeyPress+=handler;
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
        }
        Console.WriteLine("Private evaluation: "+path);
    }
    public static Task HallAsync(string config,string output,int seconds,int simulatedSeconds)
    {
        if(seconds is <30 or >300||simulatedSeconds is <15 or >300)throw new ArgumentOutOfRangeException(nameof(seconds),"Use 30–300 wall seconds and 15–300 simulated seconds.");
        return PrivateRun(config,output,"living-hall-adoption-v1",TimeSpan.FromMinutes(8),async rc=>
    {
        var snap=WorldSnapshots.Capture(HallProvisioningChecks.Fixture());
        var world=WorldSnapshots.Restore(snap with{Settings=rc.Setup.CopyInto(snap.Settings with{Mode="real"})});
        if(world.Creatures.GroupBy(f=>f.Species).Any(g=>g.Count()>rc.Setup.Profiles.Single(p=>p.RegistryId==g.Key+"-default").MaxFrongs))throw new InvalidOperationException("Owner profile cap cannot support the three-actor fixture.");
        double initial=world.FoodSupplyForDiagnostics(),start=world.Time;int offered=0,selected=0,accepted=0,results=0;
        var hall=world.Buildings.Single(b=>b.Kind=="town_hall");
        rc.Row(new{kind="staged_fixture",generosityBiased=true,mechanicalFixture="HallProvisioningChecks (separate scripted test)",hall.Id,hall.ConsumedTimber,hall.Stock,initialFood=initial,actors=world.Creatures.Select(f=>new{f.Id,f.Name,f.Species,f.Personality,f.Hunger,f.Energy}),world.Time});
        var provider=rc.Provider("hall");await provider.ValidateAsync(rc.Stop);rc.Row(new{kind="effective_backend",models=provider.ObserveBindings()});
        var scheduler=rc.Scheduler(provider,c=>{var choices=c.SettlementOffers?.Where(o=>o.Action=="provision_hall").ToArray()??[];offered+=choices.Length;rc.Row(new{kind="decision_queued",c.RequestId,c.CreatureId,c.ModelProfile,provisionOffers=choices,summary=c.SummaryMode,meditation=c.MeditationMode});});
        rc.SafeToRelease=false;var clock=Stopwatch.StartNew();double trialWall=0;
        try
        {
            while(clock.Elapsed.TotalSeconds<seconds&&world.Time-start<simulatedSeconds)
            {
                rc.Stop.ThrowIfCancellationRequested();world.QueueDecisions(scheduler);
                while(scheduler.TryTake(out var result))
                {
                    var d=result!;results++;string action=d.Decision.Action;
                    bool chose=action.StartsWith("settle",StringComparison.Ordinal)&&int.TryParse(action[6..],out int index)&&index>=0&&d.Context.SettlementOffers is{} offers&&index<offers.Count&&offers[index].Action=="provision_hall";
                    if(chose)selected++;bool applied=world.Apply(d);if(chose&&applied)accepted++;
                    rc.Row(new{kind="decision_result",d.Context.RequestId,d.Context.CreatureId,action,chose,applied,d.Error,d.ErrorDetail,d.Timing});
                }
                world.Step(.05f);await Task.Delay(50,rc.Stop);
            }
        }
        finally
        {
            trialWall=clock.Elapsed.TotalSeconds;world.CancelCognition();await rc.Drain(scheduler);
            while(scheduler.TryTake(out var discarded))rc.Row(new{kind="post_trial_discard",discarded!.Context.RequestId,discarded.Error,discarded.Timing});
            var events=world.RecentSettlementEvents;var deposits=events.Where(e=>e.Kind=="hall_food_deposited").ToArray();var meals=events.Where(e=>e.Kind=="hall_meal").ToArray();
            var contributors=deposits.Select(d=>d.ActorId).Distinct().ToHashSet();
            var beneficiaries=meals.Where(m=>!contributors.Contains(m.ActorId)&&deposits.Any(d=>d.TargetId==m.TargetId&&d.Resource==m.Resource&&d.Time<=m.Time)).Select(m=>m.ActorId).Distinct().ToArray();
            double final=world.FoodSupplyForDiagnostics(),delta=initial+world.FoodProducedForDiagnostics-world.FoodConsumedForDiagnostics-final;
            rc.Row(new{kind="hall_result",trialWallSeconds=trialWall,cleanupInclusiveWallSeconds=clock.Elapsed.TotalSeconds,simulatedSeconds=world.Time-start,offered,selected,accepted,results,events=world.SettlementEventCounts,recentEvents=events,eventBufferComplete=world.SettlementEventCounts.Values.Sum()<=events.Count,plans=world.CaptureHallProvisions(),deposits,meals,beneficiaries,adoption=world.SettlementEventCounts.GetValueOrDefault("hall_provision_completed")>0&&beneficiaries.Length>0,initial,final,consumed=world.FoodConsumedForDiagnostics,produced=world.FoodProducedForDiagnostics,unexplainedFoodDelta=delta,conserved=Math.Abs(delta)<.001,usage=Usage(provider),scheduler.PeakPermits,scheduler.PeakPending});
            if(Math.Abs(delta)>=.001)throw new InvalidOperationException("Food conservation failed; inspect private evidence.");
        }
    });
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
