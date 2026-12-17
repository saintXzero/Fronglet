using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Fronglet.Inference;
using Fronglet.Inference.Backends;
using Fronglet.Persistence;
using Fronglet.Simulation;
namespace Fronglet.PlanAcceptance;

// This runner does not supply a promise, start a conversation, place food or script an actor's choice.
internal static class PairTrial
{
    internal static async Task<int> Run(string[] args,CancellationToken cancel)
    {
        bool live=args[0]=="pair-live";
        if(args.Length!=(live?6:4)||!int.TryParse(args[2],out int seconds)||seconds<(live?30:5)||seconds>180||args[3] is not ("control-first" or "candidate-first"))
            throw new ArgumentException("pair-mock NEW_REPORT.json 5..180 control-first|candidate-first; pair-live NEW_REPORT.json 30..180 ORDER COPIED_WORLD.sqlite BORROWED_SPEC.json");
        var path=Path.GetFullPath(args[1]);if(Path.GetExtension(path)!=".json"||File.Exists(path))throw new IOException("Use a fresh JSON aggregate report.");
        WorldSave input;LlamaCppLaunchSpec[] specs=[];
        if(live)
        {
            if(Path.GetExtension(args[4]).ToLowerInvariant()!=".sqlite"||new FileInfo(args[5]).Length>32768)throw new InvalidDataException("Expected private frozen SQLite copy and bounded sidecar.");
            input=SqliteWorldStore.Load(args[4]);specs=JsonSerializer.Deserialize<LlamaCppLaunchSpec[]>(File.ReadAllText(args[5]),new JsonSerializerOptions{PropertyNameCaseInsensitive=true,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow})??[];
            if(specs.Length!=2||specs.Any(s=>s.Mode!="borrowed")||input.ModelProfiles is not{Length:2}||input.Settings.Mode!="real")throw new InvalidDataException("Exact saved pair and two explicitly pinned borrowed bindings required. No servers will be started or stopped.");
        }
        else input=WorldSnapshots.Capture(new SimulationWorld(new(){Seed=4317,InitialPopulation=2,StartWithEgg=false,Mode="mock"}));
        var verified=WorldSnapshots.Restore(input);
        if(verified.Creatures.Count!=2||verified.Creatures.Any(f=>f.IsDead||f.ModelProfile!=f.Species+"-default")||
           verified.Creatures.Select(f=>f.Species).Distinct().Count()!=2||input.Settings.FixedStepSeconds!=.05f||
           input.Gameplay?.PersonalPlans?.Count>0||input.Gameplay?.ConversationReflections?.Count>0)throw new InvalidDataException("Need an ordinary intact Ground/Sun pair with no preseeded plans or reflections.");
        var frozen=JsonSerializer.SerializeToUtf8Bytes(input);var hash=Convert.ToHexString(SHA256.HashData(frozen));
        List<object> arms=[];using var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);bool finished=false;
        try
        {
            using var workload=live?BackendWorkloadLock.Acquire():null;
            foreach(bool enable in args[3]=="control-first"?new[]{false,true}:new[]{true,false})
            {
                var world=WorldSnapshots.Restore(JsonSerializer.Deserialize<WorldSave>(frozen)!);world.PracticalPlansEnabled=enable;
                if(live)
                {
                    await using var fleet=await LlamaCppFleet.OpenAsync(input.ModelProfiles!,specs,cancel);
                    var local=new LocalInferenceProvider(fleet.RuntimeProfiles,fleet.Client){RequireFullAllowance=true};
                    await local.ValidateAsync(cancel);var measure=await Window(world,local,local,seconds,cancel,input.ModelProfiles!.Max(p=>p.RequestTimeoutSeconds));
                    var released=await fleet.ReleaseAsync();if(released.Count==0||released.Any(r=>r.Mode!="borrowed"||r.Outcome!="borrowed-untouched"||r.RemoteQuiescenceProven))throw new InvalidDataException("Borrowed binding release not attested within its limits.");
                    arms.Add(new{candidate=enable,measure,borrowedBindingsClosedLocally=released.Count,remoteQuiescence="unknown"});
                }
                else arms.Add(new{candidate=enable,measure=await Window(world,new MockInferenceProvider(),null,seconds,cancel,5)});
            }
            finished=true;
        }
        finally
        {
            JsonSerializer.Serialize(stream,new{schema=1,complete=finished,mode=live?"verified-borrowed-live":"rule-based-synthetic",exactPairInputSha256=hash,secondsPerArm=seconds,order=args[3],headless=true,scriptedChoices=false,stagedOpportunity=false,arms},
                new JsonSerializerOptions{WriteIndented=true});
        }
        Console.WriteLine("FRONGLET_PLEDGE_PAIR_OK arms=2; output contains counts only");return 0;
    }
    private static async Task<object> Window(SimulationWorld world,IInferenceProvider provider,LocalInferenceProvider? local,int seconds,CancellationToken cancel,int timeout)
    {
        int queued=0,applied=0,rejected=0,drainedNotApplied=0,summaryOffers=0,selected=0;
        var profiles=new HashSet<string>();var plans=new HashSet<Guid>();var pending=new HashSet<Guid>();var accepted=new HashSet<Guid>();var declined=new HashSet<Guid>();var failed=new HashSet<Guid>();var delivered=new HashSet<Guid>();
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(TimeSpan.FromSeconds(seconds+30));
        int deadline=timeout*(world.Settings.Minds.Planning=="off"?4:6)+15;
        await using var scheduler=new CognitionScheduler(provider,world.Settings.Minds.InferencePermits,Math.Max(1,world.Settings.PopulationCap),deadline){
            DecisionQueued=c=>{queued++;profiles.Add(c.ModelProfile);if(c.ReviewGoals?.Any(k=>k is "offer_promised_portion" or "gather_food_for_peer")==true)summaryOffers++;}
        };
        double start=world.Time,accum=0,last=0;
        var clock=Stopwatch.StartNew();
        void Sample()
        {
            foreach(var session in world.Conversations)foreach(var line in session.Lines)if(line.Delivery=="delivered"&&line.Id is {} id)delivered.Add(id);
            foreach(var actor in world.Creatures)
            {
                var p=world.PlanFor(actor.Id);if(p==null)continue;plans.Add(p.Id);
                if(p.Pledge?.Receipt=="pending")pending.Add(p.Id);
                if(p.Given==1)accepted.Add(p.Id);if(p.Pledge?.Receipt=="rejected")declined.Add(p.Id);if(p.Status=="failed")failed.Add(p.Id);
            }
        }
        long? attemptsBefore=local?.HttpRequests;
        try
        {
            while(clock.Elapsed.TotalSeconds<seconds)
            {
                limit.Token.ThrowIfCancellationRequested();double now=clock.Elapsed.TotalSeconds;
                while(scheduler.TryTake(out var res)&&res!=null)
                {
                    if(res.Decision.ReflectionGoal is "offer_promised_portion" or "gather_food_for_peer")selected++;
                    if(world.Apply(res))applied++;else rejected++;
                }
                double delta=Math.Min(now-last,.25);last=now;world.AdvanceConversationPresentation(delta);accum+=delta*world.Settings.SimulationSpeed;
                while(accum>=.05){world.Step(.05f,false);accum-=.05;Sample();}
                world.QueueDecisions(scheduler);await Task.Delay(20,limit.Token);
            }
        }
        finally
        {
            world.CancelCognition();await scheduler.DrainAsync(TimeSpan.FromSeconds(10));
            while(scheduler.TryTake(out var r)&&r!=null)drainedNotApplied++;
        }
        Sample();
        if(scheduler.Active!=0||scheduler.ActivePermits!=0||queued!=applied+rejected+drainedNotApplied)throw new InvalidOperationException("Run does not account for every queued decision at drain.");
        return new{simulatedSeconds=Math.Round(world.Time-start,3),wallIncludingDrainSeconds=Math.Round(clock.Elapsed.TotalSeconds,3),queued,applied,rejected,drainedNotApplied,activeProfiles=profiles.Order().ToArray(),
            deliveredTurns=delivered.Count,voluntaryGoalsOffered=summaryOffers,selectedGoalsIncludingStale=selected,startedDistinctPlans=plans.Count,observedPendingDistinctPlans=pending.Count,
            actualTransferredPlans=accepted.Count,declinedPlans=declined.Count,failedPlans=failed.Count,peakPermits=scheduler.PeakPermits,
            providerIncludesReadiness=local!=null,chatPostsAtStart=attemptsBefore,chatPostsIncludingDrain=local?.HttpRequests,explicitRetries=local?.Retries,
            inputTokensWithCompleteCoverage=local?.InputTokens,outputTokensWithCompleteCoverage=local?.TotalOutputTokens,reasoningTokensWithCompleteCoverage=local?.ReasoningTokens,
            caution="Observed plan counts only; a non-occurrence is a non-occurrence. No rendered, capacity, or general behavior claim."};
    }
}
