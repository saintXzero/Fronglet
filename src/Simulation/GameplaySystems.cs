using System.Numerics;

namespace Fronglet.Simulation;

public sealed class BuildingState(Guid id,string kind,Vector2 position)
{
    public Guid Id { get; } = id;
    public string Kind { get; } = kind;
    public Vector2 Position { get; } = position;
    public int WidthPlots { get; } = 3;
    public int HeightPlots { get; } = 3;
    public Guid? ResidentId { get; internal set; }
    public Guid?[] SleepingSlots { get; } = kind=="town_hall"?new Guid?[3]:[];
    public Guid? SettlementId { get; internal set; }
    public int ConsumedTimber { get; internal set; }
    public List<Guid> WorkerIds { get; } = [];
    public Dictionary<string,int> Stock { get; } = [];
    public string Recipe { get; internal set; } = "axe";
    public float Progress { get; internal set; }
    public Vector2 Center => Position + new Vector2(20,20);
}

public sealed record BloodMark(Vector2 Position,string Cause,double Time);
public sealed record FrongGameplaySave(Guid Id,bool IsDead,string DeathCause,float Bleeding,Guid? ConversationPartnerId,float? FaceX,float? FaceY,Guid? HomeId,Guid? WorkplaceId,string WorkRole,string Tool,float WorkProgress,Guid? ActiveTreeId);
public sealed record BuildingGameplaySave(Guid Id,string Kind,float X,float Y,Guid? ResidentId,List<Guid> WorkerIds,Dictionary<string,int> Stock,string Recipe,float Progress,Guid? SettlementId=null,int ConsumedTimber=0,Guid?[]? SleepingSlots=null);
public sealed record BloodGameplaySave(float X,float Y,string Cause,double Time);
public sealed record GameplaySnapshot(int Version,List<FrongGameplaySave> Frongs,List<BuildingGameplaySave> Buildings,Dictionary<string,int> Inventory,List<Guid> DesignatedTrees,List<BloodGameplaySave> BloodMarks,List<ConversationGameplaySave> Conversations,long SaveRevision,List<SocialMemoryState>? SocialMemories=null,List<ConversationInvitation>? WaitingConversations=null,List<SelfReviewState>? SelfReviews=null,List<FriendVisit>? FriendVisits=null,List<PersonalPlan>? PersonalPlans=null,List<ConversationReflection>? ConversationReflections=null);

internal enum WorkMoveResult { Moving, Arrived, Blocked }

public sealed partial class SimulationWorld
{
    public static readonly string[] FoodTypes=["apple","berries","mushroom","bread","raw_fish","cooked_fish","stew"];
    public static readonly string[] BuildingKinds=["house","workshop","restaurant"]; // observer palette remains separate
    public static readonly string[] WorkshopRecipes=["axe","weapon","fishing_rod"];
    public List<BuildingState> Buildings { get; }=[];
    public Dictionary<string,int> Inventory { get; }=new() { ["timber"]=60,["stone"]=30,["axe"]=1,["fishing_rod"]=1,["weapon"]=0,["apple"]=12,["berries"]=12,["mushroom"]=6,["bread"]=6,["raw_fish"]=0,["cooked_fish"]=0 };
    public HashSet<Guid> DesignatedTrees { get; }=[];
    public List<BloodMark> BloodMarks { get; }=[];
    public List<ConversationState> Conversations { get; }=[];
    public long SaveRevision { get; private set; }
    public double DayPhase=>(Time/Settings.DayLengthSeconds+1.0/3)%1;
    public int DayNumber=>1+(int)(Time/Settings.DayLengthSeconds+1.0/3);
    public bool IsNight=>DayPhase<.22 || DayPhase>.78;
    public int ClockMinutes=>(int)(DayPhase*1440);
    private Vector2[] _shore=[];
    private int _shorePlotCount;
    private readonly Dictionary<Guid,(Vector2 Start,Vector2 Target,long Terrain,double RetryAt,int Attempts)> _failedWorkRoutes=[];
    private readonly Dictionary<Guid,(string Reason,double Until)> _blockedWork=[];
    internal long WorkRouteSearches {get;private set;}

    private readonly HashSet<Guid> _resolvedStoneDrops=[];

    public static float FoodNutrition(string kind)=>kind switch {"berries"=>18,"mushroom"=>26,"bread"=>30,"raw_fish"=>16,"cooked_fish"=>36,"stew"=>42,_=>24};
    public bool OfferFood(Vector2 position,string kind)
    {
        if(!FoodTypes.Contains(kind) || !PlaceFood(position,kind))return false;
        Foods[^1].Portions=1;PublishEvent("offering",position,null,.15f,"The observer offered food nearby.",Guid.Empty);SaveRevision++;return true;
    }
    public static int BuildingTimberCost(string kind)=>kind switch {"town_hall"=>20,"house"=>8,"workshop"=>12,"restaurant"=>10,_=>int.MaxValue};
    public static IReadOnlyDictionary<string,int> RecipeCost(string recipe)=>recipe switch
    {
        "axe"=>new Dictionary<string,int>{{"timber",4},{"stone",1}},
        "weapon"=>new Dictionary<string,int>{{"timber",5},{"stone",2}},
        "fishing_rod"=>new Dictionary<string,int>{{"timber",3}},
        _=>new Dictionary<string,int>{{"invalid",int.MaxValue}}
    };

    public bool Stab(Guid creatureId)
    {
        var victim=Creatures.Find(f=>f.Id==creatureId && !f.IsDead && !f.Held);
        if(victim==null)return false;
        EndConversationFor(victim.Id,"ended when I was hurt");ReleaseSettlementGoal(victim,false);victim.ActiveTreeId=null;victim.WorkProgress=0;
        _friendVisits.Remove(victim.Id);
        if(HasActiveHallProvision(victim.Id))UpdateHallProvision(victim,_hallProvisions[victim.Id] with{Status="paused",Note="Food delivery paused after injury."});
        if(HasActivePlan(victim.Id))StopPlan(victim,_plans[victim.Id],"Food promise interrupted by injury.");
        victim.Health=Math.Max(0,victim.Health-28);victim.Bleeding=Math.Min(12,victim.Bleeding+3.5f);
        victim.PendingRequest=null;victim.Revision++;victim.Route.Clear();victim.Action="wait";victim.Velocity=Vector2.Zero;
        victim.LastIntent="I was stabbed. I am bleeding and afraid.";
        victim.Memories.Add(new(Time,Guid.Empty,"The observer stabbed me. I was hurt and frightened."));
        TrimMemories(victim);BloodMarks.Add(new(victim.Position,"stabbed",Time));if(BloodMarks.Count>256)BloodMarks.RemoveAt(0);
        PublishEvent("attack",victim.Position,victim.Id,.8f,"The observer stabbed a Frong.",Guid.Empty);
        if(victim.Health<=0)Kill(victim,"stabbed");
        SaveRevision++;return true;
    }

    /// <summary>Called once by the renderer when a physically dropped stone reaches the ground.</summary>
    public int ResolveStoneImpact(Guid stoneId,float dropHeight)
    {
        var stone=Props.Find(p=>p.Id==stoneId && p.Kind=="rock" && !p.Held);
        if(stone==null || !float.IsFinite(dropHeight) || dropHeight<12 || !_resolvedStoneDrops.Add(stoneId))return 0;
        PublishEvent("impact",stone.Position,stone.Id,.25f,"A stone struck the ground nearby.",audible:true);
        int killed=0;
        foreach(var victim in Creatures.Where(f=>!f.IsDead && !f.Held && (PlotTerrain.At(f.Position)==PlotTerrain.At(stone.Position) || Vector2.DistanceSquared(f.Position,stone.Position)<11*11)).ToArray())
        {Kill(victim,"crushed");killed++;}
        return killed;
    }

    private void Kill(Frong victim,string cause)
    {
        if(victim.IsDead)return;
        var witnesses=Creatures.Where(f=>f.Id!=victim.Id&&CanSee(f,victim.Position)).ToArray();
        EndConversationFor(victim.Id,"ended when my companion was lost");
        _friendVisits.Remove(victim.Id);_reflections.Remove(victim.Id);if(_plans.TryGetValue(victim.Id,out var plan)&&HasActivePlan(victim.Id))StopPlan(victim,plan,"Died before completing this promise.");
        _failedWorkRoutes.Remove(victim.Id);_blockedWork.Remove(victim.Id);
        CancelHallProvision(victim.Id,"I died before finishing the food delivery.");
        victim.IsDead=true;victim.Health=0;victim.DeathCause=cause;victim.Bleeding=0;victim.Action="dead";victim.SpeechUntil=Time;
        victim.Held=false;victim.Velocity=Vector2.Zero;victim.Route.Clear();victim.PendingRequest=null;victim.Revision++;
        victim.ConversationPartnerId=null;victim.FaceTarget=null;victim.DeathResponse=null;victim.LastIntent=cause=="crushed"?"Crushed beneath a falling stone.":"Died from stab wounds and bleeding.";
        victim.WorkProgress=0;victim.ActiveTreeId=null;ReleaseSettlementGoal(victim,false);ReleaseHome(victim);
        foreach(var building in Buildings){building.WorkerIds.Remove(victim.Id);if(building.ResidentId==victim.Id)building.ResidentId=null;}
        BloodMarks.Add(new(victim.Position,cause,Time));if(BloodMarks.Count>256)BloodMarks.RemoveAt(0);
        string description=victim.Name+(cause=="crushed"?" was crushed by a falling stone.":" died with stab wounds and bleeding.");
        var eventId=PublishEvent("death",victim.Position,victim.Id,.9f,description);
        foreach(var witness in witnesses)Notice(witness,"event:"+eventId,eventId,"death",victim.Id,victim.Position,.9f,description);
        SaveRevision++;
    }

    public bool DesignateTree(Guid id)
    {
        if(!Props.Any(p=>p.Id==id && p.Kind=="tree"))return false;
        if(!DesignatedTrees.Add(id))DesignatedTrees.Remove(id);
        SaveRevision++;return true;
    }

    public bool CanPlaceBuilding(string kind,Vector2 requested)
    {
        if(!BuildingKinds.Contains(kind) || !float.IsFinite(requested.X) || !float.IsFinite(requested.Y))return false;
        Plot anchor=PlotTerrain.At(requested);int cost=BuildingTimberCost(kind);
        var plots=Enumerable.Range(0,3).SelectMany(x=>Enumerable.Range(0,3).Select(y=>new Plot(anchor.X+x,anchor.Y+y))).ToHashSet();
        return !plots.Any(p=>!CanWalk(p.Center)) && !Buildings.Any(b=>BuildingPlots(b).Overlaps(plots)) && !SiteOverlaps(plots) && !Props.Any(p=>p.Kind=="rock" && plots.Contains(PlotTerrain.At(p.Position)));
    }
    public BuildingState? PlaceBuilding(string kind,Vector2 requested)
    {
        if(!CanPlaceBuilding(kind,requested))return null;
        Plot anchor=PlotTerrain.At(requested);int cost=BuildingTimberCost(kind);
        var plots=Enumerable.Range(0,3).SelectMany(x=>Enumerable.Range(0,3).Select(y=>new Plot(anchor.X+x,anchor.Y+y))).ToHashSet();
        foreach(var removed in Props.Where(p=>plots.Contains(PlotTerrain.At(p.Position))).ToArray()){ReleaseHarvestClaims(removed.Id);Props.Remove(removed);DesignatedTrees.Remove(removed.Id);}
        var building=new BuildingState(Guid.NewGuid(),kind,anchor.Center);Buildings.Add(building);PublishEvent("construction",building.Position,building.Id,.25f,"The observer placed a "+kind+".",Guid.Empty);SaveRevision++;return building;
    }

    private static HashSet<Plot> BuildingPlots(BuildingState building)
    {
        var anchor=PlotTerrain.At(building.Position);
        return Enumerable.Range(0,building.WidthPlots).SelectMany(x=>Enumerable.Range(0,building.HeightPlots).Select(y=>new Plot(anchor.X+x,anchor.Y+y))).ToHashSet();
    }

    public bool AssignHouse(Guid buildingId,Guid creatureId)
    {
        var home=Buildings.Find(b=>b.Id==buildingId && b.Kind is "house" or "town_hall");var f=Creatures.Find(c=>c.Id==creatureId && !c.IsDead);
        if(home==null || f==null)return false;
        if(home.Kind=="town_hall")
        {
            if(home.SleepingSlots.Contains(f.Id))return true;
            int slot=Array.IndexOf(home.SleepingSlots,null);if(slot<0)return false;
            ReleaseHome(f);home.SleepingSlots[slot]=f.Id;f.HomeId=home.Id;TraceSettlement("bed_assigned",f.Id,home.Id,"bed",1);SaveRevision++;return true;
        }
        ReleaseHome(f);
        if(home.ResidentId is {} previous && Creatures.Find(c=>c.Id==previous) is {} oldResident)oldResident.HomeId=null;
        home.ResidentId=f.Id;f.HomeId=home.Id;SaveRevision++;return true;
    }

    public bool AssignWorker(Guid buildingId,Guid creatureId,string role)
    {
        var building=Buildings.Find(b=>b.Id==buildingId && b.Kind is "workshop" or "restaurant");var f=Creatures.Find(c=>c.Id==creatureId && !c.IsDead && !c.Held);
        if(building==null || f==null || HasCommittedPhysicalGoal(f.Id)||_friendVisits.ContainsKey(f.Id)||f.DeathResponse!=null|| !building.WorkerIds.Contains(f.Id)&&building.WorkerIds.Count>=(building.Kind=="workshop"?2:3))return false;
        role=role.ToLowerInvariant();
        if(building.Kind=="workshop") {if(role is not ("craft" or "crafter" or "worker"))return false;role="craft";}
        else {if(role=="fisher_cook" || role=="worker")role="both";if(role is not ("fisher" or "cook" or "both"))return false;}
        _failedWorkRoutes.Remove(f.Id);_blockedWork.Remove(f.Id);
        EndConversationFor(f.Id,"ended because I started work");ReleaseSettlementGoal(f,false);
        foreach(var old in Buildings)old.WorkerIds.Remove(f.Id);
        building.WorkerIds.Add(f.Id);f.WorkplaceId=building.Id;f.WorkRole=role;f.WorkProgress=0;f.PendingRequest=null;f.Revision++;f.Route.Clear();
        TryStartWork(f);SaveRevision++;return true;
    }

    public bool SetWorkshopRecipe(Guid buildingId,string recipe)
    {
        var building=Buildings.Find(b=>b.Id==buildingId && b.Kind=="workshop");
        if(building==null || !WorkshopRecipes.Contains(recipe))return false;
        building.Recipe=recipe;building.Progress=0;
        foreach(var f in Creatures.Where(f=>f.WorkplaceId==buildingId))f.WorkProgress=0;
        SaveRevision++;return true;
    }

    private bool WorkAvailable(Frong f)=>!f.IsDead && (f.WorkplaceId!=null || DesignatedTrees.Any(id=>Props.Any(p=>p.Id==id)&&!TreeClaimed(id,f.Id)) || Buildings.Any(b=>(b.Kind is "workshop" or "restaurant") && b.WorkerIds.Count<(b.Kind=="workshop"?2:3)&&CanSee(f,b.Center)));
    private static bool IsWorkingAction(string action)=>action is "cut_tree" or "craft" or "work" or "fish" or "cook" or "go_home" or "settle" or "provision";
    private bool TryStartHarvest(Frong f)
    {
        var claimed=Creatures.Where(c=>c.Id!=f.Id && !c.IsDead).Select(c=>c.ActiveTreeId).Concat(_settlementGoals.Values.Where(g=>g.ActorId!=f.Id).Select(g=>g.TreeId)).ToHashSet();
        var tree=Props.Where(p=>p.Kind=="tree" && DesignatedTrees.Contains(p.Id) && !claimed.Contains(p.Id)).OrderBy(p=>Vector2.DistanceSquared(p.Position,f.Position)).FirstOrDefault();
        if(tree==null)return false;
        f.ActiveTreeId=tree.Id;f.Action="cut_tree";f.Target=tree.Position;f.Route.Clear();f.WorkProgress=0;
        if(f.Tool!="axe" && (f.PersonalInventory.Count("axe")>0||TakeSharedItem(f.Id,"axe")))EquipTool(f.Id,"axe");
        string hint="The observer designated a tree for timber at plot "+PlotTerrain.At(tree.Position).X+","+PlotTerrain.At(tree.Position).Y+".";
        if(!f.Memories.Any(m=>m.OtherId==Guid.Empty&&m.Text==hint)){f.Memories.Add(new(Time,Guid.Empty,hint));TrimMemories(f);}
        f.LastIntent="Following the observer's tree designation for timber.";return true;
    }
    private bool TryStartWork(Frong f)
    {
        if(f.IsDead || f.Held || HasCommittedPhysicalGoal(f.Id)||_friendVisits.ContainsKey(f.Id)||f.DeathResponse!=null||f.ConversationPartnerId!=null || (IsNight && f.HomeId!=null))return false;
        var assigned=Buildings.Find(b=>b.Id==f.WorkplaceId);
        if(assigned==null)
        {
            if(TryStartHarvest(f))return true;
            var vacancy=Buildings.Where(b=>(b.Kind is "workshop" or "restaurant") && b.WorkerIds.Count<(b.Kind=="workshop"?2:3)&&CanSee(f,b.Center)).OrderBy(b=>Vector2.DistanceSquared(b.Position,f.Position)).FirstOrDefault();
            if(vacancy==null)return false;
            vacancy.WorkerIds.Add(f.Id);f.WorkplaceId=vacancy.Id;f.WorkRole=vacancy.Kind=="workshop"?"craft":"both";assigned=vacancy;SaveRevision++;
        }
        f.WorkProgress=0;f.Route.Clear();f.ActiveTreeId=null;
        if(assigned.Kind=="workshop")f.Action="craft";
        else f.Action=f.WorkRole=="cook" || (f.WorkRole=="both" && assigned.Stock.GetValueOrDefault("raw_fish")>0)?"cook":"fish";
        f.Target=assigned.Center;f.LastIntent=f.Action=="craft"?"Working at the workshop.":f.Action=="cook"?"Cooking a meal at the restaurant.":"Fishing for the restaurant.";
        return true;
    }

    private bool StepWork(Frong f,float dt)
    {
        if(f.Action=="go_home")
        {
            var home=Buildings.Find(b=>b.Id==f.HomeId);
            if(home==null){Finish(f);return true;}
            if(MoveWork(f,HomeBed(f,home),dt)){f.Action="sleep";f.Velocity=Vector2.Zero;f.Route.Clear();f.LastIntent="Sleeping in my own home.";}
            return true;
        }
        if(!IsWorkingAction(f.Action))
        {
            if(f.WorkplaceId!=null&&f.Action=="wait" && f.PendingRequest==null && f.Hunger<60 && f.Energy>30 && Time>=f.NextDecision && !(IsNight && f.HomeId!=null))TryStartWork(f);
            else return false;
            if(!IsWorkingAction(f.Action))return false;
        }
        if((IsNight && f.HomeId!=null) || f.Energy<15 || f.Hunger>70)
        {
            f.WorkProgress=0;f.ActiveTreeId=null;f.Route.Clear();
            if(IsNight && f.HomeId!=null)StartHomeRest(f);else{Finish(f);f.NextDecision=Time+.5;}
            return true;
        }
        if(f.Action=="cut_tree")
        {
            var tree=Props.Find(p=>p.Id==f.ActiveTreeId && DesignatedTrees.Contains(p.Id)&&!TreeClaimed(p.Id,f.Id));
            if(tree==null){f.ActiveTreeId=null;Finish(f);return true;}
            if(!MoveWork(f,tree.Position,dt))return true;
            f.FaceTarget=tree.Position;f.WorkProgress+=dt;f.Energy=Math.Max(0,f.Energy-dt*.35f);
            if(f.WorkProgress>=(f.Tool=="axe"?7:14))
            {
                Props.Remove(tree);DesignatedTrees.Remove(tree.Id);foreach(var memory in _knownTimber.Values)memory.RemoveAll(t=>t.TreeId==tree.Id);int produced=f.Tool=="axe"?10:6;_harvestedTimber+=produced;int carried=f.PersonalInventory.TryAdd("timber",2)?2:0;Inventory["timber"]=Inventory.GetValueOrDefault("timber")+produced-carried;
                f.LastIntent="Gathered timber from the tree.";f.ActiveTreeId=null;f.WorkProgress=0;SaveRevision++;Finish(f);
                PublishEvent("work_completed",f.Position,f.Id,.2f,f.Name+" gathered timber from a tree.",f.Id);
            }
            return true;
        }
        var workplace=Buildings.Find(b=>b.Id==f.WorkplaceId && b.WorkerIds.Contains(f.Id));
        if(workplace==null){f.WorkplaceId=null;f.WorkRole="";Finish(f);return true;}
        if(f.Action=="fish")
        {
            if(f.Tool!="fishing_rod")
            {
                if(f.PersonalInventory.Count("fishing_rod")==0&&!TakeSharedItem(f.Id,"fishing_rod")){return BlockWork(f,"I need an available fishing rod and a free inventory slot.");}
                EquipTool(f.Id,"fishing_rod");
            }
            var shore=NearestShore(f);
            if(shore==null)return BlockWork(f,"I cannot find a reachable fishing shore.");
            if(!MoveWork(f,shore.Value,dt))return true;
            f.FaceTarget=WaterDirection(shore.Value);f.WorkProgress+=dt;
            if(f.WorkProgress>=6)
            {
                CreditBuildingStock(workplace,"raw_fish",1);FoodProducedForDiagnostics++;
                f.WorkProgress=0;SaveRevision++;
                PublishEvent("work_completed",f.Position,f.Id,.2f,f.Name+" caught a fish.",f.Id);
                if(f.WorkRole=="both"){f.Action="cook";f.Route.Clear();}
            }
            return true;
        }
        if(!MoveWork(f,workplace.Center,dt))return true;
        f.FaceTarget=workplace.Position;
        if(f.Action=="cook")
        {
            if(workplace.Stock.GetValueOrDefault("raw_fish")<=0 || Inventory.GetValueOrDefault("raw_fish")<=0)
            {
                f.WorkProgress=0;f.LastIntent="Waiting for fish to cook.";
                if(f.WorkRole=="both"){f.Action="fish";f.Route.Clear();}
                return true;
            }
            if(Foods.Count(food=>food.Portions>0)>=200){f.LastIntent="The serving tables are full. Waiting for diners.";return true;}
            f.WorkProgress+=dt;workplace.Progress=f.WorkProgress/5;
            if(f.WorkProgress>=5)
            {
                if(!DebitBuildingStock(workplace,"raw_fish",1)){f.WorkProgress=0;return true;}
                var meal=new Food(Foods.Count,FindLand(workplace.Center+new Vector2(0,30)),"cooked_fish"){Portions=1};Foods.Add(meal);
                PublishEvent("work_completed",f.Position,f.Id,.2f,f.Name+" cooked a fish meal at the restaurant.",f.Id);
                workplace.Stock["meals_served"]=workplace.Stock.GetValueOrDefault("meals_served")+1;
                f.WorkProgress=0;workplace.Progress=0;SaveRevision++;
                if(f.WorkRole=="both"){f.Action="fish";f.Route.Clear();}
            }
            return true;
        }
        if(f.Action is "craft" or "work")
        {
            var cost=RecipeCost(workplace.Recipe);
            if(cost.Any(kv=>SharedAvailableAt(f.Position,kv.Key)<kv.Value))
            {f.WorkProgress=0;if(TryStartHarvest(f)){_blockedWork.Remove(f.Id);return true;}return BlockWork(f,"The workshop needs more materials.");}
            _blockedWork.Remove(f.Id);f.WorkProgress+=dt;workplace.Progress=f.WorkProgress/8;
            if(f.WorkProgress>=8)
            {
                foreach(var item in cost)DebitSharedAt(f.Position,item.Key,item.Value);_workshopTimber+=cost.GetValueOrDefault("timber");
                CreditBuildingStock(workplace,workplace.Recipe,1);
                PublishEvent("work_completed",f.Position,f.Id,.2f,f.Name+" made a "+workplace.Recipe+" at the workshop.",f.Id);
                f.WorkProgress=0;workplace.Progress=0;SaveRevision++;
            }
            return true;
        }
        return true;
    }

    private void StartHomeRest(Frong f)
    {f.Action="go_home";f.WorkProgress=0;f.ActiveTreeId=null;f.Route.Clear();f.LastIntent="Going home for the night.";}

    private bool BlockWork(Frong f,string reason)
    {
        f.LastIntent=reason;
        if(!_blockedWork.TryGetValue(f.Id,out var waiting)||waiting.Reason!=reason)_blockedWork[f.Id]=(reason,Time+3);
        else if(Time>=waiting.Until)ReleaseBlockedWork(f,reason);
        return true;
    }
    private void ReleaseBlockedWork(Frong f,string reason)
    {
        _blockedWork.Remove(f.Id);f.WorkProgress=0;f.ActiveTreeId=null;Finish(f);f.NextDecision=Time+5;f.LastIntent=reason+" I will reconsider what to do.";
    }
    private bool MoveWork(Frong f,Vector2 target,float dt)
    {
        var result=MoveForTask(f,target,dt);
        if(result==WorkMoveResult.Blocked&&_failedWorkRoutes.TryGetValue(f.Id,out var failed)&&failed.Attempts>=3)ReleaseBlockedWork(f,"I could not find a route for this work.");
        return result==WorkMoveResult.Arrived;
    }
    private bool MoveTo(Frong f,Vector2 target,float dt)=>MoveForTask(f,target,dt)==WorkMoveResult.Arrived;
    internal WorkMoveResult MoveForTask(Frong f,Vector2 target,float dt)
    {
        if(Vector2.DistanceSquared(f.Position,target)<6*6){f.Velocity=Vector2.Zero;f.Route.Clear();_failedWorkRoutes.Remove(f.Id);return WorkMoveResult.Arrived;}
        bool sameFailure=_failedWorkRoutes.TryGetValue(f.Id,out var failed)&&failed.Terrain==Terrain.Revision&&Vector2.DistanceSquared(failed.Start,f.Position)<=1&&Vector2.DistanceSquared(failed.Target,target)<=1;
        if(sameFailure&&Time<failed.RetryAt)return WorkMoveResult.Blocked;
        if(Vector2.DistanceSquared(f.Target,target)>1||f.Route.Count==0)
        {
            f.Target=target;f.Route.Clear();WorkRouteSearches++;f.Route.AddRange(Navigation.Route(this,f.Position,target));
            if(f.Route.Count==0){_failedWorkRoutes[f.Id]=(f.Position,target,Terrain.Revision,Time+2,sameFailure?failed.Attempts+1:1);f.Velocity=Vector2.Zero;return WorkMoveResult.Blocked;}
            _failedWorkRoutes.Remove(f.Id);
        }
        while(f.Route.Count>0&&Vector2.DistanceSquared(f.Position,f.Route[0])<2*2)f.Route.RemoveAt(0);
        if(f.Route.Count==0)return WorkMoveResult.Moving;
        AdvanceMotion(f,f.Route[0],dt);return WorkMoveResult.Moving;
    }
    private Vector2? NearestShore(Frong observer)
    {
        if(_shorePlotCount!=Terrain.Plots.Count)
        {
            _shorePlotCount=Terrain.Plots.Count;
            _shore=Terrain.Plots.Select(p=>p.Center).Where(p=>CanWalk(p) && new[]{new Vector2(20,0),new(0,20),new(-20,0),new(0,-20)}.Any(d=>Terrain.IsWater(p+d))).ToArray();
        }
        Vector2? best=null;float bestDistance=float.PositiveInfinity;
        foreach(var memory in observer.EventJournal)
            if(memory.Direct&&memory.Type=="shore")
            {
                var point=new Vector2(memory.X,memory.Y);float distance=Vector2.DistanceSquared(point,observer.Position);
                if(distance<bestDistance&&CanWalk(point)){best=point;bestDistance=distance;}
            }
        foreach(var point in _shore)
        {
            float distance=Vector2.DistanceSquared(point,observer.Position);
            if(distance>=bestDistance||distance>VisionRadius*VisionRadius||!CanSee(observer,point))continue;
            best=point;bestDistance=distance;
        }
        if(best is {} visible&&CanSee(observer,visible))
        {
            var plot=PlotTerrain.At(visible);Notice(observer,"shore:"+plot.X+","+plot.Y,Guid.Empty,"shore",null,visible,.05f,"I saw a fishing shore nearby.");
        }
        return best;
    }
    private Vector2 WaterDirection(Vector2 shore)=>new[]{new Vector2(20,0),new(0,20),new(-20,0),new(0,-20)}.Where(d=>Terrain.IsWater(shore+d)).Select(d=>shore+d).FirstOrDefault(shore);

    private static void TrimMemories(Frong f){while(f.Memories.Count>32)f.Memories.RemoveAt(0);}

    public GameplaySnapshot CaptureGameplay()=>new(1,
        Creatures.Select(f=>new FrongGameplaySave(f.Id,f.IsDead,f.DeathCause,f.Bleeding,f.ConversationPartnerId,f.FaceTarget?.X,f.FaceTarget?.Y,f.HomeId,f.WorkplaceId,f.WorkRole,f.Tool,f.WorkProgress,f.ActiveTreeId)).ToList(),
        Buildings.Select(b=>new BuildingGameplaySave(b.Id,b.Kind,b.Position.X,b.Position.Y,b.ResidentId,b.WorkerIds.ToList(),new(b.Stock),b.Recipe,b.Progress,b.SettlementId,b.ConsumedTimber,b.SleepingSlots.ToArray())).ToList(),new(Inventory),DesignatedTrees.ToList(),
        BloodMarks.Select(b=>new BloodGameplaySave(b.Position.X,b.Position.Y,b.Cause,b.Time)).ToList(),
        Conversations.Select(CaptureConversation).ToList(),SaveRevision,CaptureSocialMemories(),WaitingConversations.ToList(),CaptureSelfReviews(),_friendVisits.Values.Where(v=>Creatures.Any(f=>f.Id==v.ActorId&&!f.IsDead)).ToList(),_plans.Values.ToList(),_reflections.Values.ToList());

    public void RestoreGameplay(GameplaySnapshot snapshot)
    {
        if(snapshot==null || snapshot.Version!=1 || snapshot.Buildings==null || snapshot.Frongs==null || snapshot.BloodMarks==null || snapshot.Conversations==null || snapshot.Inventory==null || snapshot.DesignatedTrees==null || snapshot.Buildings.Count>1000 || snapshot.Frongs.Count>10000 || snapshot.BloodMarks.Count>256 || snapshot.Conversations.Count>500 || snapshot.SaveRevision<0 || snapshot.Inventory.Any(kv=>kv.Value<0 || kv.Value>1000000))throw new InvalidDataException("Invalid gameplay snapshot.");
        Inventory.Clear();foreach(var item in snapshot.Inventory)Inventory[item.Key]=item.Value;
        Buildings.Clear();
        foreach(var b in snapshot.Buildings)
        {
            if(b==null || b.WorkerIds==null || b.Stock==null || (!BuildingKinds.Contains(b.Kind)&&b.Kind!="town_hall") || !CanWalk(new(b.X,b.Y)) || !float.IsFinite(b.Progress))throw new InvalidDataException("Invalid building snapshot.");
            var building=new BuildingState(b.Id,b.Kind,new(b.X,b.Y)){ResidentId=b.ResidentId,Recipe=WorkshopRecipes.Contains(b.Recipe)?b.Recipe:"axe",Progress=b.Progress,SettlementId=b.SettlementId,ConsumedTimber=b.ConsumedTimber};
            if(b.ConsumedTimber<0||b.SettlementId==null&&b.ConsumedTimber!=0||b.Kind=="town_hall"&&(b.SettlementId!=b.Id||b.ResidentId!=null||b.WorkerIds.Count!=0||b.SleepingSlots?.Length!=3||b.Stock.Any(kv=>!ItemCatalog.IsFood(kv.Key)||kv.Value>1000))||b.Kind!="town_hall"&&b.SleepingSlots is {Length:>0})throw new InvalidDataException("Invalid building settlement fields.");
            if(b.SleepingSlots!=null)b.SleepingSlots.CopyTo(building.SleepingSlots,0);
            building.WorkerIds.AddRange(b.WorkerIds.Where(id=>Creatures.Any(f=>f.Id==id)));foreach(var stock in b.Stock){if(stock.Value<0)throw new InvalidDataException("Invalid stock.");building.Stock[stock.Key]=stock.Value;}Buildings.Add(building);
        }
        DesignatedTrees.Clear();foreach(var id in snapshot.DesignatedTrees)if(Props.Any(p=>p.Id==id && p.Kind=="tree"))DesignatedTrees.Add(id);
        ReconcileSharedAllocations();
        foreach(var extra in snapshot.Frongs)
        {
            if(extra==null)throw new InvalidDataException("Invalid creature gameplay state.");
            var f=Creatures.Find(c=>c.Id==extra.Id);if(f==null)continue;
            if(!float.IsFinite(extra.Bleeding) || extra.Bleeding is <0 or >12 || !float.IsFinite(extra.WorkProgress) || extra.WorkProgress<0 || (extra.IsDead && extra.DeathCause is not ("crushed" or "stabbed")))throw new InvalidDataException("Invalid creature gameplay state.");
            f.IsDead=extra.IsDead;f.DeathCause=extra.DeathCause;f.Bleeding=extra.Bleeding;f.ConversationPartnerId=extra.ConversationPartnerId;
            f.FaceTarget=extra.FaceX.HasValue && extra.FaceY.HasValue && float.IsFinite(extra.FaceX.Value) && float.IsFinite(extra.FaceY.Value)?new(extra.FaceX.Value,extra.FaceY.Value):null;
            f.HomeId=Buildings.Any(b=>b.Id==extra.HomeId && (b.Kind is "house" or "town_hall"))?extra.HomeId:null;f.WorkplaceId=Buildings.Any(b=>b.Id==extra.WorkplaceId)?extra.WorkplaceId:null;
            f.WorkRole=extra.WorkRole;f.Tool=extra.Tool;f.WorkProgress=extra.WorkProgress;f.ActiveTreeId=Props.Any(p=>p.Id==extra.ActiveTreeId)?extra.ActiveTreeId:null;
            if(f.IsDead){f.Health=0;f.Action="dead";f.Velocity=Vector2.Zero;f.Held=false;f.Route.Clear();f.PendingRequest=null;}
        }
        var hallOccupants=new HashSet<Guid>();
        foreach(var b in Buildings.Where(b=>b.Kind=="town_hall"))foreach(var id in b.SleepingSlots.OfType<Guid>())
            if(!hallOccupants.Add(id)||!Creatures.Any(f=>f.Id==id&&!f.IsDead&&f.HomeId==b.Id)||Buildings.Any(other=>other.ResidentId==id))throw new InvalidDataException("Invalid hall sleeping assignment.");
        if(Creatures.Any(f=>Buildings.Any(b=>b.Kind=="town_hall"&&b.Id==f.HomeId&&!b.SleepingSlots.Contains(f.Id))))throw new InvalidDataException("Unassigned hall resident.");
        BloodMarks.Clear();foreach(var b in snapshot.BloodMarks)if(b!=null && float.IsFinite(b.X) && float.IsFinite(b.Y) && double.IsFinite(b.Time))BloodMarks.Add(new(new(b.X,b.Y),b.Cause,b.Time));
        RestoreConversations(snapshot.Conversations);
        RestoreSocialMemories(snapshot.SocialMemories);RestoreConversationAdmission(snapshot.WaitingConversations);
        RestoreSelfReviews(snapshot.SelfReviews);RestoreFriendVisits(snapshot.FriendVisits);RestorePersonalPlans(snapshot.PersonalPlans,snapshot.ConversationReflections);
        SaveRevision=snapshot.SaveRevision;
    }
}
