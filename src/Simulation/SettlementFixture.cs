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
