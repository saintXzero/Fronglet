using System.Numerics;
using Fronglet.Simulation;
using Fronglet.Inference;
using Fronglet.Persistence;

internal static class KitchenShiftChecks
{
    internal static SimulationWorld Fixture(bool raw=false)
    {
        var world=new SimulationWorld(new WorldSettings{Seed=4317,StartWithEgg=false,InitialPopulation=2,PopulationCap=40,
            DayLengthSeconds=360,Mode="mock",StartingHunger=24,StartingEnergy=80});
        // Disposable finite scenario, not natural prevalence. Place a normal restaurant with the observer tool
        // close to (but not on) a real, reachable, visible shore. No ingredients or paid work appear at selection.
        var f=world.Creatures[0];world.Props.Clear();world.Foods.Clear();
        var shores=world.Terrain.Plots.Select(p=>p.Center).Where(p=>world.CanWalk(p)&&new[]{new Vector2(20,0),new(-20,0),new(0,20),new(0,-20)}.Any(d=>world.Terrain.IsWater(p+d))).ToArray();
        foreach(var p in world.Terrain.Plots.OrderBy(p=>p.Y).ThenBy(p=>p.X))
        {
            var c=p.Center+new Vector2(20,20);var at=c-new Vector2(0,20);
            f.Position=f.PreviousPosition=f.Target=at;f.FacingDirection=Vector2.UnitY;f.FaceTarget=c;f.Action="wait";
            var found=shores.Any(s=>world.CanSee(f,s)&&Vector2.DistanceSquared(at,s)<90*90&&Navigation.Route(world,at,s).Count>0&&Navigation.Route(world,s,c).Count>0);
            if(!world.CanPlaceBuilding("restaurant",p.Center)||!world.CanWalk(c+new Vector2(0,30))||!world.CanWalk(at)||!found)continue;
            var b=world.PlaceBuilding("restaurant",p.Center)!;
            world.Creatures[1].Position=world.Creatures[1].PreviousPosition=world.Creatures[1].Target=at;
            world.Creatures[1].FacingDirection=Vector2.UnitY;world.Creatures[1].FaceTarget=c;
            world.AutonomousWorkCandidateEnabled=true;
            if(!world.TakeSharedItem(f.Id,"fishing_rod"))throw new Exception("fixture resource: expected one existing shared rod");
            if(raw){b.Stock["raw_fish"]=1;world.Inventory["raw_fish"]=1;} // explicitly staged ingredient arm
            return world;
        }
        throw new Exception("No suitable fixture restaurant location for seed 4317.");
    }

    private static IReadOnlyList<SettlementOffer> Offers(SimulationWorld w,Frong f,bool integrated)=>
        integrated?w.Capture(f).SettlementOffers!:w.WithAutonomousWorkOffer(f,w.GetSettlementOffers(f));

    private static bool Select(SimulationWorld w,Frong f,bool integrated,bool accept=true)
    {
        var c=w.Capture(f);
        var offers=integrated?c.SettlementOffers!:w.WithAutonomousWorkOffer(f,c.SettlementOffers!);
        var i=offers.ToList().FindIndex(o=>o.Action==SimulationWorld.AutonomousKitchenAction);
        if(i<0)return false;
        if(!integrated&&accept)return w.TryAcceptAutonomousWork(f,offers[i]);
        c=c with{SettlementOffers=offers};f.PendingRequest=c.RequestId;
        return w.Apply(new(c,new(accept?"settle"+i:"wait",f.Position,"Fixture selection.")));
    }

    private static void Tick(SimulationWorld w,Frong f,bool integrated)
    {
        if(integrated)w.Step(.1f,false);
        else{w.RestoreTime(w.Time+.1);w.CheckAutonomousWorkInterruption(f);w.StepAutonomousWork(f,.1f);}
    }

    private static void Until(SimulationWorld w,Frong f,bool integrated,Func<bool> done)
    {
        for(int i=0;i<1000&&!done();i++)Tick(w,f,integrated);
        if(!done())throw new Exception("Did not reach physical stage: "+f.Action+" / "+f.LastIntent);
    }
    private static SettlementOffer? Shift(SimulationWorld w,Frong f,bool integrated)=>Offers(w,f,integrated).FirstOrDefault(o=>o.Action==SimulationWorld.AutonomousKitchenAction);
    internal static void Run(bool integrated,Action<bool,string> check)
    {
        var w=Fixture();var f=w.Creatures[0];var b=w.Buildings.Single();
        w.AutonomousWorkCandidateEnabled=false;var baseline=Offers(w,f,integrated);
        check(baseline.All(o=>o.Action!=SimulationWorld.AutonomousKitchenAction),"default/control has no one-meal offer");
        w.AutonomousWorkCandidateEnabled=true;var offered=Offers(w,f,integrated);
        check(offered.Take(baseline.Count).SequenceEqual(baseline)&&offered.Count==baseline.Count+1,"one distinct optional choice appended after all control options");
        check(offered.Last().TargetId==b.Id&&offered.Last().FoodKind=="fishing_rod"&&offered.Last().Label.Contains("catch"),"job identifies actual kitchen, catch prerequisite, time cost and one-meal consequence");
        var priorRng=w.RandomState;var priorRevision=w.SaveRevision;var priorJournal=f.EventJournal.Count;
        check(w.InspectKitchenWork(f) is {FreePlaces:3,VisibleRawFish:0,NeedsCatch:true,TravelPlots:>0},"inspection shows observed vacancy, empty raw store and estimated travel");
        check(w.RandomState==priorRng&&w.SaveRevision==priorRevision&&f.EventJournal.Count==priorJournal,"inspecting work does not advance RNG, add memories or mutate world state");
        check(Select(w,f,integrated,false)&&b.WorkerIds.Count==0&&f.WorkplaceId==null&&b.Stock.Count==0,"declining by waiting does not enroll anyone, change stock or reserve a job");
        var frozen=WorldSnapshots.Capture(w);
        SimulationWorld Fresh(){var x=WorldSnapshots.Restore(frozen);x.AutonomousWorkCandidateEnabled=true;return x;}
        w=Fresh();f=w.Creatures[0];b=w.Buildings.Single();var before=w.FoodSupplyForDiagnostics();
        var pos=f.Position;check(Select(w,f,integrated)&&f.Action=="fish"&&f.Position==pos&&b.WorkerIds.SequenceEqual([f.Id]),"accept reserves exactly one specific vacancy without teleportation or producing resources");
        Until(w,f,integrated,()=>f.Action=="cook");
        check(b.Stock.GetValueOrDefault("raw_fish")==1&&w.Inventory["raw_fish"]==1&&w.FoodProducedForDiagnostics==1,"physical catch adds one raw fish, counted once despite aggregate allocation");
        check(f.Position!=pos&&f.WorkProgress==0&&f.PersonalInventory.Count("fishing_rod")==1,"actor walked to shore, worked, retained its actual single rod");
        var mid=WorldSnapshots.Capture(w);var midWorld=WorldSnapshots.Restore(mid);
        check(midWorld.Creatures[0].WorkRole==f.WorkRole&&midWorld.Creatures[0].WorkplaceId==b.Id&&midWorld.Creatures[0].Action=="cook"&&midWorld.Buildings[0].Stock["raw_fish"]==1,"mid-shift snapshot preserves worker, progress phase and finite input");
        Until(w,f,integrated,()=>f.WorkplaceId==null);
        check(b.Stock.GetValueOrDefault("raw_fish")==0&&w.Inventory["raw_fish"]==0&&b.Stock.GetValueOrDefault("meals_served")==1&&w.Foods.Count(x=>x.Kind=="cooked_fish"&&x.Portions==1)==1,"one existing physical cook transaction debits raw and creates one real served Food");
        check(f.WorkRole==""&&!b.WorkerIds.Contains(f.Id)&&w.FoodSupplyForDiagnostics()-before==1,"single shift releases place; net supply is exactly the one fish caught");
        for(int i=0;i<160;i++)Tick(w,f,integrated);
        check(b.Stock["meals_served"]==1&&w.FoodProducedForDiagnostics==1,"former temporary employee never restarts generic work on its own");
        var cooked=w.Foods.Single(q=>q.Kind=="cooked_fish");
        f.Position=f.PreviousPosition=cooked.Position;f.FaceTarget=b.Center;
        var observer=w.Creatures[1];observer.Position=observer.PreviousPosition=cooked.Position;
        check(w.TakeFood(observer.Id,cooked.Id)&&observer.PersonalInventory.Count("cooked_fish")==1&&cooked.Portions==0,"served food is accessible through ordinary finite pickup by a different actor");
        check(w.ConsumeCarriedFood(observer.Id,"cooked_fish")&&observer.PersonalInventory.Count("cooked_fish")==0,"ordinary consumption debits the other actor's real portion");
        w=Fresh();f=w.Creatures[0];b=w.Buildings[0];var stale=Shift(w,f,integrated)!;
        f.Hunger=76;check(Shift(w,f,integrated)==null&&!w.TryAcceptAutonomousWork(f,stale),"survival hunger suppresses offer and invalidates snapshot choice");
        f.Hunger=22;f.Energy=20;check(Shift(w,f,integrated)==null,"tired actor can rest rather than accept");
        f.Energy=80;f.FacingDirection=-Vector2.UnitY;f.FaceTarget=f.Position-Vector2.UnitY;check(Shift(w,f,integrated)==null,"unseen kitchen and nonlocal stock do not leak a job");
        w=Fresh();f=w.Creatures[0];b=w.Buildings[0];stale=Shift(w,f,integrated)!;
        b.WorkerIds.AddRange([Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid()]);
        check(Shift(w,f,integrated)==null&&!w.TryAcceptAutonomousWork(f,stale)&&f.WorkplaceId==null,"newly filled 3/3 workplace cannot overbook");
        b.WorkerIds.Clear();check(w.DropItem(f.Id,"fishing_rod")&&Shift(w,f,integrated)==null&&!w.TryAcceptAutonomousWork(f,stale),"a loose or lost rod is not somebody's equipped rod");
        w=Fresh();f=w.Creatures[0];b=w.Buildings[0];f.Action="eat";check(Shift(w,f,integrated)==null,"existing self-care action is not stolen by work");f.Action="sleep";
        check(Shift(w,f,integrated)==null,"sleep is protected even with sufficient energy");
        w=Fresh();f=w.Creatures[0];b=w.Buildings[0];check(w.DepositItem(f.Id,b.Id,"fishing_rod")&&f.PersonalInventory.Count("fishing_rod")==0,"fixture moves its existing rod into the actual kitchen store");
        stale=Shift(w,f,integrated)!;check(stale.FoodKind=="take_kitchen_rod"&&stale.Label.Contains("into my pack"),"separate offer discloses collection from that specific visible kitchen");
        check(Select(w,f,integrated)&&b.Stock["fishing_rod"]==0&&w.Inventory["fishing_rod"]==0&&f.PersonalInventory.Count("fishing_rod")==1,"selected finite rod transfer debits the exact communal quantity once");
        check(w.CancelKitchenShift(f.Id)&&b.Stock["fishing_rod"]==0&&f.PersonalInventory.Count("fishing_rod")==1,"cancel does not mint a return or teleport the collected tool");
        w=Fresh();f=w.Creatures[0];b=w.Buildings[0];w.DepositItem(f.Id,b.Id,"fishing_rod");stale=Shift(w,f,integrated)!;w.TakeStoredItem(w.Creatures[1].Id,b.Id,"fishing_rod");
        check(!w.TryAcceptAutonomousWork(f,stale)&&f.WorkplaceId==null&&w.Creatures[1].PersonalInventory.Count("fishing_rod")==1,"taken kitchen rod invalidates the offer without a fallback to someone else's tool");
        w=Fresh();f=w.Creatures[0];b=w.Buildings[0];Select(w,f,integrated);w.DropItem(f.Id,"fishing_rod");Tick(w,f,integrated);
        check(f.WorkplaceId==null&&b.WorkerIds.Count==0&&b.Stock.GetValueOrDefault("raw_fish")==0,"tool lost in flight aborts with no free catch or stuck vacancy");
        w=Fresh();f=w.Creatures[0];b=w.Buildings[0];Select(w,f,integrated);f.Hunger=75;Tick(w,f,integrated);
        check(f.WorkplaceId==null&&f.Action!="fish"&&b.WorkerIds.Count==0,"hunger interrupts an accepted shift and releases its vacancy");
        w=Fresh();f=w.Creatures[0];b=w.Buildings[0];Select(w,f,integrated);f.Energy=15;Tick(w,f,integrated);
        check(f.WorkplaceId==null&&b.WorkerIds.Count==0,"fatigue interrupts work rather than forcing production");
        w=Fresh();f=w.Creatures[0];b=w.Buildings[0];Select(w,f,integrated);f.Held=true;Tick(w,f,integrated);
        check(f.WorkplaceId==null&&!b.WorkerIds.Contains(f.Id)&&w.FoodProducedForDiagnostics==0,"pickup cannot keep a kitchen job or complete its output remotely");
        w=Fresh();f=w.Creatures[0];b=w.Buildings[0];f.HomeId=b.Id;w.RestoreTime(w.Settings.DayLengthSeconds*.6);check(w.IsNight&&Shift(w,f,integrated)==null,"night home rest competes with work before acceptance");
        w=Fresh();f=w.Creatures[0];b=w.Buildings[0];stale=Shift(w,f,integrated)!;w.Buildings.Remove(b);
        check(!w.TryAcceptAutonomousWork(f,stale)&&f.WorkplaceId==null,"missing workplace fails without retargeting another");
        w=Fresh();f=w.Creatures[0];b=w.Buildings[0];Select(w,f,integrated);b.WorkerIds.Remove(f.Id);Tick(w,f,integrated);
        check(f.WorkplaceId==null&&w.FoodProducedForDiagnostics==0,"loss of assigned workplace seat cancels without production");
        w=WorldSnapshots.Restore(mid);w.AutonomousWorkCandidateEnabled=true;f=w.Creatures[0];b=w.Buildings[0];
        check(w.CancelKitchenShift(f.Id)&&!w.CancelKitchenShift(f.Id)&&b.WorkerIds.Count==0&&b.Stock["raw_fish"]==1&&w.Inventory["raw_fish"]==1,"idempotent cancellation after catching never refunds or deletes actual stock");
        w=WorldSnapshots.Restore(mid);f=w.Creatures[0];b=w.Buildings[0];Tick(w,f,integrated);
        check(f.WorkplaceId==null&&b.Stock["raw_fish"]==1,"loading without candidate opts out of unfinished shift without stock change");
        w=Fixture(true);f=w.Creatures[0];b=w.Buildings[0];stale=Shift(w,f,integrated)!;
        check(stale.FoodKind=="raw_fish"&&w.DropItem(f.Id,"fishing_rod")&&Shift(w,f,integrated)!=null,"a locally stocked kitchen can offer cook-only work without a rod");
        check(Select(w,f,integrated)&&f.Action=="cook","stocked shift starts cook, not a gratuitous extra catch");b.Stock["raw_fish"]=0;w.Inventory["raw_fish"]=0;Tick(w,f,integrated);
        check(f.WorkplaceId==null&&w.Foods.Count==0,"depleted input while en route stops without creating a meal");
        w=Fixture(true);f=w.Creatures[0];b=w.Buildings[0];Select(w,f,integrated);Until(w,f,integrated,()=>f.WorkplaceId==null);
        check(w.Foods.Count(q=>q.Kind=="cooked_fish"&&q.Portions==1)==1&&w.FoodProducedForDiagnostics==0&&b.Stock["raw_fish"]==0,"cook-only shift converts one pre-existing input; no new fish counted");
        w=Fresh();f=w.Creatures[0];b=w.Buildings[0];w.Foods.Add(new Food(0,w.FindLand(b.Center+new Vector2(0,30)),"cooked_fish"){Portions=1});
        check(Shift(w,f,integrated)==null,"a visible plated meal removes the empty-counter opportunity");
        check(w.AssignWorker(b.Id,f.Id,"both")&&!w.CancelKitchenShift(f.Id)&&f.WorkplaceId==b.Id,"manual/service roles remain distinct and cannot be cancelled by temporary-shift API");
        TestSqlite(mid,integrated,check);
    }

    private static void TestSqlite(WorldSave mid,bool integrated,Action<bool,string> check)
    {
        var path=Path.Combine(Path.GetTempPath(),"fronglet-work04-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(path);
        try{
            var lib=new WorldLibrary(path);var profiles=ModelConfigurationStore.NormalizeAndValidate([new(){RegistryId="ground-default",ApiModelId="work-fixture-ground"},new(){RegistryId="sun-default",ApiModelId="work-fixture-sun"}]);
            var id=Guid.NewGuid().ToString("N");lib.Save(id,"Shift",mid,profiles);var w=lib.Load(id).World;w.AutonomousWorkCandidateEnabled=true;
            var f=w.Creatures[0];var b=w.Buildings[0];check(f.Action=="cook"&&f.WorkplaceId==b.Id&&b.Stock["raw_fish"]==1,"SQLite reload resumes only the exact pending transaction");
            Until(w,f,integrated,()=>f.WorkplaceId==null);lib.Save(id,"Shift",WorldSnapshots.Capture(w),profiles);
            var prior=lib.ListBackups(id).Single();var rollback=lib.RestoreBackup(id,prior.BackupId).World;
            check(rollback.Creatures[0].Action=="cook"&&rollback.Buildings[0].Stock["raw_fish"]==1&&!rollback.Foods.Any(q=>q.Kind=="cooked_fish"&&q.Portions>0),"actual SQLite rollback replaces completed meal with its prior input, not both");
            rollback.AutonomousWorkCandidateEnabled=true;Until(rollback,rollback.Creatures[0],integrated,()=>rollback.Creatures[0].WorkplaceId==null);
            check(rollback.Foods.Count(q=>q.Kind=="cooked_fish"&&q.Portions==1)==1&&rollback.Buildings[0].Stock["raw_fish"]==0,"replaying rolled-back shift produces exactly one serving and zero raw fish");
        }finally{Directory.Delete(path,true);}
    }
}
