using System.Numerics;
using Fronglet.Simulation;
using Fronglet.Inference;

public static class EconomyRepairChecks
{
    public static void Run(Action<bool,string> check)
    {
        SimulationWorld World(int population=4)=>SettlementFixture.Create(new WorldSettings{Mode="mock",StartWithEgg=false,InitialPopulation=population,PopulationCap=40,InitialChunkColumns=3,InitialChunkRows=3,Seed=4317});
        BuildingState Place(SimulationWorld w,string kind,Vector2 desired)
        {var at=w.Terrain.Plots.OrderBy(p=>Vector2.DistanceSquared(p.Center,desired)).First(p=>w.CanPlaceBuilding(kind,p.Center));return w.PlaceBuilding(kind,at.Center)!;}
        void Tick(SimulationWorld w,float seconds){for(int i=0;i<(int)Math.Ceiling(seconds/.05f);i++)w.Step(.05f);}
        void At(Frong f,Vector2 at){f.Position=f.PreviousPosition=f.Target=at;f.Route.Clear();f.Hunger=0;f.Energy=100;}
        var craft=World();var a=craft.Creatures[0];var shop=Place(craft,"workshop",a.Position);At(a,shop.Center);craft.Inventory.Clear();craft.Inventory["timber"]=4;craft.Inventory["stone"]=1;shop.Stock["timber"]=4;shop.Stock["stone"]=1;
        craft.AssignWorker(shop.Id,a.Id,"craft");Tick(craft,8.2f);
        check(craft.Inventory.GetValueOrDefault("axe")==1&&shop.Stock.GetValueOrDefault("axe")==1&&craft.Inventory.GetValueOrDefault("timber")==0&&shop.Stock.GetValueOrDefault("timber")==0&&shop.Stock.GetValueOrDefault("stone")==0,"crafting removes both aggregate balances and the consumed local allocations exactly once");
        var restored=WorldSnapshots.Restore(WorldSnapshots.Capture(craft));
        check(restored.Inventory.GetValueOrDefault("timber")==0&&restored.Buildings.Single().Stock.GetValueOrDefault("timber")==0,"consumed workshop stock stays consumed after snapshot restoration");
        var remote=World();a=remote.Creatures[0];var far=Place(remote,"workshop",a.Position+new Vector2(220,0));At(a,remote.FindLand(far.Center+new Vector2(-220,0)));remote.Inventory.Clear();remote.Inventory["axe"]=1;far.Stock["axe"]=1;
        check(Vector2.Distance(a.Position,far.Center)>50&&!remote.TakeSharedItem(a.Id,"axe")&&remote.Inventory["axe"]==1&&far.Stock["axe"]==1,"shared pickup cannot teleport stock allocated to a distant building");
        remote.Inventory["axe"]=2;
        check(remote.TakeSharedItem(a.Id,"axe")&&remote.Inventory["axe"]==1&&far.Stock["axe"]==1,"unallocated observer supplies remain available without debiting distant allocations");
        At(a,far.Center);
        check(remote.TakeSharedItem(a.Id,"axe")&&remote.Inventory["axe"]==0&&far.Stock["axe"]==0&&a.PersonalInventory.Count("axe")==2,"nearby allocated stock transfers with its aggregate balance");
        var stale=World();a=stale.Creatures[0];shop=Place(stale,"workshop",a.Position);At(a,shop.Center);stale.PlayerGiveItem(a.Id,"timber",2);
        var context=stale.Capture(a);int index=context.Economy!.ToList().FindIndex(o=>o.Action=="deposit");a.PendingRequest=context.RequestId;
        // A legacy work completion mutates personal stock without invalidating the
        // outstanding request. Revalidation must not reinterpret its old quantity.
        a.PersonalInventory.TryAdd("timber",2);
        check(index>=0&&!stale.Apply(new(context,new("item"+index,a.Position,"Deposit captured quantity")))&&a.PersonalInventory.Count("timber")==4&&shop.Stock.GetValueOrDefault("timber")==0,"ordinary decision application rejects a captured deposit whose offered quantity changed");
        var capacity=World(7);shop=Place(capacity,"workshop",capacity.Creatures[0].Position);var restaurant=Place(capacity,"restaurant",shop.Center+new Vector2(100,0));
        check(capacity.AssignWorker(shop.Id,capacity.Creatures[0].Id,"craft")&&capacity.AssignWorker(shop.Id,capacity.Creatures[1].Id,"craft")&&!capacity.AssignWorker(shop.Id,capacity.Creatures[2].Id,"craft")&&shop.WorkerIds.Count==2,"manual workshop assignment enforces the autonomous two-worker capacity");
        check(capacity.AssignWorker(shop.Id,capacity.Creatures[0].Id,"crafter")&&shop.WorkerIds.Count==2,"reassigning an existing employee does not duplicate or exceed capacity");
        check(capacity.AssignWorker(restaurant.Id,capacity.Creatures[2].Id,"both")&&capacity.AssignWorker(restaurant.Id,capacity.Creatures[3].Id,"cook")&&capacity.AssignWorker(restaurant.Id,capacity.Creatures[4].Id,"fisher")&&!capacity.AssignWorker(restaurant.Id,capacity.Creatures[5].Id,"both")&&restaurant.WorkerIds.Count==3,"manual restaurant assignment enforces three employees across roles");

        var routeWorld=World();a=routeWorld.Creatures[0];var unreachable=new Vector2(-100000,-100000);
        var blocked=routeWorld.MoveForTask(a,unreachable,.05f);long searches=routeWorld.WorkRouteSearches;
        for(int i=0;i<100;i++)routeWorld.MoveForTask(a,unreachable,.05f);
        bool heldBack=blocked==WorkMoveResult.Blocked&&routeWorld.WorkRouteSearches==searches;
        routeWorld.MoveForTask(a,unreachable+new Vector2(30,0),.05f);bool targetInvalidated=routeWorld.WorkRouteSearches==searches+1;
        a.Position+=new Vector2(20,0);routeWorld.MoveForTask(a,unreachable+new Vector2(30,0),.05f);bool startInvalidated=routeWorld.WorkRouteSearches==searches+2;
        routeWorld.Expand(true);routeWorld.MoveForTask(a,unreachable+new Vector2(30,0),.05f);bool terrainInvalidated=routeWorld.WorkRouteSearches==searches+3;
        var legal=routeWorld.FindLand(a.Position+new Vector2(30,0));var moving=routeWorld.MoveForTask(a,legal,.05f);At(a,legal);
        check(heldBack&&targetInvalidated&&startInvalidated&&terrainInvalidated&&moving==WorkMoveResult.Moving&&routeWorld.MoveForTask(a,legal,.05f)==WorkMoveResult.Arrived,"blocked route searches back off while target, origin and terrain changes invalidate the cache; movement outcomes stay explicit");
        var local=World();a=local.Creatures[0];shop=Place(local,"workshop",a.Position+new Vector2(220,0));At(a,local.FindLand(shop.Center+new Vector2(-220,0)));a.FacingDirection=-Vector2.Normalize(shop.Center-a.Position);a.FaceTarget=null;
        var hidden=local.Capture(a);a.PendingRequest=hidden.RequestId;
        check(!hidden.WorkOpportunity&&!local.Apply(new(hidden,new("work",a.Position,"Find hidden job")))&&a.WorkplaceId==null,"unassigned workers do not discover hidden vacant workplaces through global state");
        var fishing=World();a=fishing.Creatures[0];var shores=fishing.Terrain.Plots.Select(p=>p.Center).Where(p=>fishing.CanWalk(p)&&new[]{new Vector2(20,0),new(0,20),new(-20,0),new(0,-20)}.Any(d=>fishing.Terrain.IsWater(p+d))).ToArray();
        var inland=fishing.Terrain.Plots.Select(p=>p.Center).Where(fishing.CanWalk).OrderByDescending(p=>shores.Min(s=>Vector2.DistanceSquared(p,s))).First();
        restaurant=Place(fishing,"restaurant",inland);At(a,inland);fishing.Inventory.Clear();fishing.PlayerGiveItem(a.Id,"fishing_rod");fishing.AssignWorker(restaurant.Id,a.Id,"fisher");Tick(fishing,3.3f);
        check(shores.All(p=>Vector2.DistanceSquared(a.Position,p)>SimulationWorld.VisionRadius*SimulationWorld.VisionRadius)&&a.Action=="wait"&&a.NextDecision>fishing.Time&&a.EventJournal.All(e=>e.Type!="shore")&&a.LastIntent.Contains("reconsider"),"fisher without visible or remembered shoreline releases blocked work after a bounded wait");
        var legacy=World();shop=Place(legacy,"workshop",legacy.Creatures[0].Position);legacy.Inventory["timber"]=2;shop.Stock["timber"]=5;
        var old=WorldSnapshots.Restore(WorldSnapshots.Capture(legacy));
        check(old.Inventory["timber"]==2&&old.Buildings.Single().Stock["timber"]==2,"legacy overallocated claims are reconciled without minting aggregate resources");
    }
}
