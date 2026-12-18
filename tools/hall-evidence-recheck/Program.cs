using System.Numerics;
using Fronglet.Persistence;
using Fronglet.Simulation;

// Mechanism fixture, not a model trial. Stage positions only to control sight and
// hearing; the selected goal, walk, finite transfers, perception and saves are real.
static class Probe
{
    static int checks;
    static void Check(bool truth,string description)
    {
        if (!truth) throw new InvalidOperationException(description);
        checks++; Console.WriteLine("PASS "+description);
    }
    static void Put(Frong f,Vector2 point,Vector2 face)
    {
        f.Position=f.PreviousPosition=f.Target=point; f.Velocity=Vector2.Zero;
        f.FacingDirection=face; f.FaceTarget=null; f.Action="wait"; f.Route.Clear();
    }
    static HallObservation? Memory(SimulationWorld w,Frong actor)=>w.CaptureSettlements().HallKnowledge?
        .Find(k=>k.ActorId==actor.Id)?.Halls.SingleOrDefault();
    static SettlementOffer? Option(SimulationWorld w,Frong f)=>
        w.GetSettlementOffers(f).SingleOrDefault(o=>o.Action=="check_hall");
    static bool Choose(SimulationWorld w,Frong f,string? action)
    {
        var c=w.Capture(f);
        int i=c.SettlementOffers?.ToList().FindIndex(o=>o.Action==action)??-1;
        if(action!=null && i<0)return false;
        f.PendingRequest=c.RequestId;
        return w.Apply(new(c,new(action==null?"wait":"settle"+i,f.Position,"Mechanical choice only")));
    }
    static void Resolve(SimulationWorld w)
    {
        for(int i=0;i<4000 && w.SettlementGoals.Count>0;i++)w.Step(.05f);
        Check(w.SettlementGoals.Count==0,"physical trip released");
    }
    static (SimulationWorld w, Frong recipient, Frong donor, BuildingState hall) Prepare(bool witness=true, bool candidate=false, bool stepAfterCheck=true)
    {
        var w=SettlementFixture.CreateLivingHall();var hall=w.Buildings.Single();
        var recipient=w.Creatures[1];var donor=w.Creatures[0];
        w.HallMealWitnessEnabled=witness;w.HallEvidenceRecheckEnabled=candidate;
        var view=w.FindLand(hall.Center-new Vector2(62,0));recipient.Hunger=70;
        Put(recipient,view,Vector2.UnitX);w.GetSettlementOffers(recipient);
        Put(recipient,view,-Vector2.UnitX);
        Check(!w.CanSee(recipient,hall.Center)&&Option(w,recipient)?.TargetId==hall.Id,"personally observed empty hall can be checked out of sight");
        Check(Choose(w,recipient,"check_hall"),"scripted first check accepted through captured decision");
        Resolve(w);
        Check(hall.Stock.GetValueOrDefault("mushroom")==0 && w.FoodConsumedForDiagnostics==0 && Memory(w,recipient)?.LastCheckAt!=null,"empty arrival spends no portions and sets cooldown");
        if(stepAfterCheck)w.Step(.05f);
        Put(recipient,view,Vector2.UnitX);
        var food=w.Foods.Single();Put(donor,food.Position,Vector2.UnitX);
        Check(w.TakeFood(donor.Id,food.Id),"different actor takes one finite world portion");
        Put(donor,hall.Center,Vector2.UnitX);
        return (w,recipient,donor,hall);
    }
    static void Baseline()
    {
        var(w,recipient,donor,hall)=Prepare();
        Check(w.CanSee(recipient,donor.Position)&&w.CanSee(recipient,hall.Center) &&
            w.DepositItem(donor.Id,hall.Id,"mushroom"),"actual transfer occurs in recipient sight");
        Put(recipient,recipient.Position,-Vector2.UnitX);
        var m=Memory(w,recipient);
        Check(m?.LastDeposit is {OwnTransfer:false} fresh && fresh.At>m.LastCheckAt &&
            w.Time-m.LastCheckAt<SimulationWorld.HallCheckCooldown,"recipient's observed peer deposit is newer than its failed trip and within cooldown");
        Check(Option(w,recipient)==null&&hall.Stock["mushroom"]==1,"baseline witness arm suppresses the new evidence for a hungry noncontributor");
    }

    static bool Accounted(SimulationWorld w,double initial)=>
        Math.Abs(initial+w.FoodProducedForDiagnostics-w.FoodConsumedForDiagnostics-w.FoodSupplyForDiagnostics())<.001;
    static bool TypedEvent(SimulationWorld w,string kind,Guid actor,Guid hall,int amount)=>
        w.RecentSettlementEvents.Count(e=>e.Kind==kind&&e.ActorId==actor&&e.TargetId==hall&&
            e.Resource=="mushroom"&&e.Quantity==amount)==1;
    static void Positive()
    {
        var(w,recipient,donor,hall)=Prepare(witness:false,candidate:true);
        double initial=w.FoodSupplyForDiagnostics();var observer=w.Creatures[2]; var food=w.Foods.Single();
        Put(observer,recipient.Position,-Vector2.UnitX);
        Put(donor,food.Position,Vector2.UnitX); Check(w.TakeFood(donor.Id,food.Id),"donor actually gathers second portion for optional parcel");
        Put(donor,hall.Center-new Vector2(18,0),Vector2.UnitX);
        w.DailyLifeCandidateEnabled=true;
        var before=WorldSnapshots.Capture(w);
        Check(Choose(w,donor,SimulationWorld.ShareSpare)&&hall.Stock.GetValueOrDefault("mushroom")==0,"scripted parcel selection does not transfer or invent food");
        Resolve(w);
        Check(TypedEvent(w,"hall_food_deposited",donor.Id,hall.Id,1)&&TypedEvent(w,"daily_parcel_delivered",donor.Id,hall.Id,1)
            &&donor.PersonalInventory.Count("mushroom")==1 && hall.Stock["mushroom"]==1 && Accounted(w,initial),"original parcel donor leaves exactly one real mushroom and keeps one");
        var m=Memory(w,recipient);
        Check(m?.LastDeposit is {OwnTransfer:false} fresh && fresh.At>m.LastCheckAt && w.Time-m.LastCheckAt<SimulationWorld.HallCheckCooldown,"recipient personally sees newer peer transfer during cooldown");
        Check(Memory(w,observer)?.LastDeposit==null,"facing-away observer does not learn someone deposited");
        Put(recipient,recipient.Position,-Vector2.UnitX);
        var option=Option(w,recipient);
        Check(!w.CanSee(recipient,hall.Center)&&option?.TargetId==hall.Id && option.Label.Contains("Food now unknown")&&option.Label.Contains("saw someone leave"),
            "standalone opt-in reopens exactly one conditional check, with no promise of stock");
        var after=WorldSnapshots.Capture(w);
        var control=WorldSnapshots.Restore(after); var peer=control.Creatures.Single(f=>f.Id==recipient.Id); control.HallMealWitnessEnabled=true;
        var otherOptions=control.GetSettlementOffers(peer);
        Check(!control.HallEvidenceRecheckEnabled && otherOptions.All(o=>o.Action!="check_hall") &&
            w.GetSettlementOffers(recipient).Where(o=>o.Action!="check_hall").SequenceEqual(otherOptions),
            "old witness arm still suppresses only that check; other settlement options survive in the fixture");
        var declined=WorldSnapshots.Restore(after); declined.HallEvidenceRecheckEnabled=true;
        var refuser=declined.Creatures.Single(f=>f.Id==recipient.Id);
        Check(Choose(declined,refuser,null)&&declined.SettlementGoals.Count==0&&declined.Buildings.Single().Stock["mushroom"]==1 &&
            declined.FoodConsumedForDiagnostics==0,"declining by choosing ordinary wait does not send the actor or consume a portion");
        // Change just the actual unobserved stock through a competing physical withdrawal.
        var empty=WorldSnapshots.Restore(after);empty.HallEvidenceRecheckEnabled=true;
        var other=empty.Creatures.Single(f=>f.Id==recipient.Id);var rival=empty.Creatures.Single(f=>f.Id==observer.Id);
        Put(rival,hall.Center,Vector2.UnitX);
        Check(!empty.CanSee(other,rival.Position) && empty.TakeStoredItem(rival.Id,hall.Id,"mushroom") &&
            empty.Buildings.Single().Stock["mushroom"]==0 && Option(empty,other)==option,"hidden withdrawal does not change the offered action, label or target");
        Check(Choose(empty,other,"check_hall"),"same offer accepted even after remote depletion");
        Resolve(empty);
        Check(empty.FoodConsumedForDiagnostics==0&&rival.PersonalInventory.Count("mushroom")==1&&Accounted(empty,initial),
            "depleted physical arrival is not counted as a meal; competitor's portion is conserved");
        var watch=w.Time;var start=recipient.Position; float hunger=recipient.Hunger;
        Check(Choose(w,recipient,"check_hall")&&w.SettlementGoals.Single().TargetId==hall.Id&&
            hall.Stock["mushroom"]==1 && w.FoodConsumedForDiagnostics==0,"admission is voluntary and reserves nothing");
        var onRoute=WorldSnapshots.Capture(w); w.Step(.05f);
        Check(w.SettlementGoals.Count==1 && hall.Stock["mushroom"]==1,"first physical movement does not consume remotely");
        Resolve(w);
        Check(w.Time>watch && start!=recipient.Position && recipient.Hunger<hunger && TypedEvent(w,"hall_meal",recipient.Id,hall.Id,1)
            &&donor.Id!=recipient.Id && donor.PersonalInventory.Count("mushroom")==1 && hall.Stock["mushroom"]==0 &&
            w.FoodConsumedForDiagnostics==1 && Accounted(w,initial),"the distinct beneficiary arrives, consumes one finite portion, and balances original supply");
        var done=WorldSnapshots.Capture(w);
        // Keep the witness cue and cooldown both present for the single-use assertion.
        var once=WorldSnapshots.Restore(onRoute);once.HallEvidenceRecheckEnabled=true;
        var same=once.Creatures.Single(f=>f.Id==recipient.Id);
        // Cancel before visiting -- unlike a successful or empty visit this does not
        // discard the observation. It must still be spent by selection/release.
        same.Action="wait";once.Step(.05f);Put(same,start,-Vector2.UnitX);
        Check(Memory(once,same)?.LastDeposit!=null && once.SettlementGoals.Count==0&&Option(once,same)==null&&
            once.Buildings.Single().Stock["mushroom"]==1,"one peer sighting cannot be reused after selecting and abandoning its trip");
        Rollback(before,onRoute,done,donor.Id,recipient.Id,hall.Id);
        Counterexamples(after,recipient.Id,option!);
    }
    static void Counterexamples(WorldSave save,Guid id,SettlementOffer captured)
    {
        var w=WorldSnapshots.Restore(save);var f=w.Creatures.Single(x=>x.Id==id);w.HallEvidenceRecheckEnabled=true;
        f.Hunger=35;Check(Option(w,f)==null&&!w.AcceptSettlementOffer(f,captured),"new evidence does not bypass hunger or permit stale acceptance");
        f.Hunger=65;f.Action="sleep";Check(Option(w,f)==null&&!w.AcceptSettlementOffer(f,captured),"new evidence does not wake a sleeper");
        f.Action="wait";Put(f,new Vector2(-1000,-1000),Vector2.UnitX);
        Check(Option(w,f)==null&&!w.AcceptSettlementOffer(f,captured),"new evidence does not bypass bounded travel or reachability");
        (w,f,var donor,var hall)=Prepare(witness:false,candidate:true,stepAfterCheck:false);
        var seenAt=Memory(w,f)!.LastCheckAt;
        Check(w.Time==seenAt && w.DepositItem(donor.Id,hall.Id,"mushroom"),"same-tick control contains an actual peer deposit");
        Put(f,f.Position,-Vector2.UnitX);Check(Memory(w,f)?.LastDeposit?.At==seenAt && Option(w,f)==null,"ambiguous same-tick evidence is not treated as newer");
        (w,f,donor,hall)=Prepare(witness:false,candidate:true);Put(f,hall.Center-new Vector2(32,0),-Vector2.UnitX);
        Check(!w.CanSee(f,donor.Position) && w.CanHear(f,donor.Position) && w.DepositItem(donor.Id,hall.Id,"mushroom")&&
            Memory(w,f)?.LastDeposit==null && Option(w,f)==null,"hearing without a witnessed transfer cannot lift cooldown");
        (w,f,donor,hall)=Prepare(witness:false,candidate:true);var food=w.Foods.Single();Put(f,food.Position,Vector2.UnitX);
        Check(w.TakeFood(f.Id,food.Id),"prior checker picks up its own finite portion");
        Put(f,hall.Center,Vector2.UnitX);Check(w.DepositItem(f.Id,hall.Id,"mushroom"),"prior checker makes its own newer deposit");
        Put(f,hall.Center-new Vector2(62,0),-Vector2.UnitX);
        Check(Memory(w,f)?.LastDeposit is {OwnTransfer:true} && Option(w,f)==null,"own deposit never earns the noncontributor exception");
    }
    static void Rollback(WorldSave before,WorldSave onRoute,WorldSave done,Guid donorId,Guid recipientId,Guid hallId)
    {
        string path=Path.Combine(Path.GetTempPath(),"fronglet-hall-recheck-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        try{
            var lib=new WorldLibrary(path);var session=lib.Create("Conditional recheck fixture",before.Settings,[
                new(){RegistryId="ground-default",ApiModelId="fixture"},new(){RegistryId="sun-default",ApiModelId="fixture"}]);
            string id=session.Entry.Id;lib.Save(id,"Conditional recheck fixture",before,session.Profiles);
            lib.Save(id,"Conditional recheck fixture",onRoute,session.Profiles);
            var active=lib.Load(id).World;var eater=active.Creatures.Single(f=>f.Id==recipientId);
            Check(!active.HallEvidenceRecheckEnabled&&active.SettlementGoals.Single().ActorId==eater.Id&&
                active.Buildings.Single().Stock["mushroom"]==1,"real SQLite reload resumes existing trip without enabling new checks");
            Resolve(active);Check(TypedEvent(active,"hall_meal",recipientId,hallId,1)&&active.Buildings.Single().Stock["mushroom"]==0,
                "restored trip debits once at the physical hall");
            var earlier=lib.ListBackups(id).First();
            var rolled=lib.RestoreBackup(id,earlier.BackupId,done,session.Profiles).World;
            Check(Memory(rolled,rolled.Creatures.Single(f=>f.Id==recipientId))?.LastDeposit==null &&
                rolled.Buildings.Single().Stock.GetValueOrDefault("mushroom")==0 && rolled.Creatures.Single(f=>f.Id==donorId).PersonalInventory.Count("mushroom")==2,
                "SQLite rollback before parcel removes the sighting and restores both donor portions");
            var later=lib.ListBackups(id).First();
            var forward=lib.RestoreBackup(id,later.BackupId,WorldSnapshots.Capture(rolled),session.Profiles).World;
            var fed=forward.Creatures.Single(f=>f.Id==recipientId);
            Check(fed.Hunger==done.Creatures.Single(f=>f.Id==recipientId).Hunger&&
                Memory(forward,fed)?.HallId==hallId,"SQLite roll-forward restores the actual eater's post-meal hunger and hall memory");
            forward.Step(.05f);
            Check(forward.SettlementGoals.Count==0&&forward.Buildings.Single(b=>b.Id==hallId).Stock["mushroom"]==0&&
                forward.Creatures.Single(f=>f.Id==donorId).PersonalInventory.Count("mushroom")==1&&
                !forward.RecentSettlementEvents.Any(e=>e.Kind is "hall_meal" or "hall_food_deposited"),
                "roll-forward preserves committed physical state without replaying transient transactions");
        }finally{Directory.Delete(path,true);}
    }
    public static void Main()
    {
        Baseline();Positive();
        Console.WriteLine("HALL_EVIDENCE_RECHECK_PASS checks="+checks+" model_adoption_measured=false");
    }
}
