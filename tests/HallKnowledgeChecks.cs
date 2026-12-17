using System.Numerics;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Persistence;
using Fronglet.Simulation;

// Explicit disposable fixtures. The measured runner never uses these scripted
// selections or changes actor state during measurement.
internal static class HallKnowledgeChecks
{
    internal static void At(Frong f,Vector2 point,Vector2 facing)
    {f.Position=f.PreviousPosition=f.Target=point;f.FacingDirection=facing;f.FaceTarget=null;f.Velocity=Vector2.Zero;f.Route.Clear();f.Action="wait";}
    internal static (SimulationWorld World,Frong Actor,BuildingState Hall) Known(bool stocked=false)
    {
        var w=HallProvisioningChecks.Fixture();var f=w.Creatures[0];var hall=w.Buildings.Single();
        f.Hunger=50;f.FacingDirection=Vector2.Normalize(hall.Center-f.Position);f.FaceTarget=null;
        w.KnownHallAccessForEvaluation=true;w.ObserveHallLocations(f);
        f.FacingDirection=-f.FacingDirection;
        if(stocked)Deposit(w,w.Creatures[1],hall);
        return(w,f,hall);
    }
    internal static void Deposit(SimulationWorld w,Frong donor,BuildingState hall)
    {
        var food=w.Foods.Single();At(donor,food.Position,Vector2.UnitX);
        if(!w.TakeFood(donor.Id,food.Id))throw new InvalidOperationException("Known hall fixture failed finite collection.");
        At(donor,hall.Center,Vector2.UnitX);
        if(!w.DepositItem(donor.Id,hall.Id,"mushroom"))throw new InvalidOperationException("Known hall fixture failed finite deposit.");
    }
    private static SettlementOffer? CheckOffer(SimulationWorld w,Frong f)=>w.GetSettlementOffers(f).SingleOrDefault(o=>o.Action=="check_hall");
    private static HallObservation[] Memory(SimulationWorld w,Frong f)=>w.CaptureSettlements().HallKnowledge?.SingleOrDefault(k=>k.ActorId==f.Id)?.Halls.ToArray()??[];
    private static bool Apply(SimulationWorld w,Frong f,DecisionContext c,string choice)
    {f.PendingRequest=c.RequestId;return w.Apply(new(c,new(choice,f.Position,"Scripted mechanical fixture only")));}
    private static bool Choose(SimulationWorld w,Frong f)
    {
        var c=w.Capture(f);int i=c.SettlementOffers?.ToList().FindIndex(o=>o.Action=="check_hall")??-1;return i>=0&&Apply(w,f,c,"settle"+i);
    }
    private static void UntilReleased(SimulationWorld w)
    {for(int i=0;i<4000&&w.SettlementGoals.Count>0;i++)w.Step(.05f);}
    private static bool Conserved(SimulationWorld w,double initial)=>Math.Abs(initial+w.FoodProducedForDiagnostics-w.FoodConsumedForDiagnostics-w.FoodSupplyForDiagnostics())<.001;
    private static bool ThrowsInvalid(Action run){try{run();return false;}catch(InvalidDataException){return true;}}

    internal static async Task RunAsync(Action<bool,string> check)
    {
        var w=HallProvisioningChecks.Fixture();var f=w.Creatures[0];var hall=w.Buildings.Single();
        f.Hunger=50;f.FacingDirection=Vector2.Normalize(f.Position-hall.Center);f.FaceTarget=null;
        w.KnownHallAccessForEvaluation=true;w.ObserveHallLocations(f);
        check(f.HomeId==hall.Id&&!w.CanSee(f,hall.Center)&&Memory(w,f).Length==0&&CheckOffer(w,f)==null,"Known hall HomeId and unseen world hall do not invent personal knowledge");
        (w,f,hall)=Known();
        check(!w.CanSee(f,hall.Center)&&Memory(w,f) is [{Source:"seen"}]&&Memory(w,f)[0].Location==new HallLocation(hall.Center.X,hall.Center.Y),"Known hall personal sight records only the observed location/source");
        var before=WorldSnapshots.Capture(w);var rng=w.RandomState;
        f.Hunger=35;check(CheckOffer(w,f)==null,"Known hall retains exact hunger threshold");
        f.Hunger=50;f.Action="sleep";check(CheckOffer(w,f)==null,"Known hall cannot offer unfamiliar activity to a sleeping actor");f.Action="wait";
        var empty=CheckOffer(w,f);check(empty is {HallCheckLocation:not null}&&empty.Label.Contains("food unknown")&&empty.Label.Contains("only if"),"Known hall offers an explicit conditional meal check with unknown stock");
        var control=WorldSnapshots.Restore(before);var controlActor=control.Creatures[0];
        check(!control.KnownHallAccessForEvaluation&&CheckOffer(control,controlActor)==null&&Memory(control,controlActor).Length==1,"Known hall restored memory does not enable default production control");
        double initial=w.FoodSupplyForDiagnostics();Deposit(w,w.Creatures[1],hall);
        check(CheckOffer(w,f)==empty&&w.RandomState==rng&&Conserved(w,initial),"Known hall unseen actual deposit cannot change the remembered-location offer or RNG");
        // Compare actual admission for the same captured option with and without
        // the unseen finite portion; neither can claim stock remotely.
        var noStock=WorldSnapshots.Restore(before);noStock.KnownHallAccessForEvaluation=true;
        var noStockActor=noStock.Creatures[0];var noStockHall=noStock.Buildings.Single();
        check(w.AcceptSettlementOffer(f,empty!)&&noStock.AcceptSettlementOffer(noStockActor,empty!)&&w.SettlementGoals.Single()==noStock.SettlementGoals.Single()&&hall.Stock["mushroom"]==1&&noStockHall.Stock.GetValueOrDefault("mushroom")==0&&Conserved(w,initial),"Known hall equal unseen-stock admissions reserve no food and select the identical physical goal");
        w.HallOpportunityDiagnostics=new();noStock.HallOpportunityDiagnostics=new();
        w.Step(.05f);check(hall.Stock["mushroom"]==1&&w.FoodConsumedForDiagnostics==0,"Known hall movement cannot eat before arrival");
        UntilReleased(w);UntilReleased(noStock);
        check(w.SettlementGoals.Count==0&&hall.Stock["mushroom"]==0&&w.FoodConsumedForDiagnostics==1&&Conserved(w,initial),"Known hall physically arrives and debits one actual portion");
        check(noStock.SettlementGoals.Count==0&&noStock.FoodConsumedForDiagnostics==0&&noStock.HallOpportunityDiagnostics.Rows.Any(r=>r.Data is HallPhysical{Stage:"arrived_depleted"})&&Conserved(noStock,initial),"Known hall empty arrival is a legitimate failure, not a meal or fabricated resource");
        var start=before.Creatures[0];At(noStockActor,new(start.X,start.Y),Vector2.Normalize(new Vector2(start.X,start.Y)-noStockHall.Center));noStockActor.Hunger=60;
        check(CheckOffer(noStock,noStockActor)==null,"Known hall fresh empty visit suppresses immediate repeat checks");
        for(int i=0;i<SimulationWorld.HallCheckCooldown+1;i++)noStock.Step(1);
        check(CheckOffer(noStock,noStockActor)!=null,"Known hall finite cooldown permits uncertain revisit after enough time");
        for(int i=0;i<SimulationWorld.HallMemoryLifetime+1;i++)noStock.Step(1);
        check(CheckOffer(noStock,noStockActor)==null,"Known hall old unrefreshed memory expires rather than granting permanent knowledge");

        (w,f,hall)=Known(true);initial=w.FoodSupplyForDiagnostics();check(Choose(w,f),"Known hall depletion fixture chooses a real remembered option");
        check(w.TakeStoredItem(w.Creatures[1].Id,hall.Id,"mushroom"),"Known hall another resident physically withdraws remaining portion during travel");
        w.HallOpportunityDiagnostics=new();UntilReleased(w);
        check(w.FoodConsumedForDiagnostics==0&&w.HallOpportunityDiagnostics.Rows.Any(r=>r.Data is HallPhysical{Stage:"arrived_depleted"})&&Conserved(w,initial),"Known hall stock lost during a real selected trip fails on arrival and remains conserved");

        (w,f,hall)=Known();f.FacingDirection=-f.FacingDirection;f.Hunger=20;
        var provision=w.GetSettlementOffers(f).Single(o=>o.Action=="provision_hall");
        check(w.AcceptSettlementOffer(f,provision),"Known hall commitment fixture starts actual provisioning");
        f.FacingDirection=-f.FacingDirection;f.Hunger=84;
        check(CheckOffer(w,f)==null,"Known hall protected nonurgent contribution still suppresses meal checks");
        f.Hunger=85;var urgent=CheckOffer(w,f);
        check(urgent!=null&&w.AcceptSettlementOffer(f,urgent)&&w.HallProvisionFor(f.Id)?.Status=="failed"&&w.SettlementGoals.Count==1,"Known hall only existing urgent survival threshold can replace contribution with a conditional check");

        (w,f,hall)=Known(true);initial=w.FoodSupplyForDiagnostics();
        var context=w.Capture(f);check(context.SettlementOffers!.Any(o=>o.Action=="check_hall")&&Apply(w,f,context,"wait")&&w.SettlementGoals.Count==0&&hall.Stock["mushroom"]==1,"Known hall offered action may be legitimately declined via ordinary wait");
        // Carried food remains an ordinary option even when a check is offered.
        var food=w.Foods.Single();var origin=f.Position;var facing=f.FacingDirection;
        At(f,food.Position,Vector2.UnitX);check(w.TakeFood(f.Id,food.Id),"Known hall self-care fixture collects remaining real world portion");At(f,origin,facing);
        f.Hunger=90;context=w.Capture(f);int eat=context.Economy?.ToList().FindIndex(o=>o.Key=="eat_carried")??-1;
        check(context.SettlementOffers!.Any(o=>o.Action=="check_hall")&&eat>=0&&Apply(w,f,context,"item"+eat)&&w.SettlementGoals.Count==0&&hall.Stock["mushroom"]==1&&Conserved(w,initial),"Known hall carried-food self-care remains legitimate and consumes only the actor's food");

        (w,f,hall)=Known(true);initial=w.FoodSupplyForDiagnostics();
        f.PersonalInventory=new(1);check(w.PlayerGiveItem(f.Id,"timber",20)&&!f.PersonalInventory.CanAdd("mushroom",1),"Known hall full-inventory fixture has no free food slot");var other=w.Creatures[2];At(other,f.Position,Vector2.Normalize(hall.Center-f.Position));other.Hunger=50;w.ObserveHallLocations(other);other.FacingDirection=-other.FacingDirection;
        check(Choose(w,f)&&Choose(w,other)&&hall.Stock["mushroom"]==1&&w.SettlementGoals.Count==2,"Known hall simultaneous checks, including a full personal inventory, do not reserve the single actual portion");
        UntilReleased(w);check(hall.Stock["mushroom"]==0&&w.FoodConsumedForDiagnostics==1&&w.SettlementGoals.Count==0&&Conserved(w,initial),"Known hall competing arrivals cannot overdraw finite hall stock");

        (w,f,hall)=Known();var stale=CheckOffer(w,f)!;w.Buildings.Remove(hall);
        check(CheckOffer(w,f)==stale&&Choose(w,f),"Known hall unnoticed removal does not reveal the hall's absence at offer/claim time");
        w.HallOpportunityDiagnostics=new();UntilReleased(w);
        check(Memory(w,f).Length==0&&w.FoodConsumedForDiagnostics==0&&w.HallOpportunityDiagnostics.Rows.Any(r=>r.Data is HallPhysical{Stage:"remembered_hall_missing_or_moved"}),"Known hall missing location is physically discovered and forgotten without food");

        (w,f,hall)=Known(true);stale=CheckOffer(w,f)!;var original=hall;var moved=w.Terrain.Plots.Select(p=>p.Center).Where(p=>w.CanWalk(p+new Vector2(20,20))&&Vector2.Dot(p-hall.Position,-f.FacingDirection)>60).OrderBy(p=>Vector2.DistanceSquared(p,hall.Position+(-f.FacingDirection)*220)).First();
        check(Vector2.DistanceSquared(moved,hall.Position)>36,"Known hall moved target fixture has a different location");
        w.Buildings.Remove(hall);hall=new BuildingState(original.Id,"town_hall",moved);hall.Stock["mushroom"]=original.Stock["mushroom"];w.Buildings.Add(hall);
        check(CheckOffer(w,f)==stale&&Choose(w,f),"Known hall unseen relocation does not redirect remembered check");
        UntilReleased(w);check(hall.Stock["mushroom"]==1&&w.FoodConsumedForDiagnostics==0,"Known hall old-location arrival cannot eat from a moved remote hall");

        (w,f,hall)=Known(true);check(Choose(w,f),"Known hall route failure fixture starts a valid goal");
        w.HallOpportunityDiagnostics=new();
        // Deliberate route-invalidating mechanical fixture; production never
        // teleports actors. Forces the real route authority to reject travel.
        f.Position=f.PreviousPosition=f.Target=new(-1000,-1000);f.Route.Clear();w.Step(.05f);
        check(w.SettlementGoals.Count==0&&hall.Stock["mushroom"]==1&&w.HallOpportunityDiagnostics.Rows.Any(r=>r.Data is HallPhysical{Stage:"route_blocked"}),"Known hall failed travel terminates rather than remotely eating");

        (w,f,hall)=Known(true);check(Choose(w,f),"Known hall interruption fixture admits captured goal");
        var saved=WorldSnapshots.Capture(w);var restored=WorldSnapshots.Restore(saved);var rActor=restored.Creatures[0];
        check(saved.Version==3&&restored.SettlementGoals.Single().Action=="check_hall"&&!restored.KnownHallAccessForEvaluation&&Memory(restored,rActor).Single().LastCheckAt.HasValue,"Known hall additive v3 snapshot preserves selected physical goal and cooldown without persistent flag");
        double restoredInitial=restored.FoodSupplyForDiagnostics();UntilReleased(restored);
        check(restored.FoodConsumedForDiagnostics==1&&restored.Buildings.Single().Stock["mushroom"]==0&&Conserved(restored,restoredInitial),"Known hall saved in-flight check finishes once under default restore");
        var picked=WorldSnapshots.Restore(saved);rActor=picked.Creatures[0];
        check(picked.BeginPickup(rActor.Id)&&picked.SettlementGoals.Count==0&&picked.Buildings.Single().Stock["mushroom"]==1&&WorldSnapshots.Restore(WorldSnapshots.Capture(picked)).SettlementGoals.Count==0,"Known hall pickup cancels active trip and preserves stock/valid save");
        var killed=WorldSnapshots.Restore(saved);rActor=killed.Creatures[0];var stone=new WorldProp(Guid.NewGuid(),"rock",PlotTerrain.At(rActor.Position)){Position=rActor.Position};killed.Props.Add(stone);
        check(killed.ResolveStoneImpact(stone.Id,20)>0&&rActor.IsDead&&killed.SettlementGoals.Count==0&&killed.Buildings.Single().Stock["mushroom"]==1,"Known hall death releases selected goal without a meal");
        var worker=WorldSnapshots.Restore(saved);rActor=worker.Creatures[0];
        var shop=worker.PlaceBuilding("workshop",worker.Terrain.Plots.First(p=>worker.CanPlaceBuilding("workshop",p.Center)).Center)!;
        check(!worker.AssignWorker(shop.Id,rActor.Id,"craft")&&worker.SettlementGoals.Count==1,"Known hall existing work assignment authority cannot replace a committed check");
        rActor.Action="wait";worker.Step(.05f);
        check(worker.SettlementGoals.Count==0&&worker.AssignWorker(shop.Id,rActor.Id,"craft")&&worker.Buildings.Single(b=>b.Kind=="town_hall").Stock["mushroom"]==1,"Known hall an interrupted physical action releases the goal before reassignment without a debit");

        var knowledge=saved.Settlements!.HallKnowledge!.Single(k=>k.ActorId==f.Id);
        var bad=saved.Settlements with{HallKnowledge=[knowledge with{Halls=[knowledge.Halls[0] with{ObservedAt=saved.Time+1}]}]};
        check(ThrowsInvalid(()=>WorldSnapshots.Restore(saved with{Settlements=bad})),"Known hall invalid future observations rejected");
        bad=saved.Settlements with{HallKnowledge=[knowledge with{Halls=[knowledge.Halls[0],knowledge.Halls[0]]}]};
        check(ThrowsInvalid(()=>WorldSnapshots.Restore(saved with{Settlements=bad})),"Known hall duplicated observation IDs rejected");
        bad=saved.Settlements with{Goals=[saved.Settlements.Goals.Single() with{HallCheckLocation=null}]};
        check(ThrowsInvalid(()=>WorldSnapshots.Restore(saved with{Settlements=bad})),"Known hall selected check without location rejected");
        bad=saved.Settlements with{HallKnowledge=null};
        check(ThrowsInvalid(()=>WorldSnapshots.Restore(saved with{Settlements=bad})),"Known hall restored conditional goal cannot invent a location without matching personal evidence");
        var legacy=WorldSnapshots.Capture(HallProvisioningChecks.Fixture());check(WorldSnapshots.Restore(legacy).CaptureSettlements().HallKnowledge==null,"Known hall older v3 snapshot restores without inventing memories");
        // A genuine old direct eat_hall active goal still loads with no optional field.
        var old=HallProvisioningChecks.Fixture();var oldActor=old.Creatures[0];var oldHall=old.Buildings.Single();Deposit(old,old.Creatures[1],oldHall);oldActor.Hunger=50;oldActor.FacingDirection=Vector2.Normalize(oldHall.Center-oldActor.Position);
        var oldOffer=old.GetSettlementOffers(oldActor).Single(o=>o.Action=="eat_hall");
        check(old.AcceptSettlementOffer(oldActor,oldOffer)&&WorldSnapshots.Restore(WorldSnapshots.Capture(old)).SettlementGoals.Single() is {Action:"eat_hall",HallCheckLocation:null},"Known hall legacy visible-stock active goals remain compatible");

        (w,f,hall)=Known();At(f,hall.Center,Vector2.UnitX);w.ObserveHallLocations(f);
        check(Memory(w,f) is [{Source:"visited"}],"Known hall directly visited location refreshes and deduplicates prior sight evidence");
        // Deliberate in-memory observation-cap fixture (not a valid building-layout save).
        for(int i=0;i<12;i++)
        {
            var h=new BuildingState(Guid.NewGuid(),"town_hall",hall.Position);w.Buildings.Add(h);
            w.ObserveHallLocations(f);w.ObserveHallLocations(f);
        }
        check(Memory(w,f).Length==SimulationWorld.HallMemoryLimit&&Memory(w,f).Select(h=>h.HallId).Distinct().Count()==SimulationWorld.HallMemoryLimit,"Known hall location memory is bounded and deduplicated across repeated observations");

        string directory=Path.Combine(Path.GetTempPath(),"fronglet-known-hall-rollback-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
        try
        {
            var library=new WorldLibrary(directory);var session=library.Create("Known hall rollback",saved.Settings,[new(){RegistryId="ground-default",ApiModelId="fixture"},new(){RegistryId="sun-default",ApiModelId="fixture"}]);
            var done=WorldSnapshots.Capture(restored);library.Save(session.Entry.Id,"Known hall rollback",saved,session.Profiles);library.Save(session.Entry.Id,"Known hall rollback",done,session.Profiles);
            var prior=library.ListBackups(session.Entry.Id).First();var rollback=library.RestoreBackup(session.Entry.Id,prior.BackupId,done,session.Profiles);
            check(rollback.World.SettlementGoals.Single().Action=="check_hall"&&rollback.World.Buildings.Single().Stock["mushroom"]==1,"Known hall SQLite rollback restores pre-arrival memory and stock");
            UntilReleased(rollback.World);check(rollback.World.FoodConsumedForDiagnostics==1&&rollback.World.Buildings.Single().Stock["mushroom"]==0,"Known hall rollback replays one finite physical debit, not duplicate food");
            var newer=library.ListBackups(session.Entry.Id).First();var forward=library.RestoreBackup(session.Entry.Id,newer.BackupId,WorldSnapshots.Capture(rollback.World),session.Profiles);
            check(forward.World.SettlementGoals.Count==0&&forward.World.Buildings.Single().Stock["mushroom"]==0,"Known hall roll-forward does not replay a completed goal");
        }
        finally{Directory.Delete(directory,true);}
        await HallOpportunityTraceChecks.KnownHallTraceChecks(check);
        DailyLifeParcelChecks.Run(check);
        HallWitnessChecks.Run(check,false);
    }
}
