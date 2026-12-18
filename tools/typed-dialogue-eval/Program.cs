using System.Collections.Concurrent;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Simulation;

internal static class TypedDialogueEval
{
    internal static readonly JsonSerializerOptions Json=new(){IncludeFields=true};
    internal static string Hash(object value)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value,Json))).ToLowerInvariant();
    internal static bool[] Order(int scenario,int replicate)=> (scenario+replicate)%2==0?[false,true]:[true,false];
    internal static int BudgetedTurns(DialogueFixtures.Spec spec,int freeTurns)=>spec.Free?freeTurns:1;
    internal static string ContextHash(DecisionContext c)=>Hash(c with{RequestId=Guid.Empty});
    private static async Task<int> Main(string[] args)
    {
        try
        {
            if(args is ["--self-test"]){await EvaluationChecks.RunAsync();return 0;}
            bool taskCard=args.Length==8&&args[0]=="--live-task-card"&&(args[1] is "canonical" or "typed");
            bool grounded=args.Length==8&&args[0]=="--live-grounded"&&(args[1] is "canonical" or "typed" or "task-card");
            bool witness=args.Length==8&&args[0]=="--live-witness"&&(args[1] is "canonical" or "typed" or "task-card" or "grounded");
            if(!taskCard&&!grounded&&!witness&&(args.Length!=7||args[0]!="--live"))throw new ArgumentException("--self-test OR --live OR --live-task-card <canonical|typed> OR --live-grounded <canonical|typed|task-card> OR --live-witness <canonical|typed|task-card|grounded>, followed by <named-setup-export.json> <new-private.jsonl> <replicates 1-4> <free-turns 2-12, up to 16 for grounded/witness> <minutes 1-90> <model-seed-base>");
            string control=taskCard||grounded||witness?args[1]:"canonical",candidate=witness?"witness":grounded?"grounded":taskCard?"task-card":"typed";
            if(taskCard||grounded||witness)args=args.Skip(1).ToArray();
            int repeats=int.Parse(args[3]),turns=int.Parse(args[4]),minutes=int.Parse(args[5]),seed=int.Parse(args[6]);
            if(repeats is <1 or >4||(turns<2||turns>(grounded||witness?16:12))||minutes is <1 or >90||seed<0||seed>int.MaxValue-4)throw new ArgumentOutOfRangeException(nameof(args));
            await Live(args[1],args[2],repeats,turns,minutes,seed,control,candidate);return 0;
        }
        catch(Exception e){Console.Error.WriteLine(e.GetType().Name+": "+e.Message);return 1;}
    }
    private static void CheckPrivatePath(string path)
    {
        // Require an explicit private destination outside the checkout (or ignored
        // work/). Check both invocation location and actual tool build location.
        foreach(string start in new[]{Directory.GetCurrentDirectory(),AppContext.BaseDirectory})
        {
            for(DirectoryInfo? d=new DirectoryInfo(start);d!=null;d=d.Parent)
            {
                if(!Directory.Exists(Path.Combine(d.FullName,".git"))&&!File.Exists(Path.Combine(d.FullName,".git")))continue;
                string rel=Path.GetRelativePath(d.FullName,path);
                if(!Path.IsPathRooted(rel)&&rel!=".."&&!rel.StartsWith(".."+Path.DirectorySeparatorChar,StringComparison.Ordinal)&&!rel.StartsWith("work"+Path.DirectorySeparatorChar,StringComparison.Ordinal))throw new IOException("Use a private output outside the checkout or in ignored work/.");
                break;
            }
        }
    }
    private static async Task Live(string config,string output,int repeats,int turns,int minutes,int seedBase,string control,string candidate)
    {
        bool witness=candidate=="witness",grounded=candidate=="grounded",taskCard=candidate=="task-card";var cases=grounded||witness?DialogueFixtures.GroundedCases:taskCard?DialogueFixtures.TaskCardCases:DialogueFixtures.Cases;
        string Which(bool variant)=>Arm(variant,control,candidate);
        var setup=NamedSetupStore.ReadExport(config);string path=Path.GetFullPath(output);CheckPrivatePath(path);
        using var workload=BackendWorkloadLock.Acquire();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var writer=new StreamWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read)){AutoFlush=true};
        void Row(object data)=>writer.WriteLine(JsonSerializer.Serialize(data,Json));
        using var stop=new CancellationTokenSource(TimeSpan.FromMinutes(minutes));
        ConsoleCancelEventHandler handler=(_,e)=>{e.Cancel=true;stop.Cancel();};Console.CancelKeyPress+=handler;
        using var inventoryHttp=new HttpClient{Timeout=TimeSpan.FromSeconds(15)};
        bool managed=setup.Profiles.Any(p=>LocalModelSetup.UsesManagedEndpoint(p.Endpoint));
        async Task<ModelInstanceEvidence[]> Inventory(CancellationToken token)=>managed?(await LocalModelSetup.ReadInventoryAsync("http://127.0.0.1:1244/v1",inventoryHttp,token)).ToArray():[];
        ModelInstanceEvidence[] before=[];bool inventoryRead=false,safeToRelease=true,complete=false;
        try
        {
            before=await Inventory(stop.Token);inventoryRead=true;
            Row(new{kind="configuration",schema=2,control, candidate,controlArm=control,candidateArm=candidate,baseline=witness?"7e0dbf0f12b9b16808c670f59fb5e9898d290cf5":grounded?"51623817c9994d2ea04f2469ff6fb6e2a892e7b6":"c931ee09ebd18fad91894edde5f0ebc57ba1c34d",taskCardComparison=taskCard,groundedComparison=grounded,witnessComparison=witness,expectedPairs=cases.Length*repeats,expectedFrozenPairs=cases.Count(s=>!s.Free)*repeats,expectedFreePairs=cases.Count(s=>s.Free)*repeats,startedUtc=DateTimeOffset.UtcNow,setup,setupFingerprint=SetupFingerprint.Compute(setup.Profiles,setup.Minds),repeats,freeTurns=turns,minutes,seedBase,modelSeedEffectiveSupport="unknown: request field is sent; no host verification API",before,managed});
            await LocalModelSetup.EnsureLoadedAsync(setup.Profiles,stop.Token);
            for(int rep=0;rep<repeats;rep++)for(int index=0;index<cases.Length;index++)
            {
                stop.Token.ThrowIfCancellationRequested();var spec=cases[index];string pair=$"{spec.Name}/{rep}";int requestedSeed=seedBase+rep;
                if(DialogueFixtures.Exclusion(setup,spec) is {} reason){Row(new{kind="pair_skipped",pair,scenario=spec.Name,rep,reason});continue;}
                WorldSave snapshot;
                try{snapshot=WorldSnapshots.Capture(DialogueFixtures.Build(setup,spec,4317,rep,taskCard||grounded||witness));}
                catch(InvalidOperationException e){Row(new{kind="pair_skipped",pair,scenario=spec.Name,rep,reason="fixture not achieved: "+e.Message});continue;}
                bool[] order=Order(index,rep);string snapshotHash=Hash(snapshot);
                Row(new{kind="fixture",pair,scenario=spec.Name,rep,free=spec.Free,spec.Rubric,snapshotHash,snapshot,requestedSeed,order=order.Select(Which),controlArm=control,candidateArm=candidate,provenance="scripted disposable setup; raw snapshot is not owner save"});
                string? firstContext=null;RuntimeBindingObservation[]? firstBindings=null;bool pairComplete=true;var exclusions=new List<string>();int completedArms=0;
                foreach(bool variant in order)
                {
                    var w=DialogueFixtures.RestoreReady(snapshot);w.SpeechWitnessEvidenceEnabled=witness;var session=w.Conversations.Single();string arm=Which(variant);string run=pair+"/"+arm;
                    var attempts=new ConcurrentQueue<PromptAttempt>();var queued=new List<DecisionContext>();
                    var provider=new LocalInferenceProvider(setup.Profiles){TypedSpeechForEvaluation=arm=="typed",TaskCardSpeechForEvaluation=arm=="task-card",GroundedSpeechForEvaluation=arm=="grounded",WitnessSpeechCandidate=arm=="witness",EvaluationSeed=requestedSeed,CaptureRejectedSpeechForEvaluation=true,EvaluationTrace=attempts.Enqueue};
                    await provider.ValidateAsync(stop.Token);var bindings=provider.ObserveBindings();
                    bool sameBindings=firstBindings==null||firstBindings.SequenceEqual(bindings);firstBindings??=bindings;
                    Row(new{kind="arm_start",run,pair,arm,free=spec.Free,snapshotHash,requestedSeed,bindings,sameBindings});
                    if(!sameBindings){pairComplete=false;exclusions.Add("runtime binding/context/slots changed");Row(new{kind="arm_skipped",run,reason="runtime binding/context/slots changed"});break;}
                    var scheduler=new CognitionScheduler(provider,setup.Minds.InferencePermits,8,setup.Profiles.Max(p=>p.RequestTimeoutSeconds)*6+15){DecisionQueued=queued.Add};
                    safeToRelease=false;bool drained=false;int appliedCount=0,deliveredCount=0,turnResults=0;string ended="error_or_cancelled";string? contextHash=null;var armClock=Stopwatch.StartNew();
                    var initialParticipants=session.Participants.ToHashSet();
                    try
                    {
                        for(int turn=0;turn<BudgetedTurns(spec,turns);turn++)
                        {
                            stop.Token.ThrowIfCancellationRequested();
                            if(!w.Conversations.Contains(session)||!initialParticipants.SetEquals(session.Participants)){ended="conversation_closed_or_membership_changed";break;}
                            if(!w.ConversationReadySpeaker(session.NextSpeakerId)){ended="turn_not_ready";break;}
                            var actor=w.Creatures.Single(f=>f.Id==session.NextSpeakerId);int start=queued.Count;
                            var clock=Stopwatch.StartNew();int admitted=w.QueueDecisions(scheduler);
                            if(admitted!=1||queued.Count!=start+1||queued[^1].CreatureId!=actor.Id||!queued[^1].ConversationMode||w.Creatures.Count(f=>f.PendingRequest.HasValue)!=1)throw new InvalidOperationException("Normal queue did not admit exactly the active conversation turn.");
                            var c=queued[^1];if(witness&&c.SpeechPacket?.WitnessEvidence==null)throw new InvalidOperationException("Missing witness capture wiring; do not score fallback data.");if(turn==0)contextHash=ContextHash(c);
                            Row(new{kind="turn_context",run,pair,turn,contextHash=ContextHash(c),context=c,groundedBinding=arm=="grounded"&&c.SpeechPacket!=null?GroundedTurn.From(c):null,sessionId=session.Id,knownDelivered=session.Lines.Skip(session.HeardFrom.GetValueOrDefault(actor.Id,0)).Where(l=>l.WasHeardBy(actor.Id)).ToArray(),actorJournal=actor.EventJournal.ToArray(),actorPerceptions=actor.Perceptions.ToArray(),actor.MeditationSummary,actor.ConsideredGoal});
                            DecisionResult? result;while(!scheduler.TryTake(out result))await Task.Delay(20,stop.Token);
                            if(result==null||result.Context.RequestId!=c.RequestId)throw new InvalidOperationException("Unmatched result.");
                            turnResults++;int lineCount=session.Lines.Count;bool applied=w.Apply(result);if(applied)appliedCount++;
                            var newLine=session.Lines.Count>lineCount?session.Lines[^1]:null;
                            Row(new{kind="turn_result",run,pair,turn,c.RequestId,c.CreatureId,applied,result.Decision,result.Error,result.ErrorDetail,result.Timing,wallMilliseconds=clock.Elapsed.TotalMilliseconds,messageId=newLine?.Id});
                            // Normal virtual delivery; no physical simulation time is advanced while waiting for HTTP.
                            for(int tick=0;tick<500&&w.Conversations.Contains(session)&&!w.ConversationReadySpeaker(session.NextSpeakerId);tick++)
                            {stop.Token.ThrowIfCancellationRequested();w.Step(.05f);}
                            var line=newLine==null?null:session.Lines.FirstOrDefault(l=>l.Id==newLine.Id);
                            bool delivered=line is{Delivery:"delivered"}&&line.HeardBy?.Any(id=>id!=line.SpeakerId)==true;
                            if(delivered)deliveredCount++;
                            Row(new{kind="delivery_result",run,pair,turn,c.RequestId,messageId=line?.Id,line,deliveredToOther=delivered,virtualPresentation=true});
                            if(!w.Conversations.Contains(session)||!initialParticipants.SetEquals(session.Participants)){ended="conversation_closed_or_membership_changed";break;}
                            if(!w.ConversationReadySpeaker(session.NextSpeakerId)){ended="presentation_tick_cap";break;}
                            ended="turn_cap";
                        }
                    }
                    finally
                    {
                        w.CancelCognition();
                        try
                        {
                            await scheduler.DrainAsync(TimeSpan.FromSeconds(20));drained=true;safeToRelease=true;
                            while(scheduler.TryTake(out var discarded))Row(new{kind="discarded_result",run,pair,discarded!.Context.RequestId,discarded.Context.CreatureId,discarded.Decision,discarded.Error,discarded.Timing,reason="arm ended; never applied"});
                        }
                        finally
                        {
                            // Flush every observed attempt only after the drain attempt, never do file I/O in provider callbacks.
                            var rows=attempts.ToArray();foreach(var attempt in rows)Row(new{kind="http_attempt",run,pair,attempt});
                            var finalBindings=provider.ObserveBindings();bool bindingStable=bindings.SequenceEqual(finalBindings);
                            Row(new{kind="arm_end",run,pair,arm,free=spec.Free,ended,drained,traceComplete=drained&&rows.Count(a=>a.WasDispatched)==provider.HttpRequests,queued=queued.Count,turnResults,appliedCount,deliveredCount,contextHash,bindings=finalBindings,bindingStable,wallSeconds=armClock.Elapsed.TotalSeconds,usage=new{provider.Completed,provider.Failed,provider.HttpRequests,provider.DiscoveryRequests,provider.Retries,provider.SocialPlanRequests,provider.ReportedInputTokens,provider.OutputTokens,provider.InputTokens,provider.TotalOutputTokens,provider.ReasoningTokens,provider.VisibleOutputTokens,provider.FailureReasons,provider.ResponseFailures},transcript=session.Lines,diagnostics=w.ConversationDiagnostics});
                            bool armComplete=drained&&bindingStable&&(ended is "turn_cap" or "conversation_closed_or_membership_changed")&&turnResults>0;
                            pairComplete&=armComplete;if(armComplete)completedArms++;else exclusions.Add(arm+": incomplete arm, drain, binding or presentation");
                        }
                    }
                    if(firstContext==null)firstContext=contextHash;else if(firstContext!=contextHash){pairComplete=false;exclusions.Add("initial queued context mismatch");}
                }
                Row(new{kind="pair_end",pair,scenario=spec.Name,free=spec.Free,complete=pairComplete&&completedArms==2&&firstContext!=null,completedArms,exclusions,firstContextHash=firstContext,requirement="same initial queued context except RequestId; free later histories diverge"});
            }
            complete=true;
        }
        catch(Exception e){Row(new{kind="run_error",type=e.GetType().Name,detail=e.Message});throw;}
        finally
        {
            Console.CancelKeyPress-=handler;
            try
            {
                if(safeToRelease&&inventoryRead)
                {
                    try{using var cleanup=new CancellationTokenSource(TimeSpan.FromSeconds(45));var released=await LocalModelSetup.ReleaseOwnedAsync(cleanup.Token);Row(new{kind="cleanup",released});}
                    finally
                    {
                        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(15));var after=await Inventory(timeout.Token);bool preserved=before.All(b=>after.Contains(b));
                        Row(new{kind="inventory_after",preserved,after,managed});if(!preserved)throw new IOException("Pre-existing managed inventory changed; no further unload attempted.");
                    }
                }
                else Row(new{kind="cleanup",outcome="unresolved drain or inventory; do not unload"});
            }
            finally{Row(new{kind="run_end",complete,safeToRelease,finishedUtc=DateTimeOffset.UtcNow});}
        }
        Console.WriteLine("Private dialogue evaluation: "+path);
    }
    internal static string Arm(bool variant,string control="canonical",string candidate="typed")=>variant?candidate:control;
}
