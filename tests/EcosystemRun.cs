using System.Diagnostics;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Simulation;
using Fronglet.Persistence;
internal static class EcosystemRun
{
    public static async Task RunAsync(bool final=false,bool policy=false)
    {
        var profiles=ModelConfigurationStore.Read(Path.Combine(Directory.GetCurrentDirectory(),"config"));
        var results=new List<object>();
        try{foreach(var phase in policy?new[]{(Population:40,Seconds:60)}:final?new[]{(Population:2,Seconds:15),(Population:10,Seconds:20),(Population:40,Seconds:120)}:new[]{(Population:2,Seconds:30),(Population:10,Seconds:45),(Population:20,Seconds:60),(Population:40,Seconds:90)})
        {
            Console.WriteLine($"SOAK_START population={phase.Population} target_wall_seconds={phase.Seconds}");
            await LocalModelSetup.EnsureLoadedAsync(profiles,default);var provider=new LocalInferenceProvider(profiles);await provider.ValidateAsync(default);
            var world=new SimulationWorld(new(){InitialPopulation=phase.Population,PopulationCap=40,Mode="real",DecisionIntervalSeconds=3});
            // An isolated autonomous world: finite existing food, resource hints and no injected dialogue.
            foreach(var tree in world.Props.Where(p=>p.Kind=="tree").OrderBy(p=>System.Numerics.Vector2.DistanceSquared(p.Position,world.Creatures[0].Position)).Take(3))world.DesignateTree(tree.Id);
            long queued=0,received=0,accepted=0,errors=0;int activePeak=0,pendingPeak=0,groupPeak=0,largestGroup=0;var errorKinds=new Dictionary<string,int>();var timings=new List<double>();
            var timer=Stopwatch.StartNew();double nextStep=0,nextStatus=15;
            await using(var scheduler=new CognitionScheduler(provider,profiles.Sum(p=>p.ConcurrencyLimit),40,profiles.Max(p=>p.RequestTimeoutSeconds)+5))
            {
                while(timer.Elapsed.TotalSeconds<phase.Seconds)
                {
                    var tick=Stopwatch.StartNew();
                    while(scheduler.TryTake(out var result))
                    {
                        if(result==null)continue;received++;if(result.Error!=null){errors++;errorKinds[result.Error]=errorKinds.GetValueOrDefault(result.Error)+1;}
                        if(world.Apply(result))accepted++;
                    }
                    world.Step(.05f);queued+=world.QueueDecisions(scheduler);tick.Stop();timings.Add(tick.Elapsed.TotalMilliseconds);
                    activePeak=Math.Max(activePeak,scheduler.Active);pendingPeak=Math.Max(pendingPeak,scheduler.Pending);groupPeak=Math.Max(groupPeak,world.Conversations.Count);largestGroup=Math.Max(largestGroup,world.Conversations.Select(c=>c.Participants.Count).DefaultIfEmpty(0).Max());
                    if(world.Creatures.Any(f=>!float.IsFinite(f.Health)||!world.CanWalk(f.Position)))throw new Exception("Autonomous world left valid simulation bounds");
                    if(timer.Elapsed.TotalSeconds>=nextStatus){Console.WriteLine($"SOAK_PROGRESS population={phase.Population} wall_s={timer.Elapsed.TotalSeconds:0} completed={provider.Completed} failed={provider.Failed} groups={world.Conversations.Count}");nextStatus+=15;}
                    nextStep+=.05;int wait=(int)Math.Max(1,(nextStep-timer.Elapsed.TotalSeconds)*1000);await Task.Delay(wait);
                }
            }
            timings.Sort();string scratch=Path.Combine("work","ecosystem-check","phase-"+phase.Population+".sqlite");var snapshot=WorldSnapshots.Capture(world);SqliteWorldStore.Save(scratch,snapshot);var loaded=WorldSnapshots.Restore(SqliteWorldStore.Load(scratch));
            bool persisted=loaded.Creatures.Count==world.Creatures.Count&&loaded.Time==world.Time&&loaded.CaptureEconomy().Creatures.Sum(c=>c.Items.Sum(i=>i.Quantity))==world.CaptureEconomy().Creatures.Sum(c=>c.Items.Sum(i=>i.Quantity));
            if(!persisted)throw new Exception("Autonomous checkpoint failed round-trip");
            var resultRow=new{population=phase.Population,wallSeconds=timer.Elapsed.TotalSeconds,simulationSeconds=world.Time,steps=timings.Count,queued,received,accepted,errorResults=errors,errorKinds,completedDecisions=provider.Completed,failedDecisions=provider.Failed,httpRequests=provider.HttpRequests,retries=provider.Retries,failureReasons=provider.FailureReasons,responseFailures=provider.ResponseFailures,inputTokens=provider.InputTokens,outputTokens=provider.TotalOutputTokens,knownOutputTokenSubtotal=provider.OutputTokens,reasoningTokens=provider.ReasoningTokens,engineRejectedActions=world.RejectedActions,activeClientPeak=activePeak,queuedClientPeak=pendingPeak,groupPeak,largestGroup,physicsAndSchedulingMeanMs=timings.Average(),physicsAndSchedulingP95Ms=timings[(int)(timings.Count*.95)],physicsAndSchedulingMaxMs=timings.Max(),living=world.Creatures.Count(f=>!f.IsDead),averageHunger=world.Creatures.Average(f=>f.Hunger),memories=world.Creatures.Sum(f=>f.Memories.Count),perceptions=world.Creatures.Sum(f=>f.Perceptions.Count),tradeOffers=world.TradeOffers.Count,personalItems=world.Creatures.Sum(f=>f.PersonalInventory.Items.Sum(i=>i.Quantity)),checkpointRoundTrip=persisted};results.Add(resultRow);Console.WriteLine("SOAK_PHASE "+JsonSerializer.Serialize(resultRow));
        }
        }finally{await LocalModelSetup.ReleaseOwnedAsync();}
        Directory.CreateDirectory("reports/measurements");string path=policy?"reports/measurements/2026-11-28-autonomous-policy.json":final?"reports/measurements/2026-11-28-autonomous-final.json":"reports/measurements/2026-11-28-autonomous-models.json";
        File.WriteAllText(path,JsonSerializer.Serialize(new{description="Isolated real-model autonomous ecosystems, no rendered frame/FPS measurement, no scripted conversations. Individual phases use a fresh finite-food world. Client activity is not GPU prediction concurrency.",models=profiles.Select(p=>new{p.ApiModelId,p.ConcurrencyLimit,p.ContextLength}),phases=results},new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine("FRONGLET_ECOSYSTEM_RUN_OK "+path);
    }
}
