using System.Numerics;
using Fronglet.Inference;
using Fronglet.Simulation;

// Mechanical tests: the chooser intentionally picks one *offered* action. No
// local model supplied these choices; the physical effects use the real engine.
internal static class DailyLifeParcelChecks
{
    private static bool Apply(SimulationWorld w,Frong f,DecisionContext c,string action)
    {
        f.PendingRequest=c.RequestId;
        return w.Apply(new(c,new(action,f.Position,"Isolated daily-life fixture choice")));
    }
    private static bool Pick(SimulationWorld w,Frong f,string name)
    {
        var c=w.Capture(f);int i=c.SettlementOffers?.ToList().FindIndex(o=>o.Action==name)??-1;
        return i>=0&&Apply(w,f,c,"settle"+i);
    }
    private static void Resolve(SimulationWorld w)
    {
        for(int i=0;i<5000&&w.SettlementGoals.Count>0;i++)w.Step(.05f);
        if(w.SettlementGoals.Count!=0)throw new InvalidOperationException("Parcel or meal did not resolve.");
    }
    private static bool Balanced(SimulationWorld w,double start,double produced,double eaten)=>
        Math.Abs(start+(w.FoodProducedForDiagnostics-produced)-(w.FoodConsumedForDiagnostics-eaten)-w.FoodSupplyForDiagnostics())<.001;

    internal static void Run(Action<bool,string> check)
    {
        var start=HallProvisioningChecks.Fixture();var a=start.Creatures[0];var pile=start.Foods.Single();
        var at=a.Position;
        HallKnowledgeChecks.At(a,pile.Position,Vector2.UnitX);
        check(start.TakeFood(a.Id,pile.Id,2)&&pile.Portions==0,"Daily life fixture starts with two actually gathered portions in one pack");
        HallKnowledgeChecks.At(a,at,Vector2.UnitX);var frozen=WorldSnapshots.Capture(start);
        (SimulationWorld w,Frong donor,BuildingState hall) Load()
        {
            var local=WorldSnapshots.Restore(frozen);return(local,local.Creatures[0],local.Buildings.Single());
        }
        var (w,f,hall)=Load();var before=w.GetSettlementOffers(f);
        check(!w.DailyLifeCandidateEnabled&&!before.Any(o=>o.Action==SimulationWorld.ShareSpare),"Daily life normal world has no parcel offered");
        var rng=w.RandomState;w.DailyLifeCandidateEnabled=true;
        f.FacingDirection=-Vector2.UnitX;
        check(!w.CanSee(f,hall.Center)&&w.GetSettlementOffers(f).All(o=>o.Action!=SimulationWorld.ShareSpare),"Daily life assigned resident does not know an unseen hall on cold start");
        f.FacingDirection=Vector2.Normalize(hall.Center-f.Position);
        var visible=w.GetSettlementOffers(f);var parcel=visible.Last();
        check(parcel.Action==SimulationWorld.ShareSpare&&parcel.Quantity==1&&parcel.FoodKind=="mushroom"&&before.SequenceEqual(visible.Take(before.Count))&&visible.Count==before.Count+1&&w.RandomState==rng,"Daily life appends one truthful option and preserves every control option, index and simulation RNG");
        f.FacingDirection=-f.FacingDirection;var empty=w.GetSettlementOffers(f).Single(o=>o.Action==SimulationWorld.ShareSpare);
        hall.Stock["apple"]=4;
        var full=w.GetSettlementOffers(f).Single(o=>o.Action==SimulationWorld.ShareSpare);
        check(empty==full&&!w.CanSee(f,hall.Center),"Daily life full and empty hidden halls produce the identical conditional parcel");
        check(Pick(w,f,SimulationWorld.ShareSpare),"Daily life stale-full world can accept the trip without consulting remote stock");
        Resolve(w);check(hall.Stock["apple"]==4&&f.PersonalInventory.Count("mushroom")==2&&w.RecentSettlementEvents.Any(e=>e.Kind=="daily_parcel_not_needed"&&e.Quantity==0),"Daily life checks actual need only on arrival; full store leaves food untouched");

        (w,f,hall)=Load();w.DailyLifeCandidateEnabled=true;
        var c=w.Capture(f);check(c.SettlementOffers!.Any(o=>o.Action==SimulationWorld.ShareSpare)&&Apply(w,f,c,"wait")&&f.PersonalInventory.Count("mushroom")==2&&w.SettlementGoals.Count==0,"Daily life actor may wait instead of depositing any food");
        c=w.Capture(f);int index=c.SettlementOffers!.ToList().FindIndex(o=>o.Action==SimulationWorld.ShareSpare);
        f.Hunger=90;check(!Apply(w,f,c,"settle"+index)&&w.SettlementGoals.Count==0,"Daily life stale choice cannot override the actor's current urgent needs");
        c=w.Capture(f);int eat=c.Economy?.ToList().FindIndex(o=>o.Key=="eat_carried")??-1;
        check(c.SettlementOffers!.All(o=>o.Action!=SimulationWorld.ShareSpare)&&eat>=0&&Apply(w,f,c,"item"+eat)&&f.PersonalInventory.Count("mushroom")==1,"Daily life personal self-care can eat the real portion instead");
        f.Hunger=20;check(!w.GetSettlementOffers(f).Any(o=>o.Action==SimulationWorld.ShareSpare),"Daily life never offers the last portion");

        (w,f,hall)=Load();w.DailyLifeCandidateEnabled=true;
        double supply=w.FoodSupplyForDiagnostics(),produced=w.FoodProducedForDiagnostics,eaten=w.FoodConsumedForDiagnostics;
        check(Pick(w,f,SimulationWorld.ShareSpare)&&w.SettlementGoals.Single().Cargo==new DailyLifeCargo("mushroom",1)&&f.PersonalInventory.Count("mushroom")==2&&hall.Stock.GetValueOrDefault("mushroom")==0,"Daily life ordinary captured choice admits a trip but transfers nothing on decision");
        var travel=WorldSnapshots.Capture(w);Resolve(w);
        check(f.PersonalInventory.Count("mushroom")==1&&hall.Stock.GetValueOrDefault("mushroom")==1&&
            w.RecentSettlementEvents.Count(e=>e.Kind=="hall_food_deposited"&&e.ActorId==f.Id&&e.Quantity==1)==1&&
            f.Memories.Any(m=>m.OtherId==hall.Id&&m.Text.Contains("left 1 mushroom")),"Daily life actual inventory debit precedes exactly one deposit and truthful delivery memory");
        var consumer=w.Creatures[1];consumer.Hunger=50;
        check(Pick(w,consumer,"eat_hall"),"Daily life a different actor independently selects its real nearby meal option");
        Resolve(w);check(hall.Stock["mushroom"]==0&&w.RecentSettlementEvents.Any(e=>e.Kind=="hall_meal"&&e.ActorId==consumer.Id&&e.ActorId!=f.Id&&e.Quantity==1)&&Balanced(w,supply,produced,eaten),"Daily life one noncontributor meal is debited and world food conservation holds (scripted choices)");
        var terminal=WorldSnapshots.Restore(WorldSnapshots.Capture(w));terminal.Step(.05f);
        check(terminal.SettlementGoals.Count==0&&terminal.Buildings.Single().Stock["mushroom"]==0,"Daily life completed reload does not replay a parcel or meal");

        var resumed=WorldSnapshots.Restore(travel);check(!resumed.DailyLifeCandidateEnabled&&resumed.SettlementGoals.Single().Action==SimulationWorld.ShareSpare,"Daily life selected parcel survives a v3 restore without enabling new candidate behavior");
        Resolve(resumed);check(resumed.Buildings.Single().Stock["mushroom"]==1&&resumed.Creatures[0].PersonalInventory.Count("mushroom")==1,"Daily life in-flight restore deposits exactly once");
        var stale=WorldSnapshots.Restore(travel);var missing=stale.Buildings.Single();stale.Buildings.Remove(missing);Resolve(stale);
        check(stale.Creatures[0].PersonalInventory.Count("mushroom")==2&&stale.RecentSettlementEvents.Any(e=>e.Kind=="daily_parcel_missing")&&stale.FoodConsumedForDiagnostics==0,"Daily life missing destination is discovered at the remembered position; no remote food appears");
        var drained=WorldSnapshots.Restore(travel);var picker=drained.Creatures[0];
        check(drained.ConsumeCarriedFood(picker.Id,"mushroom"),"Daily life personal stock changes during travel via a real self-care transaction");
        Resolve(drained);check(picker.PersonalInventory.Count("mushroom")==1&&!drained.RecentSettlementEvents.Any(e=>e.Kind=="hall_food_deposited")&&drained.RecentSettlementEvents.Any(e=>e.Kind=="daily_parcel_abandoned_self_care"),"Daily life depleted personal stock abandons the errand and preserves the last portion");
        var sleepy=WorldSnapshots.Restore(travel);sleepy.Creatures[0].Energy=10;Resolve(sleepy);
        check(sleepy.Creatures[0].PersonalInventory.Count("mushroom")==2&&sleepy.RecentSettlementEvents.Any(e=>e.Kind=="daily_parcel_abandoned_self_care"),"Daily life low energy releases the errand without touching resources");
        var lift=WorldSnapshots.Restore(travel);check(lift.BeginPickup(lift.Creatures[0].Id)&&lift.SettlementGoals.Count==0&&lift.Creatures[0].PersonalInventory.Count("mushroom")==2&&lift.RecentSettlementEvents.Any(e=>e.Kind=="daily_parcel_interrupted"),"Daily life pickup releases the errand with an interruption receipt, not a fictional delivery");

        bool Reject(SettlementSnapshot s){try{WorldSnapshots.Restore(travel with{Settlements=s});return false;}catch(InvalidDataException){return true;}}
        var snap=travel.Settlements!;var goal=snap.Goals.Single();
        check(Reject(snap with{Goals=[goal with{Cargo=new("timber",1)}]})&&Reject(snap with{Goals=[goal with{Cargo=new("mushroom",3)}]})&&Reject(snap with{HallKnowledge=null}),"Daily life malformed cargo, overlarge quantity and missing personal evidence cannot load");
        string path=Path.Combine(Path.GetTempPath(),"fronglet-daily-matrix-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(path);
        try
        {
            var opt=new HallMatrixOptions([4317],["ordinary","carried-surplus"],30,15,65536,"daily");
            var manifest=HallAcceptanceMatrix.Prepare(path,opt,HallAcceptanceChecks.TestSetup(),new());
            var arms=manifest.Trials;check(arms.All(t=>t.State=="planned")&&arms.Select(t=>t.Variant).SequenceEqual(new[]{"daily-control","daily-candidate","daily-candidate","daily-control"})&&arms.GroupBy(t=>t.PairId).All(g=>g.Select(t=>t.FrozenHash).Distinct().Count()==1),"Daily life live matrix preparation freezes identical bytes and counterbalances the two policies");
            foreach(var t in arms)
            {
                var input=HallAcceptanceMatrix.ReadFrozen(path,manifest,t.Id);var world=input.Restore();
                check(world.KnownHallAccessForEvaluation&&world.DailyLifeCandidateEnabled==(t.Variant=="daily-candidate")&&input.Snapshot.Settlements!.HallKnowledge==null,"Daily life "+t.Id+" restores exact arm with cold personal knowledge and no pre-seeded stock claims");
            }
        }
        finally{Directory.Delete(path,true);}
    }
}
