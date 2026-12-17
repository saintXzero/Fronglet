using System.Numerics;

namespace Fronglet.Simulation;

// An observation, not a reservation or an inventory promise. A served meal later
// becomes an ordinary finite Food identity through the existing restaurant transaction.
public sealed record KitchenWorkOpportunity(Guid WorkplaceId,int FreePlaces,int VisibleRawFish,
    bool NeedsCatch,bool CollectKitchenRod,int TravelPlots,string Reason);

public sealed partial class SimulationWorld
{
    public const string AutonomousKitchenAction="single_kitchen_shift";
    private const string KitchenShiftRole="one_meal_shift";
    public bool AutonomousWorkCandidateEnabled {get;set;}

    private bool CanConsiderKitchen(Frong f) => AutonomousWorkCandidateEnabled && f.LifeStage=="adult"
        && !f.IsDead && !f.Held && f.Health>25 && f.Bleeding<=0 && f.DeathResponse==null
        && f.Hunger<65 && f.Energy>30 && !(IsNight&&f.HomeId!=null)
        && f.WorkplaceId==null && f.ConversationPartnerId==null && !IsWorkingAction(f.Action)
        && f.Action is not ("eat" or "sleep" or "meditate" or "plan" or "converse")
        && !HasCommittedPhysicalGoal(f.Id) && !_friendVisits.ContainsKey(f.Id);

    // Check stock only when the actor can see the kitchen and is close enough
    // to inspect its store. Unallocated global supplies and other actors' packs
    // are not evidence of ingredients or of a spare fishing rod.
    private KitchenWorkOpportunity? ObserveKitchen(Frong f,BuildingState b)
    {
        if(b.Kind!="restaurant" || b.WorkerIds.Count>=3 || b.WorkerIds.Contains(f.Id)
            || Vector2.DistanceSquared(f.Position,b.Center)>50*50 || !CanSee(f,b.Center)
            || !Reachable(f.Position,b.Center))return null;
        var counter=FindLand(b.Center+new Vector2(0,30));
        if(!CanSee(f,counter) || Foods.Any(food=>food.Kind=="cooked_fish" && food.Portions>0
                && Vector2.DistanceSquared(food.Position,counter)<=24*24 && CanSee(f,food.Position)))return null;
        var raw=b.Stock.GetValueOrDefault("raw_fish"); // observed locally; aggregate is not an announcement to Frongs
        int distance=(int)Math.Ceiling(Vector2.Distance(f.Position,b.Center)/20);
        if(raw>0)return new(b.Id,3-b.WorkerIds.Count,raw,false,false,distance,"a raw fish is here and no served fish is in sight; cook one meal");
        bool collect=f.PersonalInventory.Count("fishing_rod")==0;
        if(collect&&(b.Stock.GetValueOrDefault("fishing_rod")<1||!f.PersonalInventory.CanAdd("fishing_rod",1)))return null;
        if(ObservedKitchenShore(f) is not {} shore
           || !IsRealShore(shore) || !Reachable(f.Position,shore) || !Reachable(shore,b.Center))return null;
        distance=(int)Math.Ceiling((Vector2.Distance(f.Position,shore)+Vector2.Distance(shore,b.Center))/20);
        return new(b.Id,3-b.WorkerIds.Count,0,true,collect,distance,
            (collect?"take a rod from this kitchen into my pack":"use my rod")+"; catch a fish at a known shore and cook one; no served fish in sight");
    }

    // Reviewing a possible job is not the physical act of visiting or observing a new
    // shore. Unlike the execution helper, this query must never journal, publish or advance RNG.
    private Vector2? ObservedKitchenShore(Frong f)
    {
        Vector2? best=null;float nearest=float.PositiveInfinity;
        void Consider(Vector2 at)
        {
            float d=Vector2.DistanceSquared(f.Position,at);
            if(d<nearest&&IsRealShore(at)){best=at;nearest=d;}
        }
        foreach(var memory in f.EventJournal)
            if(memory.Direct&&memory.Type=="shore")Consider(new(memory.X,memory.Y));
        var origin=PlotTerrain.At(f.Position);int span=(int)Math.Ceiling(VisionRadius/PlotTerrain.Size);
        for(int x=-span;x<=span;x++)for(int y=-span;y<=span;y++)
        {
            var p=new Plot(origin.X+x,origin.Y+y).Center;
            float d=Vector2.DistanceSquared(p,f.Position);
            if(d<nearest && d<=VisionRadius*VisionRadius && IsRealShore(p) && CanSee(f,p)){best=p;nearest=d;}
        }
        return best;
    }

    private bool IsRealShore(Vector2 point)=>CanWalk(point) && (Terrain.IsWater(point+new Vector2(20,0))||
        Terrain.IsWater(point+new Vector2(-20,0))||Terrain.IsWater(point+new Vector2(0,20))||Terrain.IsWater(point+new Vector2(0,-20)));

    // At most one extra action. Resolve a tie by observed travel distance then stable ID.
    // Preserve all existing choices/indexes and ordinary care/work; do not score or auto-select the shift.
    public KitchenWorkOpportunity? InspectKitchenWork(Frong f)
    {
        if(!CanConsiderKitchen(f))return null;
        foreach(var b in Buildings.Where(b=>b.Kind=="restaurant" && Vector2.DistanceSquared(f.Position,b.Center)<=50*50)
                .OrderBy(b=>Vector2.DistanceSquared(f.Position,b.Center)).ThenBy(b=>b.Id).Take(4))
            if(ObserveKitchen(f,b) is {} k)return k;
        return null;
    }

    public IReadOnlyList<SettlementOffer> WithAutonomousWorkOffer(Frong f,IReadOnlyList<SettlementOffer> existing)
    {
        if(InspectKitchenWork(f) is not {} k)return existing;
        var offer=new SettlementOffer(AutonomousKitchenAction,k.WorkplaceId,0,0,
            $"One kitchen shift: {k.Reason}. {k.FreePlaces}/3 places free; travel about {k.TravelPlots} plots. Then leave.",
            FoodKind:KitchenPrerequisite(k),Quantity:1);
        return existing.Append(offer).ToArray();
    }

    private static string KitchenPrerequisite(KitchenWorkOpportunity k)=>k.CollectKitchenRod?"take_kitchen_rod":k.NeedsCatch?"fishing_rod":"raw_fish";

    internal bool TryAcceptAutonomousWork(Frong f,SettlementOffer offer)
    {
        // Revalidate the chosen job and concrete prerequisite. A stale cook offer cannot switch to fishing.
        if(offer.Action!=AutonomousKitchenAction || !CanConsiderKitchen(f) || offer.Quantity!=1
           || Buildings.Find(b=>b.Id==offer.TargetId) is not {} site || ObserveKitchen(f,site) is not {} current
           || KitchenPrerequisite(current)!=offer.FoodKind
           || (!current.NeedsCatch && Inventory.GetValueOrDefault("raw_fish")<1))return false;
        if(current.CollectKitchenRod&&!TakeStoredItem(f.Id,site.Id,"fishing_rod"))return false;
        site.WorkerIds.Add(f.Id);f.WorkplaceId=site.Id;f.WorkRole=KitchenShiftRole;
        f.Action=current.NeedsCatch?"fish":"cook";f.Target=site.Center;f.ActiveTreeId=null;f.WorkProgress=0;
        f.Route.Clear();_failedWorkRoutes.Remove(f.Id);_blockedWork.Remove(f.Id);
        f.LastIntent=current.NeedsCatch?"I chose to catch and cook one fish for this restaurant.":"I chose to cook one fish from this restaurant.";
        f.Revision++;SaveRevision++;return true;
    }

    internal void CheckAutonomousWorkInterruption(Frong f)
    {
        if(f.WorkRole!=KitchenShiftRole)return;
        if(!AutonomousWorkCandidateEnabled||f.IsDead||f.Held||f.Action is not ("fish" or "cook")||
           f.ConversationPartnerId!=null||f.DeathResponse!=null||f.Bleeding>0||HasCommittedPhysicalGoal(f.Id)||
           _friendVisits.ContainsKey(f.Id)||f.Hunger>=70||f.Energy<=20||IsNight&&f.HomeId!=null)
            InterruptAutonomousWork(f,"I stopped the kitchen shift; any fish already caught stays in the kitchen.");
    }

    // WorkRole is persisted already; no turn timer or duplicated inventory ledger.
    // A caller can cancel only the actor's current candidate shift, never a manual job.
    public bool CancelKitchenShift(Guid actor)
    {
        if(Creatures.Find(f=>f.Id==actor) is not {} f || f.WorkRole!=KitchenShiftRole)return false;
        InterruptAutonomousWork(f,"I left the kitchen shift.");return true;
    }

    internal void InterruptAutonomousWork(Frong f,string reason)
    {
        if(f.WorkRole!=KitchenShiftRole)return;
        var site=Buildings.Find(b=>b.Id==f.WorkplaceId);
        site?.WorkerIds.Remove(f.Id);f.WorkplaceId=null;f.WorkRole="";f.WorkProgress=0;
        _blockedWork.Remove(f.Id);_failedWorkRoutes.Remove(f.Id);
        if(!f.IsDead && f.Action is ("fish" or "cook")){Finish(f);f.LastIntent=reason;}
        SaveRevision++;
    }

    internal bool StepAutonomousWork(Frong f,float dt)
    {
        if(f.WorkRole!=KitchenShiftRole)return false;
        CheckAutonomousWorkInterruption(f);
        if(f.WorkRole!=KitchenShiftRole)return false;
        var b=Buildings.Find(x=>x.Id==f.WorkplaceId && x.Kind=="restaurant" && x.WorkerIds.Contains(f.Id));
        if(b==null || f.Action=="fish" && f.PersonalInventory.Count("fishing_rod")==0 ||
           f.Action=="cook" && (b.Stock.GetValueOrDefault("raw_fish")<1 || Inventory.GetValueOrDefault("raw_fish")<1)
           || Foods.Count(food=>food.Portions>0)>=200)
        {
            InterruptAutonomousWork(f,"I stopped: the kitchen, ingredient, rod, or serving space was no longer available.");return true;
        }

        string before=f.Action;
        int raw=b.Stock.GetValueOrDefault("raw_fish"),served=b.Stock.GetValueOrDefault("meals_served");
        // These are the game's original movement, tool check, work timer, finite stock
        // debit and serving transaction. This wrapper never credits food/items itself.
        StepWork(f,dt);
        if(before=="fish" && b.Stock.GetValueOrDefault("raw_fish")==raw+1)
        {
            f.Action="cook";f.Route.Clear();f.Target=b.Center;f.LastIntent="I caught one fish. Now I can cook it at this restaurant.";SaveRevision++;
        }
        else if(before=="cook" && b.Stock.GetValueOrDefault("meals_served")==served+1)
            InterruptAutonomousWork(f,"I served one cooked fish. My shift is finished.");
        else if(f.Action is not ("fish" or "cook"))
            InterruptAutonomousWork(f,"I stopped before finishing this shift.");
        return true;
    }
}
