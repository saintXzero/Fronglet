using System.Numerics;
using Fronglet.Inference;

namespace Fronglet.Simulation;

/// <summary>Isolated development fixture shared by core and opt-in native capture.
/// Never invoked by normal world creation. Live evaluation uses only the staged initial state.</summary>
public static class SettlementFixture
{
    public static void ArrangeFacingReview(SimulationWorld world,Vector2 center)
    {
        if(world.Settings.Mode!="mock"||world.Creatures.Count!=16)throw new ArgumentException("Facing review requires an explicit sixteen-actor mock fixture.");
        for(int i=0;i<16;i++)
        {
            var f=world.Creatures[i];int row=f.Species=="sun"?1:0,index=world.Creatures.Take(i).Count(x=>x.Species==f.Species);
            var point=center+new Vector2((index-3.5f)*28,(row-.5f)*65);f.Position=f.PreviousPosition=f.Target=point;f.FaceTarget=null;
            float angle=index*MathF.Tau/8;f.FacingDirection=new(MathF.Cos(angle),MathF.Sin(angle));
        }
    }
    public static void ArrangeCrowdedReview(SimulationWorld world,Vector2 center)
    {
        if(world.Settings.Mode!="mock"||world.Creatures.Count<5)throw new ArgumentException("Crowded review requires an explicit mock fixture.");
        var members=world.Creatures.Take(5).ToArray();var session=new ConversationState(Guid.Parse("9826b4d2-972c-4c8c-82bc-ad2b2502acf7"),members[0].Id,members[1].Id,world.Time,center){Phase="talk",LastSpeakerId=members[1].Id,NextSpeakerId=members[2].Id};
        foreach(var f in world.Creatures.Skip(5))f.Position=f.PreviousPosition=f.Target=center+new Vector2(500,500);
        for(int i=0;i<5;i++){var f=members[i];float angle=i*MathF.Tau/5;f.Position=f.PreviousPosition=f.Target=center+new Vector2(MathF.Cos(angle)*25,MathF.Sin(angle)*25);f.FacingDirection=Vector2.Normalize(center-f.Position);f.FaceTarget=center;if(i>=2)session.Participants.Add(f.Id);}
        foreach(var line in new[]{(members[0],"How are you feeling today?"),(members[1],"A little tired. Will you sit with me?"),(members[0],"Of course. What would help you rest?")})session.Lines.Add(new(line.Item1.Id,line.Item2,world.Time,Id:Guid.NewGuid()));
        session.PresentationId=session.Lines[1].Id;world.Conversations.Add(session);
    }
    public static void SleepHallReview(SimulationWorld world,BuildingState hall)
    {
        if(world.Settings.Mode!="mock"||hall.Kind!="town_hall"||hall.SleepingSlots.Any(id=>id==null))throw new ArgumentException("Sleep review requires a full disposable hall.");
        for(int i=0;i<3;i++){var f=world.Creatures.Single(f=>f.Id==hall.SleepingSlots[i]);f.Position=f.PreviousPosition=f.Target=hall.Position+new Vector2(0,i*18);f.Action="sleep";f.FaceTarget=null;}
    }
    public static SimulationWorld Create(WorldSettings settings)
    {
        if(settings.Mode!="mock"||settings.StartWithEgg||settings.InitialPopulation<2)throw new ArgumentException("Settlement fixture requires a disposable mock adult world.");
        var w=new SimulationWorld(settings);w.Props.Clear();w.Inventory["timber"]=0;
        var anchor=w.Terrain.Plots.OrderBy(p=>Vector2.DistanceSquared(p.Center,new(790,500))).First(p=>Enumerable.Range(-7,15).All(x=>Enumerable.Range(-3,13).All(y=>w.CanWalk(new Plot(p.X+x,p.Y+y).Center)&&w.Terrain.WaterMask(new(p.X+x,p.Y+y))==0)));
        foreach(var f in w.Creatures){f.Position=f.PreviousPosition=f.Target=anchor.Center;f.FacingDirection=Vector2.UnitY;f.FaceTarget=null;f.Hunger=0;f.Energy=100;f.NextSocialTime=1000;}
        foreach(var offset in new[]{(-2,4),(2,4),(-3,6),(3,6),(-1,7),(1,7)})w.Props.Add(new(Guid.NewGuid(),"tree",new(anchor.X+offset.Item1,anchor.Y+offset.Item2)));
        return w;
    }
    public static SimulationWorld CreateWithHallGoal(WorldSettings settings)
    {
        var w=Create(settings);var founder=w.Creatures[0];var c=w.Capture(founder);int choice=c.SettlementOffers!.ToList().FindIndex(o=>o.Action=="found_hall");
        if(choice<0)throw new InvalidOperationException("Fixture must expose a legal hall goal.");founder.PendingRequest=c.RequestId;
        if(!w.Apply(new(c,new("settle"+choice,founder.Position,"Fixture chooses hall"))))throw new InvalidOperationException("Fixture hall goal rejected.");
        return w;
    }
    public static SimulationWorld CreateLivingHall()
    {
        var w=SettlementFixture.CreateWithHallGoal(new(){Mode="mock",Seed=4317,InitialPopulation=3,StartingHunger=0,StartingEnergy=100,DayLengthSeconds=3600,AutosaveEnabled=false});
        for(int i=0;i<7200&&!w.Buildings.Any(b=>b.Kind=="town_hall");i++)w.Step(.05f);
        var hall=w.Buildings.Single(b=>b.Kind=="town_hall");w.Props.Clear();w.Foods.Clear();
        foreach(string food in SimulationWorld.FoodTypes)w.Inventory[food]=0;
        var start=w.FindLand(hall.Center-new Vector2(90,0));
        for(int i=0;i<3;i++){var f=w.Creatures[i];f.Position=f.PreviousPosition=f.Target=i==0?start:hall.Center;f.FacingDirection=Vector2.UnitX;f.FaceTarget=null;f.Hunger=20;f.Energy=100;f.Action="wait";f.NextSocialTime=w.Time+1000;f.NextDecision=w.Time;f.Personality=f.Personality with{Generosity=1,Greed=0};w.AssignHouse(hall.Id,f.Id);}
        w.Creatures[1].Hunger=50;w.PlaceFood(w.FindLand(start+new Vector2(100,0)),"mushroom");w.Foods[0].Portions=2;return w;
    }
    // Explicit mock-only driver for native capture. Production live trials never call these.
    public static bool ChooseLivingHallFixtureAction(SimulationWorld w,Guid actorId,string action)
    {
        if(w.Settings.Mode!="mock")throw new ArgumentException("Mock fixture required.");
        var f=w.Creatures.Single(c=>c.Id==actorId);var c=w.Capture(f);string choice=action;
        if(action=="provision_hall")
        {int index=c.SettlementOffers?.ToList().FindIndex(o=>o.Action==action)??-1;if(index<0)return false;choice="settle"+index;}
        else if(action!="sleep")throw new ArgumentException("Unsupported fixture action.");
        f.PendingRequest=c.RequestId;return w.Apply(new(c,new(choice,f.Position,"Mock capture fixture")));
    }
    public static void ExhaustLivingHallContributor(SimulationWorld w,Guid actorId)
    {
        if(w.Settings.Mode!="mock"||w.HallProvisionFor(actorId)?.Status!="active")throw new ArgumentException("Active mock delivery required.");
        w.Creatures.Single(f=>f.Id==actorId).Energy=10;
    }
}
