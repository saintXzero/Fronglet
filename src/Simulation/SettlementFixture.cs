using System.Numerics;
using Fronglet.Inference;

namespace Fronglet.Simulation;

/// <summary>Isolated development fixture shared by core and opt-in native capture.
/// Never invoked by normal world creation or the live evaluator.</summary>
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
}
