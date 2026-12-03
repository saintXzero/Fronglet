using System.Numerics;
using Fronglet.Inference;
using Fronglet.Persistence;
using Fronglet.Simulation;

internal static class HallProvisioningChecks
{
    internal static SimulationWorld Fixture()
    {
        var w=SettlementFixture.CreateWithHallGoal(new(){Mode="mock",Seed=4317,InitialPopulation=3,StartingHunger=0,StartingEnergy=100,DayLengthSeconds=3600,AutosaveEnabled=false});
        for(int i=0;i<7200&&!w.Buildings.Any(b=>b.Kind=="town_hall");i++)w.Step(.05f);
        var hall=w.Buildings.Single(b=>b.Kind=="town_hall");w.Props.Clear();w.Foods.Clear();
        foreach(string food in SimulationWorld.FoodTypes)w.Inventory[food]=0;
        var start=w.FindLand(hall.Center-new Vector2(90,0));
        for(int i=0;i<3;i++){var f=w.Creatures[i];f.Position=f.PreviousPosition=f.Target=i==0?start:hall.Center;f.FacingDirection=Vector2.UnitX;f.FaceTarget=null;f.Hunger=20;f.Energy=100;f.Action="wait";f.NextSocialTime=w.Time+1000;f.NextDecision=w.Time;f.Personality=f.Personality with{Generosity=1,Greed=0};w.AssignHouse(hall.Id,f.Id);}
        w.Creatures[1].Hunger=50;w.PlaceFood(w.FindLand(start+new Vector2(100,0)),"mushroom");w.Foods[0].Portions=2;return w;
    }
    private static bool Choose(SimulationWorld w,Frong f,string action,DecisionContext? captured=null)
    {
        var c=captured??w.Capture(f);int index=c.SettlementOffers?.ToList().FindIndex(o=>o.Action==action)??-1;if(index<0)return false;
        f.PendingRequest=c.RequestId;return w.Apply(new(c,new("settle"+index,f.Position,"Fixture chooses offered goal")));
    }
    private static bool Until(SimulationWorld w,Func<bool> condition,int ticks=4000)
    {for(int i=0;i<ticks&&!condition();i++)w.Step(.05f);return condition();}
    private static float FoodTotal(SimulationWorld w)=>w.Foods.Sum(x=>x.Portions)+w.Creatures.Sum(f=>f.PersonalInventory.Items.Where(x=>ItemCatalog.IsFood(x.Kind)).Sum(x=>x.Quantity))+w.Buildings.Where(b=>b.Kind=="town_hall").Sum(b=>b.Stock.Where(x=>ItemCatalog.IsFood(x.Key)).Sum(x=>x.Value));
    public static async Task RunAsync(Action<bool,string> check)
    {
        var w=Fixture();var actor=w.Creatures[0];var hall=w.Buildings.Single();float initial=FoodTotal(w);
        var provider=new Provider(actor.Id,w.Creatures[1].Id);await using(var scheduler=new CognitionScheduler(provider,2,8,5))
        {
            for(int i=0;i<1800&&w.SettlementEventCounts.GetValueOrDefault("hall_meal")==0;i++)
            {
                w.QueueDecisions(scheduler);while(scheduler.TryTake(out var result))w.Apply(result!);w.Step(.05f);await Task.Delay(1);
            }
        }
        var complete=w.HallProvisionFor(actor.Id);
        check(complete is{Status:"completed",Gathered:2,Deposited:2}&&provider.ChoseProvision&&w.SettlementEventCounts.GetValueOrDefault("hall_meal")==1&&hall.Stock.GetValueOrDefault("mushroom")==1,"Living Hall ordinary decision queue gathers, walks, deposits and feeds another resident without forced physical steps");
        check(Math.Abs(FoodTotal(w)+1-initial)<.001&&actor.Memories.Any(m=>m.OtherId==hall.Id&&m.Text.Contains("delivered 2 mushroom")),"Living Hall food remains finite and delivery memory describes only the actual transaction");
        check(!w.GetSettlementOffers(actor).Any(o=>o.Action=="provision_hall"),"completed hall contributors have a bounded cooldown instead of constant donations");

        w=Fixture();actor=w.Creatures[0];hall=w.Buildings.Single();check(Choose(w,actor,"provision_hall"),"Living Hall shortage exposes a typed model-selected provision offer");
        var before=WorldSnapshots.Capture(w);var restored=WorldSnapshots.Restore(before);Guid id=actor.Id;
        check(restored.HallProvisionFor(id)?.Phase=="gather"&&Until(restored,()=>restored.HallProvisionFor(id)?.Phase=="return"),"Living Hall reload before gathering resumes travel and finite collection");
        var carried=WorldSnapshots.Capture(restored);var carrying=WorldSnapshots.Restore(carried);
        check(Until(carrying,()=>carrying.HallProvisionFor(id)?.Status=="completed")&&carrying.Buildings.Single().Stock.GetValueOrDefault("mushroom")==2,"Living Hall reload after gathering deposits its owned portions once");
        var conflict=WorldSnapshots.Restore(carried);var donor=conflict.Creatures[0];var friend=conflict.Creatures[1];
        conflict.UpdatePreferences(conflict.Settings with{DevMode=true});
        check(!conflict.RequestFriendVisit(donor.Id,friend.Id,true)&&!conflict.RequestFriendVisit(donor.Id,friend.Id,false)&&WorldSnapshots.Restore(WorldSnapshots.Capture(conflict)).HallProvisionFor(donor.Id)?.Status=="active","ordinary and developer friend visits cannot replace a committed hall delivery or corrupt its save");
        check(conflict.Stab(donor.Id)&&conflict.HallProvisionFor(donor.Id)?.Status=="paused"&&WorldSnapshots.Restore(WorldSnapshots.Capture(conflict)).HallProvisionFor(donor.Id)?.Status=="paused"&&donor.PersonalInventory.Count("mushroom")==2,"injury pauses delivery before the next tick and preserves an immediately reloadable save");
        var done=WorldSnapshots.Capture(carrying);var again=WorldSnapshots.Restore(done);for(int i=0;i<50;i++)again.Step(.05f);
        check(again.HallProvisionFor(id)?.Deposited==2&&again.Buildings.Single().Stock.GetValueOrDefault("mushroom")==2&&FoodTotal(again)==2,"Living Hall completed reload cannot duplicate collection or deposit");
        var legacy=WorldSnapshots.Capture(Fixture()) with{HallProvisions=null};check(WorldSnapshots.Restore(legacy).CaptureHallProvisions().Count==0,"older v3 saves without hall tasks load without inventing goals");
        bool invalid=false;try{WorldSnapshots.Restore(carried with{HallProvisions=[carried.HallProvisions!.Single() with{Deposited=3}]});}catch(InvalidDataException){invalid=true;}check(invalid,"impossible hall provisioning quantities fail snapshot validation");

        var race=Fixture();var a=race.Creatures[0];var b=race.Creatures[2];b.Position=b.PreviousPosition=b.Target=a.Position;var ca=race.Capture(a);var cb=race.Capture(b);
        check(Choose(race,a,"provision_hall",ca)&&Choose(race,b,"provision_hall",cb),"two captured hall contributors may reserve intentions but not duplicate food ownership");
        Until(race,()=>race.HallProvisionFor(a.Id)?.Status is "completed" or "failed"&&race.HallProvisionFor(b.Id)?.Status is "completed" or "failed");
        check(race.CaptureHallProvisions().Sum(p=>p.Gathered)==2&&FoodTotal(race)==2&&race.CaptureHallProvisions().Count(p=>p.Status=="completed")==1,"competing hall gatherers revalidate the one finite source; the loser gains no food");
        var stale=Fixture();a=stale.Creatures[0];var offered=stale.Capture(a);stale.Foods[0].Portions=0;
        check(!Choose(stale,a,"provision_hall",offered)&&stale.HallProvisionFor(a.Id)==null,"depleted sources invalidate the captured hall goal before admission");
        var unseen=Fixture();a=unseen.Creatures[0];a.FacingDirection=-Vector2.UnitX;
        check(!unseen.Capture(a).SettlementOffers!.Any(o=>o.Action=="provision_hall"),"hall provisioning cannot discover an unseen source or hall through global world state");
        var full=Fixture();a=full.Creatures[0];a.PersonalInventory=new(1);full.PlayerGiveItem(a.Id,"timber",20);
        check(!full.Capture(a).SettlementOffers!.Any(o=>o.Action=="provision_hall"),"a full personal inventory cannot accept a hall collection goal");
        var selfish=Fixture();a=selfish.Creatures[0];a.Personality=a.Personality with{Generosity=0,Greed=1};
        check(!selfish.GetSettlementOffers(a).Any(o=>o.Action=="provision_hall"),"possessive personality may decline to expose a contribution rather than enforcing universal donors");
        var pause=WorldSnapshots.Restore(carried);a=pause.Creatures[0];a.Energy=10;pause.Step(.05f);
        check(pause.HallProvisionFor(a.Id)?.Status=="paused"&&a.Action!="provision"&&a.PersonalInventory.Count("mushroom")==2,"exhaustion pauses hall delivery without losing carried food");
        a.Energy=95;check(Until(pause,()=>pause.HallProvisionFor(a.Id)?.Status=="completed"),"a safe interrupted hall delivery can resume without another inference request");
        var hungry=WorldSnapshots.Restore(carried);a=hungry.Creatures[0];a.Hunger=90;
        check(Until(hungry,()=>hungry.HallProvisionFor(a.Id)?.Status is "completed" or "failed")&&hungry.HallProvisionFor(a.Id)!.Eaten>=1&&FoodTotal(hungry)+hungry.HallProvisionFor(a.Id)!.Eaten==2,"urgent hunger uses an actually gathered portion before donating and preserves food conservation");
        var picked=WorldSnapshots.Restore(carried);a=picked.Creatures[0];check(picked.BeginPickup(a.Id)&&picked.HallProvisionFor(a.Id)?.Status=="failed"&&a.PersonalInventory.Count("mushroom")==2,"observer pickup terminates the hall task safely while actual food remains owned");
        var survival=Fixture();a=survival.Creatures[0];var safeHall=survival.Buildings.Single();a.Position=a.PreviousPosition=a.Target=safeHall.Center;safeHall.Stock["apple"]=1;
        check(Choose(survival,a,"provision_hall"),"urgent meal fixture begins with one ordinary hall provision goal");a.Hunger=90;survival.Foods[0].Portions=0;
        check(Choose(survival,a,"eat_hall")&&survival.HallProvisionFor(a.Id)?.Status=="failed"&&survival.SettlementGoals.Count==1,"urgent hunger may replace a paused hall delivery with the sole visible stocked-hall meal goal");
        survival.Step(.05f);check(safeHall.Stock["apple"]==0&&a.Hunger<85&&survival.SettlementGoals.Count==0,"the urgent hall meal consumes one actual portion and releases its goal");
        var promiseSurvival=Fixture();a=promiseSurvival.Creatures[0];safeHall=promiseSurvival.Buildings.Single();a.Position=a.PreviousPosition=a.Target=safeHall.Center;safeHall.Stock["apple"]=1;
        check(promiseSurvival.StartFoodPlan(a.Id,promiseSurvival.Creatures[1].Id,safeHall.Center.X,safeHall.Center.Y),"urgent personal promise fixture starts from a real visible food source");a.Hunger=90;promiseSurvival.Foods[0].Portions=0;
        check(Choose(promiseSurvival,a,"eat_hall")&&promiseSurvival.PlanFor(a.Id)?.Status=="failed"&&promiseSurvival.SettlementGoals.Count==1,"an unfulfilled personal promise cannot starve its actor by suppressing the urgent hall meal");
        promiseSurvival.Step(.05f);check(a.Hunger<85&&safeHall.Stock["apple"]==0,"survival replacement after a personal promise remains a finite physical meal");
        var gone=Fixture();a=gone.Creatures[0];Choose(gone,a,"provision_hall");gone.Foods[0].Portions=0;Until(gone,()=>gone.HallProvisionFor(a.Id)?.Status=="failed");
        check(gone.HallProvisionFor(a.Id)?.Status=="failed"&&a.PersonalInventory.Count("mushroom")==0,"a remembered source depleted during travel fails without fabricating food");
        var stocked=WorldSnapshots.Restore(carried);stocked.Buildings.Single().Stock["berries"]=4;Until(stocked,()=>stocked.HallProvisionFor(id)?.Status=="failed");
        check(stocked.HallProvisionFor(id)?.Status=="failed"&&stocked.Creatures[0].PersonalInventory.Count("mushroom")==2,"a hall stocked by another contributor does not force excess donations or erase carried food");

        string directory=Path.Combine(Directory.GetCurrentDirectory(),"work","hall-check-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
        var library=new WorldLibrary(directory);var session=library.Create("Hall rollback",Fixture().Settings,[new(){RegistryId="ground-default",ApiModelId="fixture"},new(){RegistryId="sun-default",ApiModelId="fixture"}]);
        library.Save(session.Entry.Id,"Hall rollback",before,session.Profiles);library.Save(session.Entry.Id,"Hall rollback",carried,session.Profiles);
        var backup=library.ListBackups(session.Entry.Id).First();var rollback=library.RestoreBackup(session.Entry.Id,backup.BackupId,done,session.Profiles);
        check(rollback.World.HallProvisionFor(id)?.Phase=="gather"&&Until(rollback.World,()=>rollback.World.HallProvisionFor(id)?.Status=="completed")&&FoodTotal(rollback.World)==2,"SQLite rollback replays one physical hall transfer without duplicating portions");
        var forward=library.ListBackups(session.Entry.Id).First();var rollForward=library.RestoreBackup(session.Entry.Id,forward.BackupId,WorldSnapshots.Capture(rollback.World),session.Profiles);
        check(rollForward.World.HallProvisionFor(id)?.Status=="completed"&&rollForward.World.Buildings.Single().Stock.GetValueOrDefault("mushroom")==2,"SQLite roll-forward preserves the already completed hall deposit");
    }
    private sealed class Provider(Guid contributor,Guid beneficiary):IInferenceProvider
    {
        public string Label=>"Scripted Living Hall affordance fixture";public bool ChoseProvision;
        public Task<Decision> DecideAsync(DecisionContext c,CancellationToken token)
        {
            string action=c.CreatureId==contributor?"provision_hall":c.CreatureId==beneficiary?"eat_hall":"";
            int index=c.SettlementOffers?.ToList().FindIndex(o=>o.Action==action)??-1;if(index>=0){if(action=="provision_hall")ChoseProvision=true;return Task.FromResult(new Decision("settle"+index,c.Position,"Selected visible hall affordance"));}
            return Task.FromResult(new Decision("wait",c.Position,"No applicable hall goal"));
        }
    }
}
