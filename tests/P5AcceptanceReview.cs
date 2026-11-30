using System.Numerics;
using Fronglet.Inference;
using Fronglet.Simulation;

public static class P5AcceptanceReview
{
    private static SimulationWorld Fixture(int population=6)=>SettlementFixture.Create(new(){InitialPopulation=population,PopulationCap=population,StartingHunger=0,StartingEnergy=100,DayLengthSeconds=3600});
    private static bool Choose(SimulationWorld w,Frong f,string action)
    {
        var c=w.Capture(f);int i=c.SettlementOffers?.ToList().FindIndex(o=>o.Action==action)??-1;if(i<0)return false;
        f.PendingRequest=c.RequestId;return w.Apply(new(c,new("settle"+i,f.Position,"Review chooses captured affordance")));
    }
    private static bool Until(SimulationWorld w,Func<bool> done,float seconds=180){for(int i=0;i<seconds*20&&!done();i++)w.Step(.05f);return done();}
    private static bool Conserved(SimulationWorld w,SettlementTotals start){var t=w.TimberTotals();return t.Accounted-start.Accounted==t.Harvested-start.Harvested-(t.WorkshopConsumed-start.WorkshopConsumed);}
    public static void Run(Action<bool,string>? external=null)
    {
        int failures=0;void Check(bool ok,string label){if(external!=null)external(ok,label);else Console.WriteLine((ok?"PASS ":"FAIL ")+label);if(!ok)failures++;}
        var w=Fixture();var start=w.TimberTotals();Check(Choose(w,w.Creatures[0],"found_hall"),"P5 review founder accepts a captured hall goal");
        Check(Choose(w,w.Creatures[1],"help_site")&&Choose(w,w.Creatures[2],"help_site")&&!Choose(w,w.Creatures[3],"help_site"),"P5 review three workers reserve site; fourth refused");
        var overbooked=WorldSnapshots.Restore(WorldSnapshots.Capture(w));overbooked.Creatures[3].Action="settle";var invalid=WorldSnapshots.Capture(overbooked);
        invalid=invalid with{Settlements=invalid.Settlements! with{Goals=[..invalid.Settlements.Goals,new(overbooked.Creatures[3].Id,"help_site",overbooked.ConstructionSites.Single().Id,null,0,overbooked.Time+180)]}};
        bool rejected=false;try{WorldSnapshots.Restore(invalid);}catch(InvalidDataException){rejected=true;}
        Check(rejected,"P5 review corrupt fourth construction worker still rejected on load");
        Until(w,()=>w.Buildings.Any(b=>b.Kind=="town_hall"));var hall=w.Buildings.Single();
        Check(w.ConstructionSites.Single().Status=="completed"&&hall.ConsumedTimber==20&&Conserved(w,start)&&w.SettlementGoals.Count==0,"P5 review competing workers complete exactly one conserved hall");
        for(int i=0;i<3;i++)w.AssignHouse(hall.Id,w.Creatures[i].Id);
        var builder=w.Creatures[3];builder.Hunger=0;builder.Energy=100;builder.Position=builder.PreviousPosition=hall.Center;builder.FacingDirection=Vector2.UnitY;builder.FaceTarget=null;
        // An exhausted control has neither owned timber nor any remaining tree.
        // Removing fixture stock here models exhaustion, not a conservation run.
        var exhausted=WorldSnapshots.Restore(WorldSnapshots.Capture(w));
        foreach(var f in exhausted.Creatures){int n=f.PersonalInventory.Count("timber");if(n>0)f.PersonalInventory.TryRemove("timber",n);}
        exhausted.Props.RemoveAll(p=>p.Kind=="tree");
        Check(!Choose(exhausted,exhausted.Creatures[3],"found_house"),"P5 review no house reservation without any actual timber source");
        // Fund the positive path through real finite transfers, not creative gifts.
        foreach(var donorTimber in w.Creatures.Where(f=>f.Id!=builder.Id&&f.PersonalInventory.Count("timber")>0))
        {
            donorTimber.Position=donorTimber.PreviousPosition=hall.Center+new Vector2(8,0);
            int amount=Math.Min(8-builder.PersonalInventory.Count("timber"),donorTimber.PersonalInventory.Count("timber"));
            if(amount>0)w.GiveItem(donorTimber.Id,builder.Id,"timber",amount);
        }
        Check(builder.PersonalInventory.Count("timber")==8&&Conserved(w,start),"P5 review house funds transferred from harvested personal timber");
        Check(Choose(w,builder,"found_house"),"P5 review full hall enables a captured nearby house");
        bool built=Until(w,()=>w.Buildings.Any(b=>b.Kind=="house"));var house=w.Buildings.SingleOrDefault(b=>b.Kind=="house");
        Check(built&&house!.SettlementId==hall.Id&&house.ConsumedTimber==8&&house.ResidentId==builder.Id&&builder.HomeId==house.Id&&Conserved(w,start),"P5 review house completes with actual eight timber and resident");
        var reloaded=WorldSnapshots.Restore(WorldSnapshots.Capture(w));reloaded.Step(.05f);
        Check(built&&reloaded.Buildings.Count==2&&reloaded.TimberTotals()==w.TimberTotals(),"P5 review completed hall and house reload without duplicate debit");
        // Meal visitors are not construction workers. Save before stepping arrival.
        var donor=w.Creatures[4];donor.Position=hall.Center;w.PlayerGiveItem(donor.Id,"berries",8);w.DepositItem(donor.Id,hall.Id,"berries",8);
        int accepted=0;foreach(var f in w.Creatures.Take(4)){f.Position=f.PreviousPosition=hall.Center-new Vector2(0,40);f.FacingDirection=Vector2.UnitY;f.FaceTarget=null;f.Hunger=50;f.Energy=100;if(Choose(w,f,"eat_hall"))accepted++;}
        Check(accepted==4,"P5 review four Frongs can legitimately approach a hall meal");
        bool valid=true;string? detail=null;try{WorldSnapshots.Restore(WorldSnapshots.Capture(w));}catch(InvalidDataException e){valid=false;detail=e.Message;}
        Check(valid,"P5 review four accepted meal goals roundtrip through save: "+(detail??"ok"));
        Check(w.SettlementGoals.Count==4&&hall.Stock["berries"]==8&&Conserved(w,start),"P5 review live state remains intact after snapshot validation");
        if(external==null){Console.WriteLine($"P5 ACCEPTANCE REVIEW: {failures} failed");Environment.ExitCode=failures==0?0:1;}
    }
}
