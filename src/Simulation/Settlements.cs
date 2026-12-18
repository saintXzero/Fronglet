using System.Numerics;
using System.Text.Json.Serialization;

namespace Fronglet.Simulation;

// Model-visible offers carry engine-selected identities, never coordinates supplied by a model.
public sealed record SettlementOffer(string Action,Guid TargetId,int PlotX,int PlotY,string Label,int FoodId=-1,string FoodKind="",float FoodX=0,float FoodY=0,int Quantity=0,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] HallLocation? HallCheckLocation=null);
public sealed record ConstructionSite(Guid Id,Guid SettlementId,Guid FounderId,string Kind,int PlotX,int PlotY,int AccessX,int AccessY,
    int Delivered,float Work,string Status,double ChangedAt)
{
    public Vector2 Position=>new Plot(PlotX,PlotY).Center;
    public Vector2 Access=>new Plot(AccessX,AccessY).Center;
    public int Required=>SimulationWorld.BuildingTimberCost(Kind);
    public float RequiredWork=>Kind=="town_hall"?12:6;
}
public sealed record SettlementGoal(Guid ActorId,string Action,Guid TargetId,Guid? TreeId,float ChopProgress,double Expires,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] HallLocation? HallCheckLocation=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] DailyLifeCargo? Cargo=null);
public sealed record KnownTimber(Guid TreeId,float X,float Y);
public sealed record SettlementKnowledge(Guid ActorId,List<KnownTimber> Trees);
public sealed record SettlementSnapshot(int Version,List<ConstructionSite> Sites,List<SettlementGoal> Goals,List<SettlementKnowledge>? Knowledge=null,long HarvestedTimber=0,long WorkshopTimber=0,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] List<HallActorKnowledge>? HallKnowledge=null);
public sealed record SettlementEvent(double Time,string Kind,Guid? ActorId,Guid TargetId,string Resource,int Quantity);
public sealed record SettlementTotals(long Personal,long Shared,long Loose,long Escrow,long Buildings,long Harvested,long WorkshopConsumed)
{
    public long Accounted=>Personal+Shared+Loose+Escrow+Buildings;
}

public sealed partial class SimulationWorld
{
    private readonly List<ConstructionSite> _constructionSites=[];
    private readonly Dictionary<Guid,SettlementGoal> _settlementGoals=[];
    public IReadOnlyList<ConstructionSite> ConstructionSites=>_constructionSites.AsReadOnly();
    public IReadOnlyCollection<SettlementGoal> SettlementGoals=>_settlementGoals.Values;
    private const int SiteLimit=256, ActiveSiteLimit=8;
    private long _harvestedTimber,_workshopTimber;
    private readonly Queue<SettlementEvent> _settlementEvents=new();
    private readonly Dictionary<string,long> _settlementEventCounts=new();
    public IReadOnlyList<SettlementEvent> RecentSettlementEvents=>_settlementEvents.ToArray();
    public IReadOnlyDictionary<string,long> SettlementEventCounts=>new Dictionary<string,long>(_settlementEventCounts);
    private void TraceSettlement(string kind,Guid? actor,Guid target,string resource,int quantity)
    {
        _settlementEventCounts[kind]=_settlementEventCounts.GetValueOrDefault(kind)+1;
        if(_settlementEvents.Count>=256)_settlementEvents.Dequeue();var entry=new SettlementEvent(Time,kind,actor,target,resource,quantity);_settlementEvents.Enqueue(entry);
        var trace=HallOpportunityDiagnostics;if(trace!=null){trace.Record("settlement_event",entry);if(kind is "hall_meal" or "hall_food_deposited")trace.Physical(Time,actor,target,kind,resource,quantity);}
        if(kind=="hall_food_deposited")ObserveHallMealDeposit(actor,target,resource,quantity);
    }
    public SettlementTotals TimberTotals()=>new(Creatures.Sum(f=>(long)f.PersonalInventory.Count("timber")),Inventory.GetValueOrDefault("timber"),DroppedItems.Where(i=>i.Kind=="timber").Sum(i=>(long)i.Quantity),_constructionSites.Sum(s=>(long)s.Delivered),Buildings.Sum(b=>(long)b.ConsumedTimber),_harvestedTimber,_workshopTimber);
    private float HallSeparation=>Settings.SettlementSpacing;
    private float HouseRadius=>Settings.SettlementRadius;
    private readonly Dictionary<Guid,List<KnownTimber>> _knownTimber=[];
    private void ReleaseHarvestClaims(Guid treeId)
    {
        foreach(var f in Creatures.Where(f=>f.ActiveTreeId==treeId||_settlementGoals.GetValueOrDefault(f.Id)?.TreeId==treeId).ToArray())
        {
            if(f.ActiveTreeId==treeId){f.ActiveTreeId=null;f.WorkProgress=0;if(f.Action=="cut_tree")Finish(f);}
            ReleaseSettlementGoal(f);
        }
        foreach(var memory in _knownTimber.Values)memory.RemoveAll(t=>t.TreeId==treeId);
    }
    private static HashSet<Plot> SitePlots(int x,int y)=>Enumerable.Range(0,3).SelectMany(dx=>Enumerable.Range(0,3).Select(dy=>new Plot(x+dx,y+dy))).ToHashSet();
    private static bool Active(ConstructionSite site)=>site.Status=="active";
    private bool SiteOverlaps(HashSet<Plot> plots,Guid? ignore=null)=>_constructionSites.Any(s=>Active(s)&&s.Id!=ignore&&SitePlots(s.PlotX,s.PlotY).Overlaps(plots));
    private bool LegalSite(int x,int y,Guid? ignore=null)
    {
        var plots=SitePlots(x,y);
        return plots.All(p=>CanWalk(p.Center)&&Terrain.WaterMask(p)==0)&&!SiteOverlaps(plots,ignore)
            &&!Buildings.Any(b=>BuildingPlots(b).Overlaps(plots))&&!Props.Any(p=>plots.Contains(PlotTerrain.At(p.Position)));
    }
    private static bool At(Vector2 a,Vector2 b)=>Vector2.DistanceSquared(a,b)<36;
    private bool Reachable(Vector2 a,Vector2 b)=>At(a,b)&&CanWalk(b)||Navigation.Route(this,a,b).Count>0;
    private bool CanFound(Vector2 position)=>_constructionSites.Count<SiteLimit&&_constructionSites.Count(Active)<ActiveSiteLimit
        &&!Buildings.Any(b=>b.Kind=="town_hall"&&Vector2.DistanceSquared(b.Center,position)<HallSeparation*HallSeparation)
        &&!_constructionSites.Any(s=>s.Kind=="town_hall"&&(Active(s)||Time-s.ChangedAt<30)&&Vector2.DistanceSquared(s.Position,position)<HallSeparation*HallSeparation);
    private bool CanBuildHouse(BuildingState hall)=>hall.Kind=="town_hall"&&hall.SleepingSlots.All(id=>id!=null)
        &&_constructionSites.Count<SiteLimit&&_constructionSites.Count(Active)<ActiveSiteLimit
        &&!_constructionSites.Any(s=>s.SettlementId==hall.Id&&s.Kind=="house"&&(Active(s)||Time-s.ChangedAt<30))
        &&!Buildings.Any(b=>b.Kind=="house"&&b.SettlementId==hall.Id&&b.ResidentId==null);
    private static bool HealthyForConstruction(Frong f)=>!f.IsDead&&!f.Held&&f.Hunger<70&&f.Energy>20&&f.Bleeding<=0&&f.DeathResponse==null&&f.ConversationPartnerId==null&&f.LifeStage=="adult";
    private IEnumerable<WorldProp> NearbyHarvests(Frong f)
    {
        // Scan only when capturing an offer or selecting a new task, never per chopping tick.
        var claimed=Creatures.Where(c=>c.Id!=f.Id&&!c.IsDead).Select(c=>c.ActiveTreeId).ToHashSet();
        claimed.UnionWith(_settlementGoals.Values.Where(g=>g.ActorId!=f.Id).Select(g=>g.TreeId));
        if(!_knownTimber.TryGetValue(f.Id,out var known))_knownTimber.Add(f.Id,known=[]);
        var nearby=Props.Where(p=>p.Kind=="tree"&&Vector2.DistanceSquared(p.Position,f.Position)<=VisionRadius*VisionRadius).OrderBy(p=>Vector2.DistanceSquared(p.Position,f.Position)).ThenBy(p=>p.Id).Take(24).ToArray();
        foreach(var tree in nearby.Where(p=>CanSee(f,p.Position)))
        {
            if(known.Any(t=>t.TreeId==tree.Id&&t.X==tree.Position.X&&t.Y==tree.Position.Y))continue;
            known.RemoveAll(t=>t.TreeId==tree.Id);known.Add(new(tree.Id,tree.Position.X,tree.Position.Y));SaveRevision++;
            if(known.Count>16)known.RemoveAt(0);
        }
        return nearby.Where(p=>!claimed.Contains(p.Id)&&KnownTree(f,p)).Take(8);
    }
    private WorldProp? SelectHarvest(Frong f)=>NearbyHarvests(f).FirstOrDefault(p=>Reachable(f.Position,p.Position));
    private bool KnownTree(Frong f,WorldProp tree)=>Vector2.DistanceSquared(f.Position,tree.Position)<=VisionRadius*VisionRadius&&(CanSee(f,tree.Position)||(_knownTimber.TryGetValue(f.Id,out var known)&&known.Any(t=>t.TreeId==tree.Id&&Vector2.DistanceSquared(new(t.X,t.Y),tree.Position)<1))||f.Perceptions.Any(p=>p.Direct&&p.Type=="resource"&&p.SubjectId==tree.Id&&Vector2.DistanceSquared(new(p.X,p.Y),tree.Position)<1));
    private bool TreeClaimed(Guid tree,Guid actor)=>Creatures.Any(c=>c.Id!=actor&&!c.IsDead&&c.ActiveTreeId==tree)||_settlementGoals.Values.Any(g=>g.ActorId!=actor&&g.TreeId==tree);
    private bool HasTimberRoom(Frong f)=>f.PersonalInventory.CanAdd("timber",1);
    private (Plot Anchor,Plot Access)? FindSite(Frong f,BuildingState? hall)
    {
        var p=PlotTerrain.At(f.Position);
        var candidates=Enumerable.Range(-5,11).SelectMany(dx=>Enumerable.Range(-5,11).Select(dy=>new Plot(p.X+dx,p.Y+dy)))
            .OrderBy(t=>Vector2.DistanceSquared(t.Center,f.Position));
        foreach(var anchor in candidates)
        {
            var center=new Plot(anchor.X+1,anchor.Y+1).Center;
            if(!CanSee(f,center)||!LegalSite(anchor.X,anchor.Y))continue;
            if(hall==null&&!CanFound(anchor.Center)||hall!=null&&Vector2.DistanceSquared(center,hall.Center)>HouseRadius*HouseRadius)continue;
            // Access lies in the dry reserved footprint; buildings in the current engine are walkable.
            var access=new Plot(anchor.X+1,anchor.Y+2);
            if(Reachable(f.Position,access.Center))return(anchor,access);
        }
        return null;
    }
    public float SettlementUtility(Frong f,BuildingState hall)
    {
        // Only observed residents contribute to preference. Stable personality supplies a soft bias.
        float affinity=0;int own=0,other=0;
        foreach(var id in hall.SleepingSlots.OfType<Guid>())
        {
            var peer=Creatures.Find(c=>c.Id==id&&!c.IsDead&&CanSee(f,c.Position)&&Vector2.DistanceSquared(c.Position,hall.Center)<60*60);
            if(peer==null)continue;
            if(peer.Species==f.Species)own++;else other++;
            affinity=Math.Max(affinity,(f.Relationships.GetValueOrDefault(id,50)-50)/50f+(f.TradeTrust.GetValueOrDefault(id,50)-50)/100f);
        }
        float preference=(.8f-.7f*f.Personality.Curiosity)*(own-other)/3f;
        float danger=f.Perceptions.Where(p=>p.Direct&&p.Severity>=.5f&&Time-p.Time<90&&Vector2.DistanceSquared(new(p.X,p.Y),hall.Center)<80*80).Select(p=>p.Severity).DefaultIfEmpty().Max();
        return preference+affinity*2+hall.SleepingSlots.Count(id=>id==null)*.12f-danger*.8f
            +Math.Min(.4f,hall.Stock.Where(kv=>ItemCatalog.IsFood(kv.Key)).Sum(kv=>kv.Value)*.04f)-Vector2.Distance(f.Position,hall.Center)/VisionRadius*.5f;
    }
    private IReadOnlyList<SettlementOffer> EndHallOffer(HallOfferObservation? observation,IReadOnlyList<SettlementOffer> offers,string? blocked=null)
    {
        if(observation!=null){observation.BlockedBy=blocked;HallOpportunityDiagnostics!.EndOffer(observation,offers);}return offers;
    }
    private BuildingState[] ObservedRankedHalls(Frong f,HallOfferObservation observation)
    {
        // Same predicate, same short circuit and stable sort as the ordinary path.
        var halls=Buildings.Where(b=>
        {
            if(b.Kind!="town_hall")return false;
            var gate=observation.AddHall(b.Id);
            bool visible=CanSee(f,b.Center);if(gate!=null)gate.Visible=visible;if(!visible)return false;
            bool reachable=Reachable(f.Position,b.Center);if(gate!=null)gate.Reachable=reachable;return reachable;
        }).OrderByDescending(b=>SettlementUtility(f,b)).Take(3).ToArray();
        for(int i=0;i<halls.Length;i++)if(observation.Halls.Find(g=>g.HallId==halls[i].Id) is {} gate)gate.RetainedRank=i+1;
        return halls;
    }
    private static BuildingState? FirstObservedMeal(BuildingState[] halls,HallOfferObservation observation)=>halls.FirstOrDefault(b=>ObservedMealStock(b,observation));
    private static bool ObservedMealStock(BuildingState hall,HallOfferObservation observation)
    {
        bool stocked=hall.Stock.Any(kv=>ItemCatalog.IsFood(kv.Key)&&kv.Value>0);
        if(observation.Halls.Find(g=>g.HallId==hall.Id) is {} gate)gate.StockTest=stocked;return stocked;
    }
    public IReadOnlyList<SettlementOffer> GetSettlementOffers(Frong f)
    {
        var observation=HallOpportunityDiagnostics?.BeginOffer(Time,f);
        if(f.IsDead)return EndHallOffer(observation,[],"dead");
        if(f.Held)return EndHallOffer(observation,[],"held");
        if(f.ConversationPartnerId!=null)return EndHallOffer(observation,[],"conversation");
        if(f.DeathResponse!=null)return EndHallOffer(observation,[],"death_response");
        if(f.LifeStage!="adult")return EndHallOffer(observation,[],"not_adult");
        if(_settlementGoals.ContainsKey(f.Id))return EndHallOffer(observation,[],"settlement_goal");
        if(KnownHallAccessForEvaluation)ObserveHallLocations(f);
        var offers=new List<SettlementOffer>();
        var halls=observation==null?Buildings.Where(b=>b.Kind=="town_hall"&&CanSee(f,b.Center)&&Reachable(f.Position,b.Center)).OrderByDescending(b=>SettlementUtility(f,b)).Take(3).ToArray():ObservedRankedHalls(f,observation);
        bool hungry=f.Hunger>35;if(observation!=null)observation.Hungry=hungry;
        if(hungry&&(observation==null?halls.FirstOrDefault(b=>b.Stock.Any(kv=>ItemCatalog.IsFood(kv.Key)&&kv.Value>0)):FirstObservedMeal(halls,observation)) is {} meal)
            offers.Add(new("eat_hall",meal.Id,0,0,"Eat from the nearby hall's finite food store"));
        else if(hungry&&KnownHallCheckOffer(f,observation) is {} check)offers.Add(check);
        string? commitment=HasActivePlan(f.Id)?"personal_plan":HasActiveHallProvision(f.Id)?"hall_provision":_friendVisits.ContainsKey(f.Id)?"friend_visit":null;
        if(commitment!=null)
        {
            bool urgent=f.Hunger>=85;if(observation!=null){observation.Commitment=commitment;observation.Urgent=urgent;}
            return EndHallOffer(observation,urgent?offers:[],urgent?null:"commitment");
        }
        if(HallProvisionOffer(f,halls) is {} provisioning)offers.Add(provisioning);
        if(!HealthyForConstruction(f))return EndHallOffer(observation,offers);
        if(f.HomeId==null&&halls.FirstOrDefault(b=>b.SleepingSlots.Any(id=>id==null)) is {} home)
            offers.Add(new("join_hall",home.Id,0,0,"Seek a free bed in the nearby town hall"));
        if(f.HomeId==null&&Buildings.FirstOrDefault(b=>b.Kind=="house"&&b.SettlementId!=null&&b.ResidentId==null&&CanSee(f,b.Center)&&Reachable(f.Position,b.Center)) is {} house)
            offers.Add(new("join_house",house.Id,0,0,"Move into a vacant nearby house"));
        if(_constructionSites.Where(s=>Active(s)&&CanSee(f,s.Access)&&Reachable(f.Position,s.Access)&&_settlementGoals.Values.Count(g=>g.TargetId==s.Id)<3).OrderBy(s=>Vector2.DistanceSquared(s.Access,f.Position)).FirstOrDefault() is {} site)
            offers.Add(new("help_site",site.Id,site.PlotX,site.PlotY,$"Help build {site.Kind.Replace('_',' ')} ({site.Delivered}/{site.Required} timber delivered)"));
        var tree=HasTimberRoom(f)?SelectHarvest(f):null;
        if(tree!=null)offers.Add(new("gather_tree",tree.Id,0,0,"Gather timber from a known nearby tree"));
        bool materialSource=f.PersonalInventory.Count("timber")>0||tree!=null;
        if(materialSource&&f.HomeId==null&&halls.FirstOrDefault(CanBuildHouse) is {} anchor&&FindSite(f,anchor) is {} housing)
            offers.Add(new("found_house",anchor.Id,housing.Anchor.X,housing.Anchor.Y,"Build a house near the occupied town hall (8 timber)"));
        if(materialSource&&f.HomeId==null&&CanFound(f.Position)&&FindSite(f,null) is {} founding)
            offers.Add(new("found_hall",Guid.Empty,founding.Anchor.X,founding.Anchor.Y,"Found a communal town hall (20 timber, three beds)"));
        // Preserve every ordinary option and its index. The candidate may append one, never replace an alternative.
        if(DailyLifeCandidateEnabled && DailyLifeOffer(f) is {} parcel)
            return EndHallOffer(observation,offers.Take(5).Append(parcel).ToArray());
        return EndHallOffer(observation,offers.Take(5).ToArray());
    }
    internal bool AcceptSettlementOffer(Frong f,SettlementOffer offer)
    {
        if(offer.Action==AutonomousKitchenAction)return TryAcceptAutonomousWork(f,offer);
        if(f.IsDead||f.Held||f.ConversationPartnerId!=null||f.DeathResponse!=null||f.LifeStage!="adult"||_settlementGoals.ContainsKey(f.Id))return false;
        bool urgentMeal=IsHallMealAction(offer.Action)&&f.Hunger>=85;
        if((HasActivePlan(f.Id)||HasActiveHallProvision(f.Id)||_friendVisits.ContainsKey(f.Id))&&!urgentMeal)return false;
        if(offer.Action=="provision_hall")return StartHallProvision(f,offer);
        if(!IsHallMealAction(offer.Action)&&!HealthyForConstruction(f))return false;
        var hall=offer.Action=="check_hall"?null:Buildings.Find(b=>b.Id==offer.TargetId&&b.Kind=="town_hall");
        Guid target=offer.TargetId;Guid? treeId=null;
        switch(offer.Action)
        {
            case "found_hall":case "found_house":
                bool house=offer.Action=="found_house";
                if(f.HomeId!=null||f.PersonalInventory.Count("timber")==0&&SelectHarvest(f)==null||house&&(hall==null||!CanSee(f,hall.Center)||!CanBuildHouse(hall))||!house&&!CanFound(new Plot(offer.PlotX,offer.PlotY).Center))return false;
                var center=new Plot(offer.PlotX+1,offer.PlotY+1).Center;var access=new Plot(offer.PlotX+1,offer.PlotY+2);
                if(!CanSee(f,center)||!LegalSite(offer.PlotX,offer.PlotY)||!Reachable(f.Position,access.Center)||house&&Vector2.DistanceSquared(center,hall!.Center)>HouseRadius*HouseRadius)return false;
                target=Guid.NewGuid();_constructionSites.Add(new(target,house?hall!.Id:target,f.Id,house?"house":"town_hall",offer.PlotX,offer.PlotY,access.X,access.Y,0,0,"active",Time));TraceSettlement("site_reserved",f.Id,target,"timber",house?8:20);break;
            case "help_site":
                if(!_constructionSites.Any(s=>s.Id==target&&Active(s)&&CanSee(f,s.Access)&&Reachable(f.Position,s.Access))||_settlementGoals.Values.Count(g=>g.TargetId==target)>=3)return false;break;
            case "gather_tree":
                var tree=Props.Find(p=>p.Id==target&&p.Kind=="tree");
                if(tree==null||!KnownTree(f,tree)||!HasTimberRoom(f)||TreeClaimed(target,f.Id)||!Reachable(f.Position,tree.Position))return false;
                treeId=target;break;
            case ShareSpare:
                if(!DailyLifeCandidateEnabled || DailyLifeOffer(f)!=offer) return false;
                MarkHallCheck(f,target);
                TraceSettlement("daily_parcel_adopted",f.Id,target,offer.FoodKind,0); // no transfer at selection
                break;
            case "check_hall":
                if(!CanAcceptHallCheck(f,offer))return false;
                MarkHallCheck(f,target);break;
            case "join_hall":case "eat_hall":
                if(hall==null||!CanSee(f,hall.Center)||!Reachable(f.Position,hall.Center)||offer.Action=="join_hall"&&(f.HomeId!=null||hall.SleepingSlots.All(id=>id!=null))||offer.Action=="eat_hall"&&(f.Hunger<=35||!hall.Stock.Any(kv=>ItemCatalog.IsFood(kv.Key)&&kv.Value>0)))return false;break;
            case "join_house":
                if(f.HomeId!=null||!Buildings.Any(b=>b.Id==target&&b.Kind=="house"&&b.SettlementId!=null&&b.ResidentId==null&&CanSee(f,b.Center)&&Reachable(f.Position,b.Center)))return false;break;
            default:return false;
        }
        if(urgentMeal)
        {
            _friendVisits.Remove(f.Id);
            CancelHallProvision(f.Id,offer.Action=="check_hall"?"I stopped the delivery to check the hall for food. My carried food stays mine.":"I stopped the delivery to eat from the hall for my own urgent hunger. My carried food stays mine.");
            if(_plans.TryGetValue(f.Id,out var promise)&&promise.Status is "active" or "paused")StopPlan(f,promise,offer.Action=="check_hall"?"I needed to check the remembered hall for food.":"I needed the hall's food for my own urgent hunger.");
        }
        _settlementGoals.Add(f.Id,new(f.Id,offer.Action,target,treeId,0,Time+180,offer.Action is "check_hall" or ShareSpare?offer.HallCheckLocation:null,offer.Action==ShareSpare?new(offer.FoodKind,offer.Quantity):null));f.Action="settle";f.ActiveTreeId=null;f.WorkProgress=0;f.Route.Clear();f.LastIntent=offer.Label;f.Revision++;SaveRevision++;return true;
    }
    private void ReleaseSettlementGoal(Frong f,bool finish=true,bool parcelOutcomeRecorded=false)
    {
        if(!_settlementGoals.Remove(f.Id,out var goal))return;
        if(IsHallMealAction(goal.Action))HallOpportunityDiagnostics?.Physical(Time,f.Id,goal.TargetId,"goal_released");
        if(goal.Action is "check_hall" or ShareSpare)MarkHallCheck(f,goal.TargetId);
        if(goal.Action==ShareSpare&&!parcelOutcomeRecorded) TraceSettlement("daily_parcel_interrupted",f.Id,goal.TargetId,goal.Cargo!.Kind,0);
        if(finish&&f.Action=="settle")Finish(f);SaveRevision++;
    }
    public bool CancelConstruction(Guid siteId)
    {
        int index=_constructionSites.FindIndex(s=>s.Id==siteId&&Active(s));if(index<0)return false;
        var site=_constructionSites[index];
        // Refund escrow to an actual loose stack. If the drop pool is full, cancellation is refused, not destructive.
        if(site.Delivered>0&&SpawnWorldItem("timber",site.Delivered,site.Access)==null)return false;
        _constructionSites[index]=site with{Status="canceled",Delivered=0,Work=0,ChangedAt=Time};TraceSettlement("site_canceled",null,site.Id,"timber",site.Delivered);
        foreach(var f in Creatures.Where(f=>_settlementGoals.GetValueOrDefault(f.Id)?.TargetId==siteId).ToArray())ReleaseSettlementGoal(f);
        SaveRevision++;return true;
    }
    private bool ChopForSettlement(Frong f,SettlementGoal goal,float dt)
    {
        var tree=Props.Find(p=>p.Id==goal.TreeId&&p.Kind=="tree");
        if(tree==null||TreeClaimed(tree.Id,f.Id)){ReleaseSettlementGoal(f);return true;}
        f.LastIntent="Gathering timber from a reserved tree";
        if(!MoveTo(f,tree.Position,dt))return true;
        f.FaceTarget=tree.Position;float progress=goal.ChopProgress+dt;f.Energy=Math.Max(0,f.Energy-dt*.35f);
        if(progress<(f.Tool=="axe"?7:14)){_settlementGoals[f.Id]=goal with{ChopProgress=progress};return true;}
        int yield=f.Tool=="axe"?10:6;int carry=yield;while(carry>0&&!f.PersonalInventory.CanAdd("timber",carry))carry--;
        if(carry==0||yield>carry&&SpawnWorldItem("timber",yield-carry,tree.Position)==null){ReleaseSettlementGoal(f);return true;}
        if(!f.PersonalInventory.TryAdd("timber",carry))throw new InvalidOperationException("Timber capacity changed on simulation thread.");
        Props.Remove(tree);DesignatedTrees.Remove(tree.Id);foreach(var memory in _knownTimber.Values)memory.RemoveAll(t=>t.TreeId==tree.Id);_harvestedTimber+=yield;TraceSettlement("tree_harvested",f.Id,tree.Id,"timber",yield);SaveRevision++;
        PublishEvent("work_completed",f.Position,f.Id,.2f,f.Name+" gathered finite timber.",f.Id);
        if(goal.Action=="gather_tree")ReleaseSettlementGoal(f);else{_settlementGoals[f.Id]=goal with{TreeId=null,ChopProgress=0};f.Route.Clear();}
        return true;
    }
    private bool StepSettlement(Frong f,float dt)
    {
        if(!_settlementGoals.TryGetValue(f.Id,out var goal)){if(f.Action=="settle"){Finish(f);return true;}return false;}
        string? stop=f.Action!="settle"?"action_interrupted":f.Held?"held":f.IsDead?"dead":f.DeathResponse!=null?"death_response":f.ConversationPartnerId!=null?"conversation":Time>=goal.Expires?"expired":goal.Action!=ShareSpare&&!IsHallMealAction(goal.Action)&&!HealthyForConstruction(f)?"construction_health":null;
        if(stop!=null)
        {if(IsHallMealAction(goal.Action))HallOpportunityDiagnostics?.Physical(Time,f.Id,goal.TargetId,stop);ReleaseSettlementGoal(f);return false;}
        if(goal.Action==ShareSpare)return StepDailyParcel(f,goal,dt);
        if(goal.Action=="check_hall")return StepKnownHallCheck(f,goal,dt);
        if(goal.Action is "join_hall" or "join_house" or "eat_hall")
        {
            var building=Buildings.Find(b=>b.Id==goal.TargetId);if(building==null){if(goal.Action=="eat_hall")HallOpportunityDiagnostics?.Physical(Time,f.Id,goal.TargetId,"target_missing");ReleaseSettlementGoal(f);return true;}
            // MoveTo is exactly MoveForTask(...) == Arrived. Observe the actual
            // result once when tracing a meal, rather than recalculating a route.
            if(goal.Action=="eat_hall"&&HallOpportunityDiagnostics is {} trace)
            {
                var movement=MoveForTask(f,building.Center,dt);
                if(movement!=WorkMoveResult.Arrived){trace.Physical(Time,f.Id,goal.TargetId,movement==WorkMoveResult.Blocked?"route_blocked":"travel");return true;}
            }
            else if(!MoveTo(f,building.Center,dt))return true;
            if(goal.Action=="eat_hall"&&building.Kind=="town_hall")
            {
                HallOpportunityDiagnostics?.Physical(Time,f.Id,goal.TargetId,"arrived");EatHallFood(f,building);
            }
            else if(f.HomeId==null&&(building.Kind=="town_hall"||building.Kind=="house"&&building.ResidentId==null))AssignHouse(building.Id,f.Id);
            ReleaseSettlementGoal(f);return true;
        }
        if(goal.TreeId.HasValue)return ChopForSettlement(f,goal,dt);
        int index=_constructionSites.FindIndex(s=>s.Id==goal.TargetId&&Active(s));
        if(index<0){ReleaseSettlementGoal(f);return true;}
        var site=_constructionSites[index];
        if(site.Delivered<site.Required)
        {
            int carried=f.PersonalInventory.Count("timber");
            if(carried==0)
            {
                var tree=HasTimberRoom(f)?SelectHarvest(f):null;
                if(tree==null){ReleaseSettlementGoal(f);return true;}
                _settlementGoals[f.Id]=goal with{TreeId=tree.Id,ChopProgress=0};f.Route.Clear();return true;
            }
            f.LastIntent="Delivering timber to "+site.Kind.Replace('_',' ');
            if(!MoveTo(f,site.Access,dt))return true;
            if(!LegalSite(site.PlotX,site.PlotY,site.Id)){CancelConstruction(site.Id);ReleaseSettlementGoal(f);return true;}
            int delivered=Math.Min(carried,site.Required-site.Delivered);
            if(f.PersonalInventory.TryRemove("timber",delivered)){_constructionSites[index]=site with{Delivered=site.Delivered+delivered,ChangedAt=Time};TraceSettlement("timber_delivered",f.Id,site.Id,"timber",delivered);SaveRevision++;}
            return true;
        }
        f.LastIntent="Building "+site.Kind.Replace('_',' ');
        if(!MoveTo(f,site.Access,dt))return true;
        f.FaceTarget=site.Position;float work=Math.Min(site.RequiredWork,site.Work+dt);f.Energy=Math.Max(0,f.Energy-dt*.2f);
        _constructionSites[index]=site with{Work=work,ChangedAt=Time};
        if(work<site.RequiredWork)return true;
        if(!LegalSite(site.PlotX,site.PlotY,site.Id)||Buildings.Count>=1000){CancelConstruction(site.Id);ReleaseSettlementGoal(f);return true;}
        var completed=new BuildingState(site.Id,site.Kind,site.Position){SettlementId=site.SettlementId,ConsumedTimber=site.Required};
        Buildings.Add(completed);_constructionSites[index]=site with{Status="completed",Delivered=0,Work=site.RequiredWork,ChangedAt=Time};TraceSettlement("site_completed",f.Id,site.Id,"timber",site.Required);SaveRevision++;
        PublishEvent("construction",site.Position,site.Id,.25f,f.Name+" completed a "+site.Kind.Replace('_',' ')+".",f.Id);
        var founder=Creatures.Find(c=>c.Id==site.FounderId&&!c.IsDead&&!c.Held&&c.HomeId==null);
        // A founding goal expresses the initiator's desire for shelter, never evict existing occupants.
        if(founder!=null&&At(founder.Position,site.Access))AssignHouse(completed.Id,founder.Id);
        foreach(var worker in Creatures.Where(c=>_settlementGoals.GetValueOrDefault(c.Id)?.TargetId==site.Id).ToArray())ReleaseSettlementGoal(worker);
        return true;
    }
    private void ReleaseHome(Frong f)
    {
        foreach(var b in Buildings){if(b.ResidentId==f.Id)b.ResidentId=null;for(int i=0;i<b.SleepingSlots.Length;i++)if(b.SleepingSlots[i]==f.Id)b.SleepingSlots[i]=null;}
        f.HomeId=null;
    }
    private Vector2 HomeBed(Frong f,BuildingState b)
    {
        int index=Array.IndexOf(b.SleepingSlots,f.Id);return index<0?b.Center:b.Position+new Vector2(0,index*18);
    }
    internal static bool IsHallMealAction(string action)=>action is "eat_hall" or "check_hall";
    private bool EatHallFood(Frong f,BuildingState hall)
    {
        var food=hall.Stock.FirstOrDefault(kv=>ItemCatalog.IsFood(kv.Key)&&kv.Value>0);
        if(food.Key==null){HallOpportunityDiagnostics?.Physical(Time,f.Id,hall.Id,"arrived_depleted");return false;}
        if(f.Hunger<=0){HallOpportunityDiagnostics?.Physical(Time,f.Id,hall.Id,"arrived_no_hunger");return false;}
        if(!At(f.Position,hall.Center)){HallOpportunityDiagnostics?.Physical(Time,f.Id,hall.Id,"arrival_out_of_range");return false;}
        hall.Stock[food.Key]--;FoodConsumedForDiagnostics++;TraceSettlement("hall_meal",f.Id,hall.Id,food.Key,1);f.Hunger=Math.Max(0,f.Hunger-FoodNutrition(food.Key));SaveRevision++;return true;
    }
    public SettlementSnapshot CaptureSettlements()=>new(1,_constructionSites.ToList(),_settlementGoals.Values.OrderBy(g=>g.ActorId).ToList(),_knownTimber.OrderBy(kv=>kv.Key).Select(kv=>new SettlementKnowledge(kv.Key,kv.Value.ToList())).ToList(),_harvestedTimber,_workshopTimber,CaptureHallKnowledge());
    internal void RestoreSettlements(SettlementSnapshot? snapshot)
    {
        if(snapshot==null){if(Buildings.Any(b=>b.SettlementId!=null||b.Kind=="town_hall"))throw new InvalidDataException("Missing settlement state.");_constructionSites.Clear();_settlementGoals.Clear();_knownTimber.Clear();RestoreHallKnowledge(null);_harvestedTimber=_workshopTimber=0;if(Creatures.Any(f=>f.Action=="settle"))throw new InvalidDataException("Missing settlement goal.");return;}
        if(snapshot.Version!=1||snapshot.HarvestedTimber<0||snapshot.WorkshopTimber<0||snapshot.Sites==null||snapshot.Goals==null||snapshot.Sites.Count>SiteLimit||snapshot.Goals.Count>Creatures.Count||snapshot.Sites.Any(s=>s==null)||snapshot.Goals.Any(g=>g==null)||snapshot.Sites.Select(s=>s.Id).Distinct().Count()!=snapshot.Sites.Count||snapshot.Goals.Select(g=>g.ActorId).Distinct().Count()!=snapshot.Goals.Count||snapshot.Sites.Count(Active)>ActiveSiteLimit)throw new InvalidDataException("Invalid settlement snapshot.");
        var reserved=new HashSet<Plot>();
        foreach(var s in snapshot.Sites)
        {
            if(s.Id==Guid.Empty||s.SettlementId==Guid.Empty||!Creatures.Any(f=>f.Id==s.FounderId)||s.Kind is not("house" or "town_hall")||s.Status is not("active" or "completed" or "canceled")||s.PlotX is <0 or >1792||s.PlotY is <0 or >1216||s.AccessX!=s.PlotX+1||s.AccessY!=s.PlotY+2||!float.IsFinite(s.Work)||s.Work<0||s.Work>s.RequiredWork||s.Delivered<0||s.Delivered>s.Required||!double.IsFinite(s.ChangedAt)||s.ChangedAt<0||s.ChangedAt>Time+.001||s.Kind=="town_hall"&&s.SettlementId!=s.Id||s.Kind=="house"&&!Buildings.Any(b=>b.Id==s.SettlementId&&b.Kind=="town_hall"))throw new InvalidDataException("Invalid construction site.");
            var b=Buildings.Find(b=>b.Id==s.Id);
            if(Active(s))
            {
                var footprint=SitePlots(s.PlotX,s.PlotY);
                if(b!=null||!LegalSite(s.PlotX,s.PlotY,s.Id)||reserved.Overlaps(footprint)||s.Work>0&&s.Delivered!=s.Required)throw new InvalidDataException("Invalid reserved construction footprint.");reserved.UnionWith(footprint);
            }
            else if(s.Delivered!=0||s.Status=="completed"&&(b==null||b.Kind!=s.Kind||b.SettlementId!=s.SettlementId||b.Position!=s.Position||b.ConsumedTimber!=s.Required||s.Work!=s.RequiredWork)||s.Status=="canceled"&&(b!=null||s.Work!=0))throw new InvalidDataException("Invalid finished construction.");
        }
        foreach(var b in Buildings.Where(b=>b.SettlementId!=null))
        {
            var plots=BuildingPlots(b);
            if(Buildings.Count(other=>other.Id==b.Id)!=1||!snapshot.Sites.Any(s=>s.Id==b.Id&&s.Status=="completed")||plots.Any(p=>!CanWalk(p.Center)||Terrain.WaterMask(p)!=0)||Buildings.Any(other=>other.Id!=b.Id&&BuildingPlots(other).Overlaps(plots)))throw new InvalidDataException("Untracked or overlapping autonomous building.");
            if(b.Kind=="house"&&(b.ResidentId is {} resident&&!Creatures.Any(f=>f.Id==resident&&!f.IsDead&&f.HomeId==b.Id)||Creatures.Any(f=>f.HomeId==b.Id&&f.Id!=b.ResidentId)))throw new InvalidDataException("Invalid autonomous house resident.");
            if(Creatures.Any(f=>f.WorkplaceId==b.Id))throw new InvalidDataException("Settlement shelter is not a workplace.");
        }
        var trees=new HashSet<Guid>();
        foreach(var g in snapshot.Goals)
        {
            var f=Creatures.Find(c=>c.Id==g.ActorId);
            if(f==null||f.IsDead||f.Action!="settle"||!double.IsFinite(g.Expires)||g.Expires<=Time||g.Expires>Time+180.001||!float.IsFinite(g.ChopProgress)||g.ChopProgress<0||g.ChopProgress>14||g.TreeId==null&&g.ChopProgress!=0)throw new InvalidDataException("Invalid settlement goal.");
            if(g.TreeId is {} tree&&(!trees.Add(tree)||!Props.Any(p=>p.Id==tree&&p.Kind=="tree")||Creatures.Any(c=>c.ActiveTreeId==tree)))throw new InvalidDataException("Invalid harvest reservation.");
            if(g.Action!=ShareSpare && g.Cargo!=null)throw new InvalidDataException("Unexpected personal cargo in settlement goal.");
            if(g.Action is not("check_hall" or ShareSpare)&&g.HallCheckLocation!=null)throw new InvalidDataException("Unexpected remembered hall goal location.");
            bool valid=g.Action switch{ShareSpare=>g.TargetId!=Guid.Empty&&g.TreeId==null&&ValidHallLocation(g.HallCheckLocation)&&g.Cargo is {Quantity: >=1 and <=2}&&ParcelKind(g.Cargo.Kind),"check_hall"=>g.TargetId!=Guid.Empty&&g.TreeId==null&&ValidHallLocation(g.HallCheckLocation),"gather_tree"=>g.TreeId==g.TargetId,"found_hall" or "found_house" or "help_site"=>snapshot.Sites.Any(s=>s.Id==g.TargetId&&Active(s)),"eat_hall" or "join_hall"=>g.TreeId==null&&Buildings.Any(b=>b.Id==g.TargetId&&b.Kind=="town_hall"),"join_house"=>g.TreeId==null&&Buildings.Any(b=>b.Id==g.TargetId&&b.Kind=="house"&&b.SettlementId!=null),_=>false};
            if(!valid)throw new InvalidDataException("Unknown settlement target.");
        }
        if(snapshot.Goals.Where(g=>g.Action is "found_hall" or "found_house" or "help_site").GroupBy(g=>g.TargetId).Any(g=>g.Count()>3)||Creatures.Any(f=>f.Action=="settle"&&!snapshot.Goals.Any(g=>g.ActorId==f.Id)))throw new InvalidDataException("Invalid settlement reservations.");
        var knowledge=snapshot.Knowledge??[];
        if(knowledge.Count>Creatures.Count||knowledge.Any(k=>k==null||k.Trees==null||k.Trees.Count>16||!Creatures.Any(f=>f.Id==k.ActorId)||k.Trees.Any(t=>t==null||t.TreeId==Guid.Empty||!float.IsFinite(t.X)||!float.IsFinite(t.Y)||!CanWalk(new(t.X,t.Y)))||k.Trees.Select(t=>t.TreeId).Distinct().Count()!=k.Trees.Count)||knowledge.Select(k=>k.ActorId).Distinct().Count()!=knowledge.Count)throw new InvalidDataException("Invalid remembered tree locations.");
        RestoreHallKnowledge(snapshot.HallKnowledge);
        if(snapshot.Goals.Any(g=>(g.Action is "check_hall" or ShareSpare)&&!EvidencedHallGoal(g)))throw new InvalidDataException("Remembered hall goal lacks its selected location evidence.");
        _constructionSites.Clear();_constructionSites.AddRange(snapshot.Sites);_settlementGoals.Clear();foreach(var g in snapshot.Goals)_settlementGoals.Add(g.ActorId,g);
        _knownTimber.Clear();foreach(var k in knowledge)_knownTimber.Add(k.ActorId,k.Trees.ToList());_harvestedTimber=snapshot.HarvestedTimber;_workshopTimber=snapshot.WorkshopTimber;
    }
}
