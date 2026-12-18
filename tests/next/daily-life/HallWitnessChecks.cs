using System.Numerics;
using System.Text.Json;
using Fronglet.Persistence;
using Fronglet.Simulation;

// The fixture sits alongside, not within, the uncontrolled model-choice matrix.
// "requireWiring" never synthesizes the callback; a missing production hook fails.
internal static class HallWitnessChecks
{
    private static void Put(Frong f,Vector2 p,Vector2 facing)=>HallKnowledgeChecks.At(f,p,facing);
    private static HallObservation? Memory(SimulationWorld w,Guid actor)=>w.CaptureSettlements().HallKnowledge?.SingleOrDefault(k=>k.ActorId==actor)?.Halls.SingleOrDefault();
    private static SettlementOffer? CheckMeal(SimulationWorld w,Frong f)=>w.GetSettlementOffers(f).FirstOrDefault(o=>o.Action=="check_hall");
    private static void Resolve(SimulationWorld w)
    {
        for(int i=0;i<4000&&w.SettlementGoals.Count>0;i++)w.Step(.05f);
        if(w.SettlementGoals.Count!=0)throw new InvalidOperationException("Hall witness fixture did not finish its finite trip.");
    }
    private static bool Balanced(SimulationWorld w,double initial)=>Math.Abs(initial+w.FoodProducedForDiagnostics-w.FoodConsumedForDiagnostics-w.FoodSupplyForDiagnostics())<.001;
    private static bool Invalid(Action act){try{act();return false;}catch(InvalidDataException){return true;}}
    private static (SimulationWorld w,Frong donor,Frong other,Frong blind,BuildingState hall) Prepare(bool enabled,bool observeOnly)
    {
        var w=HallProvisioningChecks.Fixture();var hall=w.Buildings.Single();
        var donor=w.Creatures[0];var other=w.Creatures[1];var blind=w.Creatures[2];w.HallOpportunityDiagnostics=new();
        w.DailyLifeCandidateEnabled=true;w.HallMealWitnessEnabled=enabled;w.HallMealWitnessObserveOnly=observeOnly;
        Put(other,w.FindLand(hall.Center-new Vector2(48,0)),Vector2.UnitX);
        Put(blind,w.FindLand(hall.Center-new Vector2(40,0)),-Vector2.UnitX);
        return(w,donor,other,blind,hall);
    }
    private static void Deposit(SimulationWorld w,Frong donor,BuildingState hall,bool requireWiring)
    {
        HallKnowledgeChecks.Deposit(w,donor,hall); // real TakeFood + finite DepositItem
        // Independent source tree intentionally lacks the coordinator's event call.
        // Test the owned post-transaction handler at its boundary there; never in the integration gate.
        if(!requireWiring && w.TrackHallMealWitness && Memory(w,donor.Id)?.LastDeposit is null)
            w.ObserveHallMealDeposit(donor.Id,hall.Id,"mushroom",1);
    }
    internal static void Run(Action<bool,string> check,bool requireWiring)
    {
        var (w,donor,eater,blind,hall)=Prepare(true,false);
        double initial=w.FoodSupplyForDiagnostics();
        check(Memory(w,eater.Id)?.LastDeposit==null && CheckMeal(w,eater)==null,"Witness: cold initial state has no historical food claim");
        check(w.CanSee(eater,hall.Center)&&!w.CanSee(blind,hall.Center),"Witness: the scene contains an actual sighted and a non-sighted bystander");
        var before=WorldSnapshots.Capture(w);
        Deposit(w,donor,hall,requireWiring);
        check(Memory(w,eater.Id)?.LastDeposit is {Food:"mushroom",OwnTransfer:false}&&Memory(w,donor.Id)?.LastDeposit is {OwnTransfer:true}&&Memory(w,blind.Id)?.LastDeposit==null,"Witness: only the physical donor and actual bystander record the positive transfer");
        check(w.Buildings.Single().SleepingSlots.Length==3&&Balanced(w,initial),"Witness: acquisition does not change sleep slots, resources or transaction cost");
        var cue=Memory(w,eater.Id)!.LastDeposit;Put(eater,eater.Position,-Vector2.UnitX);
        var outside=CheckMeal(w,eater);check(outside?.Label==SimulationWorld.HallCheckLabel(cue)&&outside.Label.Contains("Food now unknown")&&outside.HallCheckLocation!=null,"Witness: an unseen remembered hall can mention its past deposit but never asserts present stock");
        var saved=WorldSnapshots.Capture(w);var ctrl=WorldSnapshots.Restore(saved);ctrl.DailyLifeCandidateEnabled=true;ctrl.HallMealWitnessObserveOnly=true;
        var original=ctrl.GetSettlementOffers(ctrl.Creatures[1]);var candidate=w.GetSettlementOffers(eater);
        check(original.Count==candidate.Count&&original.Zip(candidate).All(pair=>pair.First==pair.Second with{Label=pair.First.Label})&&original.Single(o=>o.Action=="check_hall").Label==SimulationWorld.PlainHallCheckLabel,"Witness: candidate changes only one label; action IDs/order, wait and every competing offer stay intact");
        check(!WorldSnapshots.Restore(saved).HallMealWitnessEnabled&&Memory(WorldSnapshots.Restore(saved),eater.Id)?.LastDeposit==cue,"Witness: v3 restores dated evidence, not the experimental switch");
        check(Memory(WorldSnapshots.Restore(before),eater.Id)?.LastDeposit==null,"Witness: restoring pre-deposit checkpoint does not invent a future memory");
        var gates=w.SettlementGoals.Count;w.GetSettlementOffers(eater);w.GetSettlementOffers(eater);
        check(w.SettlementGoals.Count==gates&&hall.Stock["mushroom"]==1&&eater.PendingRequest==null,"Witness: observation never schedules an inference, selects a goal, or reserves stock");
        var trace=w.HallOpportunityDiagnostics!;
        var wait=HallOpportunityTraceChecks.OneAsync(w,eater,"wait").GetAwaiter().GetResult();
        check(wait.Applied&&wait.Selected==null&&hall.Stock["mushroom"]==1,"Witness: a fake-provider wait passes real dispatch/Apply without a visit");
        var chosen=HallOpportunityTraceChecks.OneAsync(w,eater,"witness_check").GetAwaiter().GetResult();
        check(chosen.Applied&&chosen.Selected?.Action=="check_hall"&&hall.Stock["mushroom"]==1,"Witness: the exact conditional option reaches provider prompt + schema and commits only to walking");
        var onRoute=WorldSnapshots.Capture(w);
        Resolve(w);check(hall.Stock["mushroom"]==0&&w.FoodConsumedForDiagnostics==1&&Balanced(w,initial)&&w.RecentSettlementEvents.Any(x=>x.Kind=="hall_meal"&&x.ActorId==eater.Id),"Witness: different consumer actually arrives and debits one existing portion; no bonus food");
        using var report=JsonDocument.Parse(JsonSerializer.Serialize(HallOpportunityReport.Build(trace.Rows,w.Time,trace.Complete)));
        var funnel=report.RootElement.GetProperty("reasonCounts").GetProperty("witnessFunnel");
        check(funnel.GetProperty("bystanderObservations").GetInt32()==1&&funnel.GetProperty("validatedWithCueText").GetInt32()==2&&funnel.GetProperty("linkedJourneys").GetInt32()==1&&funnel.GetProperty("linkedNoncontributorDebits").GetInt32()==1,"Witness: matched observation, two dispatches, alternative, real arrival and noncontributor debit stay separate");
        var empty=WorldSnapshots.Restore(saved);empty.DailyLifeCandidateEnabled=true;empty.HallMealWitnessEnabled=true;
        var emptyEater=empty.Creatures[1];Put(empty.Creatures[0],empty.Buildings.Single().Center,Vector2.UnitX);
        check(empty.TakeStoredItem(empty.Creatures[0].Id,empty.Buildings.Single().Id,"mushroom")&&CheckMeal(empty,emptyEater)==outside,"Witness: another creature can withdraw food unseen; full and depleted hidden halls still send identical offers");
        var result=Choose(empty,emptyEater);Resolve(empty);
        check(result&&empty.FoodConsumedForDiagnostics==0&&emptyEater.LastIntent.Contains("no available meal")&&Memory(empty,emptyEater.Id)?.LastDeposit is null&&Balanced(empty,initial),"Witness: no food on actual arrival is recorded honestly and old evidence is cleared");
        var missing=WorldSnapshots.Restore(onRoute);missing.Buildings.Clear();Resolve(missing);
        check(Memory(missing,eater.Id)==null&&missing.FoodConsumedForDiagnostics==0&&missing.SettlementGoals.Count==0,"Witness: destroyed target is discovered at the remembered destination, never replaced by another hall");
        var fed=WorldSnapshots.Restore(onRoute);fed.Creatures[1].Hunger=8;Resolve(fed);
        check(fed.Buildings.Single().Stock["mushroom"]==1&&fed.FoodConsumedForDiagnostics==0&&fed.SettlementGoals.Count==0,"Witness: lost hunger on a real trip leaves the hall food untouched");
        w=WorldSnapshots.Restore(saved);w.HallMealWitnessEnabled=true;var f=w.Creatures[1];f.Hunger=35;
        check(CheckMeal(w,f)==null,"Witness: personally observed food does not manufacture a meal offer below the existing appetite threshold");
        f.Hunger=50;f.Action="meditate";check(CheckMeal(w,f)==null,"Witness: remembering a transfer cannot interrupt meditation");f.Action="wait";
        w=WorldSnapshots.Restore(before);w.HallMealWitnessEnabled=true;f=w.Creatures[1];f.Energy=90;
        bool committed=w.StartFoodPlan(f.Id,w.Creatures[0].Id,w.Creatures[0].Position.X,w.Creatures[0].Position.Y);
        Deposit(w,w.Creatures[0],w.Buildings.Single(),requireWiring);
        f.FacingDirection=-Vector2.UnitX;f.FaceTarget=null;
        check(committed&&Memory(w,f.Id)?.LastDeposit!=null&&CheckMeal(w,f)==null,"Witness: ordinary hunger cannot replace the existing personal food commitment");
        w=WorldSnapshots.Restore(saved);w.HallMealWitnessEnabled=true;f=w.Creatures[1];
        for(int i=0;i<930;i++)w.Step(.05f);
        Put(f,f.Position,-Vector2.UnitX);
        check(CheckMeal(w,f)?.Label==SimulationWorld.PlainHallCheckLabel,"Witness: after the bounded sighting interval only the ordinary location remains eligible");
        var ss=saved.Settlements!;var row=ss.HallKnowledge!.Single(k=>k.ActorId==eater.Id);
        HallActorKnowledge Bad(HallDepositCue d)=>row with{Halls=row.Halls.Select(h=>h with{LastDeposit=d}).ToList()};
        foreach(var d in new[]{new HallDepositCue(double.NaN,"mushroom",false),new(w.Time+1,"mushroom",false),new(-1,"mushroom",false),new(cue!.At,"timber",false)})
            check(Invalid(()=>WorldSnapshots.Restore(saved with{Settlements=ss with{HallKnowledge=ss.HallKnowledge!.Select(k=>k.ActorId==row.ActorId?Bad(d):k).ToList()}})),"Witness: malformed or impossible saved food sighting rejected");
        var (off,src,observer,_,dest)=Prepare(false,false);Deposit(off,src,dest,true);
        check(Memory(off,observer.Id)?.LastDeposit==null&&!off.HallOpportunityDiagnostics!.Rows.Any(r=>r.Data is HallWitnessObserved),"Witness: disabled route does not create food facts or diagnostic events");
        var blocked=WorldSnapshots.Restore(onRoute);var blockedActor=blocked.Creatures[1];blocked.HallOpportunityDiagnostics=new();
        // Deliberately invalidate the route in this control only; never move actors in measured trials.
        Put(blockedActor,new(-1000,-1000),Vector2.UnitX);blockedActor.Action="settle";blocked.Step(.05f);
        check(blocked.SettlementGoals.Count==0&&blocked.Buildings.Single().Stock["mushroom"]==1&&blocked.HallOpportunityDiagnostics.Rows.Any(r=>r.Data is HallPhysical{Stage:"route_blocked"}),"Witness: navigation failure terminates the real journey without a remote meal");
        VerifyRollbacks(check,before,onRoute,WorldSnapshots.Capture(empty));
        VerifyGateAndMatrix(check);
        // Full two-model-request proof is intentionally reserved for the delivered event hook.
        if(requireWiring)VerifyRealParcelHook(check);
    }
    private static bool Choose(SimulationWorld w,Frong f)
    {
        var c=w.Capture(f);int i=c.SettlementOffers?.ToList().FindIndex(o=>o.Action=="check_hall")??-1;if(i<0)return false;
        f.PendingRequest=c.RequestId;return w.Apply(new(c,new("settle"+i,f.Position,"Staged check only")));
    }
    private static void VerifyRealParcelHook(Action<bool,string> check)
    {
        var (w,donor,eater,blind,hall)=Prepare(true,false);var trace=w.HallOpportunityDiagnostics!;double start=w.FoodSupplyForDiagnostics();
        var food=w.Foods.Single();Put(donor,food.Position,Vector2.UnitX);
        check(w.TakeFood(donor.Id,food.Id,2)&&food.Portions==0,"Wiring: surplus is two existing mushrooms, not test-generated stock");
        Put(donor,hall.Center-new Vector2(18,0),Vector2.UnitX);Put(eater,hall.Center-new Vector2(48,0),Vector2.UnitX);
        var selected=HallOpportunityTraceChecks.OneAsync(w,donor,"parcel").GetAwaiter().GetResult();
        check(selected.Applied&&selected.Selected?.Action==SimulationWorld.ShareSpare&&hall.Stock.GetValueOrDefault("mushroom")==0,"Wiring: real queued request may choose the ordinary surplus offer; selection transfers nothing");
        Resolve(w);
        check(donor.PersonalInventory.Count("mushroom")==1&&hall.Stock.GetValueOrDefault("mushroom")==1&&Memory(w,eater.Id)?.LastDeposit is {OwnTransfer:false,Food:"mushroom"},"Wiring: parcel physical arrival transfers exactly once and only then creates witness evidence");
        Put(eater,eater.Position,-Vector2.UnitX);var choice=HallOpportunityTraceChecks.OneAsync(w,eater,"witness_check").GetAwaiter().GetResult();Resolve(w);
        using var root=JsonDocument.Parse(JsonSerializer.Serialize(HallOpportunityReport.Build(trace.Rows,w.Time,trace.Complete)));
        check(choice.Applied&&hall.Stock["mushroom"]==0&&w.FoodConsumedForDiagnostics==1&&Balanced(w,start)&&
            root.RootElement.GetProperty("observedVoluntaryChainBeneficiaries").EnumerateArray().Single().GetGuid()==eater.Id,
            "Wiring: both scripted provider choices join actual adopted parcel, deposit, distinct consumer arrival and finite meal");
        var ledger=root.RootElement;
        Console.WriteLine("HALL_WITNESS_SCRIPTED_FUNNEL "+JsonSerializer.Serialize(new{mode="two-scripted-http-choices",deposited=ledger.GetProperty("deposited").GetInt32(),debited=ledger.GetProperty("mealDebits").GetInt32(),differentBeneficiaries=ledger.GetProperty("strictNoncontributorBeneficiaries").GetArrayLength(),observedChoiceChains=ledger.GetProperty("observedVoluntaryChainBeneficiaries").GetArrayLength(),witness=ledger.GetProperty("reasonCounts").GetProperty("witnessFunnel"),conserved=Balanced(w,start),modelAdoptionMeasured=false}));
        // Hearing alone is not delivery evidence. Here the co-located listener sees the hall but not the donor behind its facing cone.
        (w,donor,eater,blind,hall)=Prepare(true,false);food=w.Foods.Single();Put(donor,food.Position,Vector2.UnitX);
        check(w.TakeFood(donor.Id,food.Id,1),"Wiring: second visibility fixture begins with actual collected food");
        Put(donor,hall.Center-new Vector2(35,0),Vector2.UnitX);Put(eater,hall.Center-new Vector2(18,0),Vector2.UnitX);
        Put(blind,hall.Center,Vector2.UnitX);blind.Action="sleep";
        check(w.CanSee(eater,hall.Center)&&!w.CanSee(eater,donor.Position)&&w.CanHear(eater,donor.Position)&&w.DepositItem(donor.Id,hall.Id,"mushroom"),"Wiring: actor can hear a nearby donor, but only sees the destination");
        check(Memory(w,eater.Id)?.LastDeposit==null&&Memory(w,blind.Id)?.LastDeposit==null,"Wiring: hearing, proximity or sleeping by the hall acquires no witnessed food claim");
        (w,donor,eater,blind,hall)=Prepare(true,false);food=w.Foods.Single();Put(donor,food.Position,Vector2.UnitX);
        bool has=w.TakeFood(donor.Id,food.Id);Put(donor,hall.Center-new Vector2(35,0),-Vector2.UnitX);
        check(has&&!w.CanSee(donor,hall.Center)&&w.DepositItem(donor.Id,hall.Id,"mushroom")&&Memory(w,donor.Id)?.LastDeposit==null,
            "Wiring: a range-valid depositor facing away cannot invent a direct sighting or visit");
    }
    private static void VerifyRollbacks(Action<bool,string> check,WorldSave before,WorldSave onRoute,WorldSave terminal)
    {
        string tmp=Path.Combine(Path.GetTempPath(),"fronglet-witness-db-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(tmp);
        try{
            var lib=new WorldLibrary(tmp);var s=lib.Create("Witness fixture",before.Settings,[new(){RegistryId="ground-default",ApiModelId="fixture"},new(){RegistryId="sun-default",ApiModelId="fixture"}]);
            lib.Save(s.Entry.Id,"Fixture",before,s.Profiles);lib.Save(s.Entry.Id,"Fixture",onRoute,s.Profiles);
            var prior=lib.ListBackups(s.Entry.Id).First();
            var rolled=lib.RestoreBackup(s.Entry.Id,prior.BackupId,terminal,s.Profiles).World;
            check(Memory(rolled,rolled.Creatures[1].Id)?.LastDeposit==null&&rolled.Buildings.Single().Stock.GetValueOrDefault("mushroom")==0,"Witness: actual SQLite rollback removes both post-checkpoint evidence and deposit");
            var newer=lib.ListBackups(s.Entry.Id).First();var forward=lib.RestoreBackup(s.Entry.Id,newer.BackupId,WorldSnapshots.Capture(rolled),s.Profiles).World;
            check(forward.Buildings.Single().Stock.GetValueOrDefault("mushroom")==0&&forward.SettlementGoals.Count==0&&forward.Creatures[0].PersonalInventory.Count("mushroom")==1,"Witness: unsaved roll-forward restores the actual withdrawal without re-deposit or double debit");
        }finally{Directory.Delete(tmp,true);}
    }
    private static void VerifyGateAndMatrix(Action<bool,string> check)
    {
        string dir=Path.Combine(Path.GetTempPath(),"fronglet-witness-matrix-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
        try{
            var options=new HallMatrixOptions([4317],["ordinary","carried-surplus"],30,15,65536,"witness");
            var m=HallAcceptanceMatrix.Prepare(dir,options,HallAcceptanceChecks.TestSetup(),new());var ordered=m.Trials;
            check(ordered.All(t=>t.State=="planned")&&ordered.Select(t=>t.Variant).SequenceEqual(new[]{"witness-control","witness-candidate","witness-candidate","witness-control"}),"Witness: matched ordinary and finite-surplus matrix counterbalances AB then BA");
            foreach(var pair in ordered.GroupBy(t=>t.PairId)){
                var worlds=pair.Select(t=>HallAcceptanceMatrix.ReadFrozen(dir,m,t.Id).Restore()).ToArray();
                check(pair.Select(t=>t.FrozenHash).Distinct().Count()==1&&worlds.All(w=>w.DailyLifeCandidateEnabled&&w.TrackHallMealWitness&&w.CaptureSettlements().HallKnowledge==null)&&worlds.Count(w=>w.HallMealWitnessEnabled)==1,"Witness: exact bytes/IDs, cold evidence, alternatives, both original parcel policies matched; presentation differs");
            }
        }finally{Directory.Delete(dir,true);}
    }
}
