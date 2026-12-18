using Fronglet.Simulation;
using System.Text.Json;

internal static class EggVisitorChecks
{
    internal static void Run(Action<bool,string> check,SimulationWorld grownEggWorld)
    {
        var before=WorldSnapshots.Capture(grownEggWorld);
        var host=before.Lifecycle!.Frongs.Single().Id;
        SimulationWorld Candidate()=>WorldSnapshots.Restore(before with{Settings=before.Settings with{AllowEggVisitor=true,InitialPopulation=1}});
        check(!before.Settings.AllowEggVisitor&&!JsonSerializer.Serialize(before.Settings).Contains("AllowEggVisitor")&&
            !JsonSerializer.Serialize(before.Lifecycle).Contains("WelcomedGroundVisitorId")&&!grownEggWorld.TryWelcomeEggVisitor(host,out _),"old/default worlds omit preview fields and stay solo");
        var ordinary=new SimulationWorld(new(){AllowEggVisitor=true,StartWithEgg=false,InitialPopulation=1});
        check(!ordinary.TryWelcomeEggVisitor(ordinary.Creatures[0].Id,out _),"preview does not introduce actors in adult starts");
        var world=Candidate();
        check(world.Creatures.Count==1&&!world.TryWelcomeEggVisitor(Guid.NewGuid(),out _),"opt-in alone or wrong host cannot create a visitor");
        var hostFrong=world.Creatures.Single();hostFrong.Held=true;
        check(!world.TryWelcomeEggVisitor(host,out _),"blocked while the hatchling is held");hostFrong.Held=false;
        world.UpdateSpeciesLimits(1,40);
        check(!world.TryWelcomeEggVisitor(host,out _),"Ground cap cannot be bypassed");
        world.UpdateSpeciesLimits(2,40);world.UpdatePreferences(world.Settings with{PopulationCap=1});
        check(!world.TryWelcomeEggVisitor(host,out _),"global cap cannot be bypassed");
        world.UpdatePreferences(world.Settings with{PopulationCap=2});
        var blocked=Candidate();var tile=PlotTerrain.At(blocked.Creatures[0].Position);
        foreach(var (dx,dy) in new[]{(1,0),(0,1),(-1,0),(0,-1)})
            blocked.Props.Add(new WorldProp(Guid.NewGuid(),"rock",new(tile.X+dx,tile.Y+dy)));
        check(!blocked.TryWelcomeEggVisitor(host,out _)&&blocked.Creatures.Count==1&&blocked.CaptureLifecycle().WelcomedGroundVisitorId==null,
            "four occupied neighbors fail without spending the one-time invitation");
        // Only touch new actor setup, never reinitialize the host's needs, belongings or relationships.
        var needs=(hostFrong.Hunger,hostFrong.Energy,hostFrong.Health,hostFrong.ObserverTrust);int owned=hostFrong.PersonalInventory.Count("apple");
        check(world.TryWelcomeEggVisitor(host,out _)&&world.Creatures.Count==2,"explicit mature invitation admits exactly one actor");
        var guest=world.Creatures.Single(f=>f.Id!=host);
        check(guest.Species=="ground"&&guest.LifeStage=="adult"&&guest.BirthEggId==null&&guest.Name!=hostFrong.Name&&world.CanWalk(guest.Position)&&
            Navigation.Clear(world,hostFrong.Position,guest.Position)&&guest.PersonalInventory.Capacity==world.Settings.InventorySlots,"visitor is a distinct adult on adjacent reachable ground with a real private inventory");
        check((hostFrong.Hunger,hostFrong.Energy,hostFrong.Health,hostFrong.ObserverTrust)==needs&&hostFrong.PersonalInventory.Count("apple")==owned&&
            !hostFrong.Relationships.ContainsKey(guest.Id)&&!guest.Relationships.ContainsKey(host),"arrival conserves host, inventory and social autonomy");
        check(!world.TryWelcomeEggVisitor(host,out _)&&world.CaptureLifecycle().WelcomedGroundVisitorId==guest.Id,"double press cannot respawn a visitor");
        var copy=WorldSnapshots.Restore(WorldSnapshots.Capture(world));
        check(copy.Creatures.Count==2&&copy.Creatures.Any(f=>f.Id==guest.Id)&&!copy.TryWelcomeEggVisitor(host,out _),"snapshot/checkpoint restores actor identity and used invitation");
        var replay=Candidate();
        check(replay.TryWelcomeEggVisitor(host,out _)&&replay.Creatures.Last().Id==guest.Id,"replaying an old checkpoint derives the same visitor from the original egg");
        try{world.RestoreLifecycle(world.CaptureLifecycle() with{WelcomedGroundVisitorId=Guid.NewGuid()});check(false,"missing visitor identity rejected");}
        catch(InvalidDataException){check(world.CaptureLifecycle().WelcomedGroundVisitorId==guest.Id,"invalid receipt rejected without mutating live state");}
    }
}
