using System.Numerics;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Simulation;
internal static class ObservationReviewChecks
{
    public static async Task RunAsync(Action<bool,string> check)
    {
        using(var gate=new InferencePermits(2))
        {
            using var first=await gate.AcquireAsync(1,default);using var stop=new CancellationTokenSource();var blocked=gate.AcquireAsync(2,stop.Token).AsTask();await Task.Delay(10);stop.Cancel();bool canceled=false;try{using var unused=await blocked;}catch(OperationCanceledException){canceled=true;}
            check(canceled&&gate.InUse==1,"canceling a partial two-permit reservation releases its partial allocation without leaking or deadlocking");
        }
        var w=new SimulationWorld(new(){InitialPopulation=2});w.Props.Clear();var f=w.Creatures[0];var other=w.Creatures[1];f.Position=f.PreviousPosition=new(760,490);other.Position=other.PreviousPosition=new(790,490);f.Hunger=20;f.Energy=85;f.NextMeditation=.01;other.NextMeditation=10000;other.NextDecision=10000;w.Step(.05f);
        var provider=new HeldReviewProvider();await using var scheduler=new CognitionScheduler(provider,2,4,5);
        check(w.QueueDecisions(scheduler)==1&&f.Action=="meditate"&&f.PendingRequest!=null,"a calm due Frong sits for one queued self-review decision");
        for(int i=0;i<100&&provider.Context==null;i++)await Task.Delay(5);
        check(scheduler.Active==1&&scheduler.ActivePermits==2&&provider.Context?.MeditationMode==true,"one meditation reserves two inference permits without launching two competing actor decisions");
        check(provider.Context!.ReviewContext.Contains("health")&&provider.Context.ReviewContext.Contains("Traits")&&provider.Context.ReviewGoals!.Contains("explore"),"meditation context includes own needs, emotions, personality, memories and engine-offered goals");
        var start=f.Position;for(int i=0;i<10;i++)w.Step(.05f);check(f.Position==start&&w.QueueDecisions(scheduler)==0,"meditation is stationary and cannot queue another decision while pending");
        var middle=WorldSnapshots.Restore(WorldSnapshots.Capture(w));check(middle.Creatures[0].Action=="wait"&&middle.Creatures[0].MeditationCount==0,"saving an in-flight meditation never fabricates a completed reflection on reload");
        provider.Release.SetResult(new("reflect",f.Position,"Review",ReflectionSummary:"I want to learn more about my companions.",ReflectionGoal:"explore"));
        DecisionResult? result=null;for(int i=0;i<100&&!scheduler.TryTake(out result);i++)await Task.Delay(5);
        check(result!=null&&w.Apply(result)&&f.MeditationCount==1&&f.MeditationSummary.Contains("companions")&&f.LastSpeech==null,"a valid review saves its small intention summary without speaking it or changing numeric stats directly");
        var restored=WorldSnapshots.Restore(JsonSerializer.Deserialize<WorldSave>(JsonSerializer.Serialize(WorldSnapshots.Capture(w)))!);
        check(restored.Creatures[0].MeditationSummary==f.MeditationSummary&&restored.Creatures[0].ConsideredGoal=="explore"&&restored.Creatures[0].EventJournal.Any(e=>e.Type=="self_review"),"reflection summaries, goals, schedule and journal survive snapshot rollback state");
        f.Action="wait";var invalidContext=w.Capture(f) with{MeditationMode=true,ReviewGoals=["wait"]};f.PendingRequest=invalidContext.RequestId;float health=f.Health;
        check(!w.Apply(new(invalidContext,new("reflect",f.Position,"Invalid",ReflectionSummary:"I am king now.",ReflectionGoal:"become_king")))&&f.MeditationCount==1&&f.Health==health,"an unoffered reflection goal cannot grant authority or mutate needs");
        var observed=new SimulationWorld(new(){InitialPopulation=5});observed.Props.Clear();var observer=observed.Creatures[0];var skilled=observed.Creatures[1];var distant=observed.Creatures[4];observer.Position=new(760,490);skilled.Position=new(790,490);distant.Position=observed.FindLand(new(1100,490));observer.FaceTarget=skilled.Position;observer.Relationships[skilled.Id]=80;
        observed.PlayerGiveItem(skilled.Id,"apple",2);observed.GiveItem(skilled.Id,observer.Id,"apple");observed.GiveItem(skilled.Id,observer.Id,"apple");
        check(observer.EventJournal.Count(e=>e.Type=="gift")==2&&!distant.EventJournal.Any(e=>e.Type=="gift"),"actual exchanges trigger local, attributed observations without global knowledge leakage");
        var graph=observed.PerceivedHierarchy(observer);check(graph.Single(n=>n.PersonId==observer.Id).LooksUpTo==skilled.Id&&observed.PerceivedHierarchy(distant).All(n=>n.PersonId!=skilled.Id),"admiration edges arise from personal relationship and witnessed help; another Frong can see a different hierarchy");
        var life=observed.CaptureLifecycle();var birth=Guid.NewGuid();observed.RestoreLifecycle(life with{Frongs=life.Frongs.Select(s=>s.Id==observer.Id?s with{LifeStage="juvenile",AgeSeconds=0,GrowthProgress=0,BirthEggId=birth}:s).ToList(),HatchedEggIds=life.HatchedEggIds.Append(birth).ToList()});observed.Step(.05f);
        check(observed.PerceivedHierarchy(observer).Single(n=>n.PersonId==skilled.Id).Role=="elder-like companion","elder-like impressions require personally noticing an already grown companion and helpful evidence");
        for(int i=0;i<2;i++)observer.EventJournal.Add(new(Guid.NewGuid(),"group_organized",skilled.Id,790,490,observed.Time,.2f,true,"I saw this companion organize a gathering.",skilled.Id));
        foreach(var follower in observed.Creatures.Where(c=>c.Id!=skilled.Id).Take(3))observer.EventJournal.Add(new(Guid.NewGuid(),"deference",follower.Id,760,490,observed.Time,.25f,false,"I heard this companion say they trust the other's lead.",follower.Id,skilled.Id));
        check(observed.PerceivedHierarchy(observer).Single(n=>n.PersonId==skilled.Id).Role=="possible big boss"&&skilled.WorkRole=="","multiple independent social signals can support a provisional leader impression without assigning a global job or ruler");
        observer.EventJournal.Add(new(Guid.NewGuid(),"deference",skilled.Id,790,490,observed.Time,.25f,false,"I heard reciprocal respect.",skilled.Id,observer.Id));graph=observed.PerceivedHierarchy(observer);
        bool cycles=graph.Any(node=>{var seen=new HashSet<Guid>{node.PersonId};var at=node.LooksUpTo;while(at is {} id){if(!seen.Add(id))return true;at=graph.FirstOrDefault(n=>n.PersonId==id)?.LooksUpTo;}return false;});check(!cycles,"contradictory perceived deference cannot create an infinite hierarchy-tree cycle");
        var save=WorldSnapshots.Restore(WorldSnapshots.Capture(observed));check(save.Creatures[0].EventJournal.SequenceEqual(observer.EventJournal)&&save.PerceivedHierarchy(save.Creatures[0]).Single(n=>n.PersonId==skilled.Id).Role=="possible big boss","event evidence and the resulting subjective hierarchy survive save/rollback");
        for(int i=0;i<200;i++)observed.PublishEvent("work_completed",skilled.Position,skilled.Id,.2f,"A companion finished useful work.",skilled.Id);
        check(observer.EventJournal.Count==160,"observation history is bounded even during repeated work events");
        var noise=new SimulationWorld(new(){InitialPopulation=2});noise.Props.Clear();var ear=noise.Creatures[0];ear.Position=new(800,490);ear.FacingDirection=Vector2.UnitX;var stone=new WorldProp(Guid.NewGuid(),"rock",PlotTerrain.At(new(770,490)));noise.Props.Add(stone);noise.ResolveStoneImpact(stone.Id,20);
        check(ear.EventJournal.Any(e=>e.Type=="impact")&&!ear.Beliefs.Values.Any(b=>b.Status=="dead"),"a rock impact can be heard behind a Frong without inventing a death or attacker");
    }
    private sealed class HeldReviewProvider:IInferenceProvider
    {
        public string Label=>"TEST";public volatile DecisionContext? Context;public TaskCompletionSource<Decision> Release=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<Decision> DecideAsync(DecisionContext context,CancellationToken token){Context=context;return Release.Task.WaitAsync(token);}
    }
}
