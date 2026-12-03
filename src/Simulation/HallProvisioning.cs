using System.Numerics;
namespace Fronglet.Simulation;

// A bounded physical intention, selected through the ordinary settlement offer.
// Coordinates are captured from visible sources, not tracked through world truth.
public sealed record HallProvisionPlan(Guid Id,Guid ActorId,Guid HallId,int FoodId,string FoodKind,float FoodX,float FoodY,float HallX,float HallY,
    int Quantity,int Gathered,int Eaten,int Deposited,string Phase,string Status,double Created,double Deadline,string Note,int BlockedAttempts=0,double NextRouteAt=0,double CompletedAt=0);
public sealed partial class SimulationWorld
{
    private const int HallFoodTarget=4;
    private readonly Dictionary<Guid,HallProvisionPlan> _hallProvisions=[];
    public HallProvisionPlan? HallProvisionFor(Guid actorId)=>_hallProvisions.GetValueOrDefault(actorId);
    internal bool HasActiveHallProvision(Guid actorId)=>_hallProvisions.TryGetValue(actorId,out var p)&&p.Status is "active" or "paused";
    private static int HallFoodCount(BuildingState hall)=>hall.Stock.Where(kv=>ItemCatalog.IsFood(kv.Key)).Sum(kv=>kv.Value);
    private static bool ProvisionHealthy(Frong f)=>!f.IsDead&&!f.Held&&f.Health>40&&f.Hunger<65&&f.Energy>35&&f.Bleeding<=0&&f.DeathResponse==null&&f.ConversationPartnerId==null&&f.LifeStage=="adult";
    private SettlementOffer? HallProvisionOffer(Frong f,IEnumerable<BuildingState> visibleHalls)
    {
        if(!ProvisionHealthy(f)||HasActivePlan(f.Id)||HasActiveHallProvision(f.Id)||IsWorkingAction(f.Action)||_friendVisits.ContainsKey(f.Id))return null;
        if(_hallProvisions.TryGetValue(f.Id,out var prior)&&Time-Math.Max(prior.Created,prior.CompletedAt)<60)return null;
        foreach(var hall in visibleHalls)
        {
            int stock=HallFoodCount(hall),reserved=_hallProvisions.Values.Where(p=>p.HallId==hall.Id&&p.Status is "active" or "paused").Sum(p=>Math.Max(0,p.Quantity-p.Eaten-p.Deposited));
            if(stock+reserved>=HallFoodTarget)continue;
            // Contribution remains a model choice. Utility affects offer ranking,
            // not a universal provider role or a forced donation.
            float affinity=hall.SleepingSlots.OfType<Guid>().Select(id=>(f.Relationships.GetValueOrDefault(id,50)-50)/100f).DefaultIfEmpty().Max();
            float utility=f.Personality.Generosity-f.Personality.Greed*.5f+affinity+(f.HomeId==hall.Id?.3f:0);
            if(utility<-.1f)continue;
            var food=Foods.Where(x=>x.Portions>=1&&CanSee(f,x.Position)&&CanWalk(x.Position))
                .OrderBy(x=>Vector2.DistanceSquared(x.Position,f.Position)).FirstOrDefault(x=>Reachable(f.Position,x.Position)&&Reachable(x.Position,hall.Center)&&f.PersonalInventory.CanAdd(x.Kind,Math.Min(2,(int)x.Portions)));
            if(food==null)continue;
            int quantity=Math.Min(Math.Min(2,(int)food.Portions),HallFoodTarget-stock-reserved);
            if(quantity<1||!f.PersonalInventory.CanAdd(food.Kind,quantity))continue;
            return new("provision_hall",hall.Id,0,0,$"Gather {quantity} {food.Kind} and bring food to the nearby hall; its store is low",food.Id,food.Kind,food.Position.X,food.Position.Y,quantity);
        }
        return null;
    }
    private bool StartHallProvision(Frong f,SettlementOffer offer)
    {
        var halls=Buildings.Where(b=>b.Kind=="town_hall"&&CanSee(f,b.Center)&&Reachable(f.Position,b.Center)).OrderByDescending(b=>SettlementUtility(f,b)).Take(3).ToArray();
        var current=HallProvisionOffer(f,halls);
        if(current==null||current!=offer||_settlementGoals.ContainsKey(f.Id))return false;
        var hall=halls.First(b=>b.Id==offer.TargetId);
        _hallProvisions[f.Id]=new(Guid.NewGuid(),f.Id,hall.Id,offer.FoodId,offer.FoodKind,offer.FoodX,offer.FoodY,hall.Center.X,hall.Center.Y,offer.Quantity,0,0,0,"gather","active",Time,Time+180,"Gathering actual food for the hall.");
        TraceSettlement("hall_provision_started",f.Id,hall.Id,offer.FoodKind,offer.Quantity);
        f.PendingRequest=null;f.Revision++;f.Action="provision";f.ActiveTreeId=null;f.WorkProgress=0;f.Route.Clear();f.LastIntent=offer.Label;SaveRevision++;return true;
    }
    private void UpdateHallProvision(Frong f,HallProvisionPlan plan)
    {
        if(_hallProvisions.TryGetValue(f.Id,out var prior)&&prior.Status!=plan.Status)
        {
            string? kind=plan.Status switch{"paused"=>"hall_provision_paused","active"=>"hall_provision_resumed","failed"=>"hall_provision_failed",_=>null};
            if(kind!=null)TraceSettlement(kind,f.Id,plan.HallId,plan.FoodKind,0);
        }
        _hallProvisions[f.Id]=plan;f.LastIntent=plan.Note;SaveRevision++;
    }
    internal void CancelHallProvision(Guid actorId,string reason)
    {
        if(!_hallProvisions.TryGetValue(actorId,out var plan)||plan.Status is not("active" or "paused"))return;
        var f=Creatures.Find(c=>c.Id==actorId);if(f==null)return;
        UpdateHallProvision(f,plan with{Status="failed",Note=reason});if(f.Action=="provision")Finish(f);
    }
    private bool MoveHallProvision(Frong f,Vector2 destination,HallProvisionPlan plan,float dt)
    {
        if(Vector2.DistanceSquared(f.Position,destination)<36){f.Route.Clear();f.Velocity=Vector2.Zero;return true;}
        if(f.Route.Count==0)
        {
            if(Time<plan.NextRouteAt)return false;
            var route=Navigation.Route(this,f.Position,destination);
            if(route.Count==0)
            {
                int attempts=plan.BlockedAttempts+1;
                if(attempts>=3)CancelHallProvision(f.Id,"No reachable route for this food delivery. I kept my belongings.");
                else UpdateHallProvision(f,plan with{BlockedAttempts=attempts,NextRouteAt=Math.Min(Time+1,plan.Deadline),Note="Reconsidering a blocked food delivery route."});
                return false;
            }
            f.Target=destination;f.Route.AddRange(route);
            if(plan.BlockedAttempts!=0||plan.NextRouteAt!=0)UpdateHallProvision(f,plan with{BlockedAttempts=0,NextRouteAt=0});
        }
        return MoveTo(f,destination,dt);
    }
    private bool StepHallProvision(Frong f,float dt)
    {
        if(!_hallProvisions.TryGetValue(f.Id,out var plan)||plan.Status is not("active" or "paused"))return false;
        if(f.IsDead){CancelHallProvision(f.Id,"I died before completing this delivery.");return false;}
        if(Time>=plan.Deadline){CancelHallProvision(f.Id,"The food delivery deadline passed. Remaining food stays mine.");return false;}
        if(f.Hunger>=85&&plan.Gathered>plan.Eaten+plan.Deposited&&ConsumeCarriedFood(f.Id,plan.FoodKind))
        {UpdateHallProvision(f,plan=plan with{Eaten=plan.Eaten+1,Note="I ate a gathered portion for my own urgent hunger."});}
        if(f.Held||f.Bleeding>0||f.Health<=40||f.DeathResponse!=null||f.Hunger>=85||f.Energy<=20||f.Action=="sleep"&&f.Energy<70||f.PendingRequest!=null||ConversationFor(f.Id)!=null)
        {
            if(plan.Status!="paused")UpdateHallProvision(f,plan with{Status="paused",Note="Food delivery paused for personal needs or safety."});
            if(f.Action=="provision")Finish(f);return false;
        }
        if(plan.Status=="paused")UpdateHallProvision(f,plan=plan with{Status="active",Note="Resuming the hall food delivery."});
        f.Action="provision";f.NextDecision=Time+1;
        if(plan.Phase=="gather")
        {
            if(!MoveHallProvision(f,new(plan.FoodX,plan.FoodY),plan,dt))return true;
            var food=Foods.Find(x=>x.Id==plan.FoodId);
            if(food==null||food.Kind!=plan.FoodKind||Vector2.DistanceSquared(food.Position,new(plan.FoodX,plan.FoodY))>1||food.Portions<plan.Quantity||!TakeFood(f.Id,plan.FoodId,plan.Quantity))
            {CancelHallProvision(f.Id,"The remembered food was gone or I could not carry the promised amount.");return true;}
            TraceSettlement("hall_food_gathered",f.Id,plan.HallId,plan.FoodKind,plan.Quantity);
            UpdateHallProvision(f,plan with{Gathered=plan.Quantity,Phase="return",BlockedAttempts=0,NextRouteAt=0,Note="Returning to the hall with actual gathered food."});f.Route.Clear();return true;
        }
        if(plan.Phase=="return")
        {
            if(!MoveHallProvision(f,new(plan.HallX,plan.HallY),plan,dt))return true;
            UpdateHallProvision(f,plan with{Phase="deposit",BlockedAttempts=0,NextRouteAt=0,Note="Depositing owned food in the hall."});return true;
        }
        if(plan.Phase=="deposit")
        {
            var hall=Buildings.Find(b=>b.Id==plan.HallId&&b.Kind=="town_hall"&&Vector2.DistanceSquared(b.Center,new(plan.HallX,plan.HallY))<1);
            int available=Math.Min(f.PersonalInventory.Count(plan.FoodKind),plan.Gathered-plan.Eaten),reserve=f.Hunger>55?1:0;
            int quantity=hall==null?0:Math.Min(Math.Max(0,available-reserve),Math.Max(0,HallFoodTarget-HallFoodCount(hall)));
            if(hall==null||quantity==0||!DepositItem(f.Id,hall.Id,plan.FoodKind,quantity))
            {CancelHallProvision(f.Id,hall==null?"The remembered hall was unavailable. I kept my food.":"The hall was stocked or I needed the remaining food myself.");return true;}
            string note=$"I delivered {quantity} {plan.FoodKind} to the town hall.";
            UpdateHallProvision(f,plan with{Deposited=quantity,Phase="done",Status="completed",CompletedAt=Time,Note=note});
            f.Memories.Add(new(Time,hall.Id,note));TrimMemories(f);TraceSettlement("hall_provision_completed",f.Id,hall.Id,plan.FoodKind,quantity);Finish(f);return true;
        }
        CancelHallProvision(f.Id,"Unsupported food delivery phase.");return false;
    }
    public List<HallProvisionPlan> CaptureHallProvisions()=>_hallProvisions.Values.OrderBy(p=>p.ActorId).ToList();
    internal void RestoreHallProvisions(List<HallProvisionPlan>? saved)
    {
        _hallProvisions.Clear();
        if(saved==null){if(Creatures.Any(f=>f.Action=="provision"))throw new InvalidDataException("Missing hall provisioning task.");return;}
        if(saved.Count>Creatures.Count)throw new InvalidDataException("Too many hall provisioning tasks.");
        foreach(var p in saved)
        {
            var f=p==null?null:Creatures.Find(c=>c.Id==p.ActorId);
            if(p==null||f==null||p.Id==Guid.Empty||p.HallId==Guid.Empty||p.FoodId<0||!ItemCatalog.IsFood(p.FoodKind)||p.Quantity is <1 or >2||p.Gathered!=0&&p.Gathered!=p.Quantity||p.Eaten<0||p.Deposited<0||p.Eaten+p.Deposited>p.Gathered||p.Phase is not("gather" or "return" or "deposit" or "done")||p.Status is not("active" or "paused" or "completed" or "failed")||p.Phase=="gather"&&p.Gathered!=0||p.Phase!="gather"&&p.Gathered!=p.Quantity||p.Status=="completed"&&(p.Phase!="done"||p.Deposited<1)||p.Phase=="done"&&p.Status!="completed"||!double.IsFinite(p.Created)||!double.IsFinite(p.Deadline)||!double.IsFinite(p.CompletedAt)||p.Created<0||p.Created>Time+.001||p.Deadline!=p.Created+180||p.CompletedAt<0||p.CompletedAt>Time+.001||!double.IsFinite(p.NextRouteAt)||p.NextRouteAt<0||p.NextRouteAt>p.Deadline||p.BlockedAttempts is <0 or >2||!CanWalk(new(p.FoodX,p.FoodY))||!CanWalk(new(p.HallX,p.HallY))||p.Note is not{Length:<=500}||p.Status is "active" or "paused"&&(f.IsDead||HasActivePlan(f.Id)||_settlementGoals.ContainsKey(f.Id)||_friendVisits.ContainsKey(f.Id))||p.Status=="active"&&f.Action!="provision"||!_hallProvisions.TryAdd(p.ActorId,p))throw new InvalidDataException("Invalid hall provisioning task.");
        }
        if(Creatures.Any(f=>f.Action=="provision"&&!HasActiveHallProvision(f.Id)))throw new InvalidDataException("Untracked hall provisioning action.");
    }
}
