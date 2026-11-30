using System.Numerics;
using Fronglet.Inference;
using Fronglet.Persistence;
using Fronglet.Simulation;

internal static class P5SettlementChecks
{
    private static SimulationWorld Fixture(int population=4,int seed=4317)=>SettlementFixture.Create(new(){InitialPopulation=population,PopulationCap=population,Seed=seed,StartingHunger=0,StartingEnergy=100,DayLengthSeconds=3600});
    private static bool Choose(SimulationWorld w,Frong f,string action)
    {
        var context=w.Capture(f);return Choose(w,f,context,action);
    }
    private static bool Choose(SimulationWorld w,Frong f,DecisionContext context,string action)
    {
        int index=context.SettlementOffers?.ToList().FindIndex(o=>o.Action==action)??-1;if(index<0)return false;
        f.PendingRequest=context.RequestId;return w.Apply(new(context,new("settle"+index,f.Position,"Chosen settlement affordance")));
    }
    private static void Until(SimulationWorld w,Func<bool> done,float seconds=170)
    {for(int i=0;i<seconds*20&&!done();i++)w.Step(.05f);}
    private static bool Conserved(SimulationWorld w,SettlementTotals start)
    {var t=w.TimberTotals();return t.Accounted-start.Accounted==t.Harvested-start.Harvested-(t.WorkshopConsumed-start.WorkshopConsumed);}
    private static bool Rejects(WorldSave s){try{WorldSnapshots.Restore(s);return false;}catch(InvalidDataException){return true;}}
    public static void Run(Action<bool,string> Check)
    {
        var w=Fixture();var founder=w.Creatures[0];var start=w.TimberTotals();
        Check(start.Accounted==0&&w.DesignatedTrees.Count==0,"P5 fixture starts without accessible timber or designations");
        var secondContext=w.Capture(w.Creatures[1]);
        Check(Choose(w,founder,"found_hall"),"P5 captured model choice reserves a legal hall site");
        var site=w.ConstructionSites.Single();
        Check(!Choose(w,w.Creatures[1],secondContext,"found_hall")&&!w.CanPlaceBuilding("house",site.Position)&&w.Buildings.Count==0,"P5 overlapping/stale hall and observer placement rejected before completion");
        Until(w,()=>w.ConstructionSites.Single().Delivered>0,100);
        Check(w.ConstructionSites.Single().Delivered>0&&w.Buildings.Count==0&&Conserved(w,start),"P5 unmarked tree harvest and actual delivery precede completion");
        var partial=WorldSnapshots.Capture(w);var restored=WorldSnapshots.Restore(partial);
        Check(restored.TimberTotals()==w.TimberTotals()&&restored.ConstructionSites.SequenceEqual(w.ConstructionSites)&&restored.SettlementGoals.OrderBy(g=>g.ActorId).SequenceEqual(w.SettlementGoals.OrderBy(g=>g.ActorId)),"P5 delivery reload preserves escrow, goals and identity");
        Check(Rejects(partial with{Settlements=partial.Settlements! with{Sites=[site with{Delivered=21}]}}),"P5 impossible escrow rejected before world replacement");
        // Both worlds continue from the same material/goal snapshot. Frong needs are not reset.
        w=restored;founder=w.Creatures[0];
        Until(w,()=>w.ConstructionSites.Single().Work>0||w.SettlementGoals.Count==0);
        Check(w.ConstructionSites.Single().Work>0&&w.Buildings.Count==0&&Conserved(w,start),"P5 timber is fully delivered before timed construction");
        var workSnapshot=WorldSnapshots.Capture(w);w=WorldSnapshots.Restore(workSnapshot);founder=w.Creatures[0];
        Until(w,()=>w.Buildings.Any(b=>b.Kind=="town_hall"));
        var hall=w.Buildings.Single(b=>b.Kind=="town_hall");
        Check(hall.Id==site.Id&&hall.ConsumedTimber==20&&hall.SleepingSlots.Length==3&&w.ConstructionSites.Single().Delivered==0&&Conserved(w,start),"P5 exactly one funded hall completes with three explicit beds");
        var complete=WorldSnapshots.Capture(w);var completedReload=WorldSnapshots.Restore(complete);completedReload.Step(.05f);
        Check(completedReload.TimberTotals()==w.TimberTotals()&&completedReload.Buildings.Count==1,"P5 completed reload does not duplicate timber or building");
        Check(w.AssignHouse(hall.Id,founder.Id)&&w.AssignHouse(hall.Id,w.Creatures[1].Id)&&w.AssignHouse(hall.Id,w.Creatures[2].Id)&&!w.AssignHouse(hall.Id,w.Creatures[3].Id)&&hall.SleepingSlots.OfType<Guid>().Distinct().Count()==3,"P5 fourth resident refused and repeated assignment does not duplicate a bed");
        var hungry=w.Creatures[3];hungry.Position=hungry.PreviousPosition=hall.Center;hungry.FaceTarget=null;hungry.Hunger=50;hungry.Energy=95;
        Check(w.PlayerGiveItem(hungry.Id,"apple")&&w.DepositItem(hungry.Id,hall.Id,"apple")&&hall.Stock["apple"]==1,"P5 food deposit is an actual carried portion");
        int shared=w.Inventory["apple"];Check(Choose(w,hungry,"eat_hall"),"P5 finite hall food exposed to hungry actor");w.Step(.05f);
        Check(hall.Stock["apple"]==0&&hungry.Hunger<50&&w.Inventory["apple"]==shared&&!Choose(w,hungry,"eat_hall"),"P5 hall meal consumed once, not duplicated in shared inventory");
        Check(!w.Capture(hungry).WorkOpportunity,"P5 hall is not a workplace vacancy");
        // Full hall now permits a nearby house offer, but not a second hall at the same clearing.
        hungry.Hunger=0;hungry.Energy=100;hungry.FacingDirection=Vector2.UnitY;hungry.FaceTarget=null;
        Check(Choose(w,hungry,"found_house"),"P5 housing offer only after hall capacity is occupied");
        var houseSite=w.ConstructionSites.Single(s=>s.Kind=="house");
        Check(houseSite.SettlementId==hall.Id&&houseSite.Required==8&&!w.CanPlaceBuilding("workshop",houseSite.Position),"P5 house footprint reserves near the hall with finite cost");
        Check(w.CancelConstruction(houseSite.Id)&&!w.CancelConstruction(houseSite.Id)&&!w.SettlementGoals.Any(g=>g.TargetId==houseSite.Id),"P5 cancellation releases construction reservation idempotently");
        // One tree claim, two actors with the same captured affordance.
        var race=Fixture();var a=race.Creatures[0];var b=race.Creatures[1];var ca=race.Capture(a);var cb=race.Capture(b);var ra=race.TimberTotals();
        Check(Choose(race,a,ca,"gather_tree")&&!Choose(race,b,cb,"gather_tree"),"P5 simultaneous captured tree claims cannot duplicate harvest");
        Check(race.BeginPickup(a.Id)&&race.SettlementGoals.Count==0,"P5 pickup immediately releases tree claim");race.ReleasePickup(a.Id,a.Position);
        Check(Choose(race,b,"gather_tree"),"P5 released tree may be claimed by another actor");Until(race,()=>race.SettlementGoals.Count==0,30);
        Check(race.TimberTotals().Harvested==6&&Conserved(race,ra),"P5 primitive harvest yields finite conserved timber once");
        var stale=race.Capture(a);var treeOffer=stale.SettlementOffers!.First(o=>o.Action=="gather_tree");race.Props.RemoveAll(p=>p.Id==treeOffer.TargetId);
        Check(!Choose(race,a,stale,"gather_tree"),"P5 removed tree invalidates captured affordance");
        var canceled=WorldSnapshots.Restore(partial);var ct=canceled.TimberTotals();int escrow=canceled.ConstructionSites.Single().Delivered;
        Check(canceled.CancelConstruction(site.Id)&&canceled.TimberTotals().Loose==ct.Loose+escrow&&canceled.TimberTotals().Accounted==ct.Accounted&&canceled.SettlementGoals.Count==0,"P5 cancellation drops only delivered escrow and conserves timber");
        var interrupted=WorldSnapshots.Restore(partial);var worker=interrupted.Creatures[0];worker.Hunger=85;interrupted.Step(.05f);
        Check(interrupted.SettlementGoals.Count==0&&worker.Action=="wait"&&Conserved(interrupted,start),"P5 hunger interrupts construction without losing escrow");
        // Observer remains unlimited on unreserved land; no new consumed-timber accounting.
        var plot=w.Terrain.Plots.First(p=>w.CanPlaceBuilding("house",p.Center));var before=w.TimberTotals();var legacy=w.PlaceBuilding("house",plot.Center)!;
        Check(w.AssignHouse(legacy.Id,hungry.Id)&&w.TimberTotals()==before&&legacy.ConsumedTimber==0,"P5 observer placement remains independent of autonomous material accounting");
        var legacyWorld=WorldSnapshots.Restore(WorldSnapshots.Capture(w));Check(legacyWorld.Buildings.Single(b=>b.Id==legacy.Id).ResidentId==hungry.Id&&legacyWorld.Creatures.Single(f=>f.Id==hungry.Id).HomeId==legacy.Id,"P5 legacy single-resident house roundtrips alongside settlement");
        // A killed resident frees the explicit slot; no new bed is synthesized.
        var dead=w.Creatures[2];w.Stab(dead.Id);w.Stab(dead.Id);w.Stab(dead.Id);w.Stab(dead.Id);
        Check(dead.IsDead&&!hall.SleepingSlots.Contains(dead.Id)&&dead.HomeId==null&&hall.SleepingSlots.Length==3,"P5 death releases hall bed and home reference");
        foreach(int seed in new[]{4317,4318,4321})
        {
            var preference=Fixture(4,seed);var seeker=preference.Creatures[0];var same=preference.Creatures.First(f=>f.Id!=seeker.Id&&f.Species==seeker.Species);var cross=preference.Creatures.First(f=>f.Species!=seeker.Species);
            // Equalize distances from the seeker; both actual residents are directly visible.
            var ownHall=new BuildingState(Guid.NewGuid(),"town_hall",seeker.Position+new Vector2(-60,40));var otherHall=new BuildingState(Guid.NewGuid(),"town_hall",seeker.Position+new Vector2(20,40));
            ownHall.SleepingSlots[0]=same.Id;otherHall.SleepingSlots[0]=cross.Id;same.Position=ownHall.Center;cross.Position=otherHall.Center;
            float own=preference.SettlementUtility(seeker,ownHall),other=preference.SettlementUtility(seeker,otherHall);seeker.Relationships[cross.Id]=100;
            Check(own>other&&preference.SettlementUtility(seeker,otherHall)>own,"P5 soft same-species bias is outweighed by visible cross-species friend, seed "+seed);
        }
        string root=Path.Combine("work","checks-p5-"+Guid.NewGuid().ToString("N"));
        try
        {
            var library=new WorldLibrary(root);ModelProfile[] profiles=[new(){RegistryId="ground-default",ApiModelId="fixture-ground"},new(){RegistryId="sun-default",ApiModelId="fixture-sun"}];
            var entry=library.Create("P5 disposable",new(){InitialPopulation=4,PopulationCap=4},profiles).Entry;
            library.Save(entry.Id,entry.Name,partial,profiles);library.Save(entry.Id,entry.Name,workSnapshot,profiles);library.Save(entry.Id,entry.Name,complete,profiles);
            var backup=library.ListBackups(entry.Id).First(bk=>Math.Abs(bk.SimulationTime-workSnapshot.Time)<.001);
            var rollback=library.RestoreBackup(entry.Id,backup.BackupId);
            Check(rollback.World.TimberTotals()==WorldSnapshots.Restore(workSnapshot).TimberTotals()&&rollback.World.ConstructionSites.Single().Work==workSnapshot.Settlements!.Sites.Single().Work&&rollback.World.SettlementGoals.Count>0,"P5 SQLite rollback preserves partial work and reservations");
            var forward=library.RestoreBackup(entry.Id,library.ListBackups(entry.Id).First().BackupId);
            Check(forward.World.Buildings.Single().Id==site.Id&&forward.World.TimberTotals()==completedReload.TimberTotals(),"P5 SQLite roll-forward preserves completed building and balances");
        }
        finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
}
