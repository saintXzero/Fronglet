using System.Numerics;

namespace Fronglet.Simulation;

// One voluntary, conditional errand. This describes personal possessions and a
// remembered destination, never remote stock, another actor's needs or a reservation.
public sealed record DailyLifeCargo(string Kind, int Quantity);

public sealed partial class SimulationWorld
{
    internal const string ShareSpare = "share_spare";
    // Session-local switch. Saves can finish an already adopted errand without
    // enabling new errands; neither user configuration nor inference policy changes.
    public bool DailyLifeCandidateEnabled { get; set; }
    private static bool ParcelHealthy(Frong f) => ProvisionHealthy(f) &&
        f.WorkplaceId is null && f.ActiveTreeId is null &&
        f.Action is not ("sleep" or "meditate") && !IsWorkingAction(f.Action);
    private static bool ParcelKind(string? kind) => kind is not null && ItemCatalog.IsFood(kind);

    // Keep at least one of the chosen kind for oneself; no forced generosity or
    // personality cutoff. Agent may always decline and keep all its possessions.
    private SettlementOffer? DailyLifeOffer(Frong f)
    {
        if (!DailyLifeCandidateEnabled || !ParcelHealthy(f) ||
            !_knownHalls.TryGetValue(f.Id, out var known)) return null;
        var surplus = f.PersonalInventory.Items.Where(i => ParcelKind(i.Kind) && i.Quantity >= 2)
            .OrderByDescending(i => i.Quantity).ThenBy(i => i.Kind,StringComparer.Ordinal).FirstOrDefault();
        if (surplus is null) return null;
        var hall = known.Where(h => Time-h.ObservedAt <= HallMemoryLifetime &&
                (h.LastCheckAt is null || Time-h.LastCheckAt >= HallCheckCooldown) &&
                Vector2.DistanceSquared(f.Position,h.Location.Point) <= 4*VisionRadius*VisionRadius)
            .OrderBy(h=>Vector2.DistanceSquared(f.Position,h.Location.Point)).ThenBy(h=>h.HallId)
            .FirstOrDefault(h=>Reachable(f.Position,h.Location.Point));
        if (hall is null) return null;
        int n = Math.Min(2,surplus.Quantity-1);
        return new(ShareSpare,hall.HallId,0,0,
            $"Visit a hall I know; if its store needs food, leave up to {n} of my {surplus.Kind} and keep at least one",
            FoodKind:surplus.Kind,Quantity:n,HallCheckLocation:hall.Location);
    }

    private void EndDailyParcel(Frong f, SettlementGoal goal,string outcome,string note,int delivered=0)
    {
        TraceSettlement("daily_parcel_"+outcome,f.Id,goal.TargetId,goal.Cargo!.Kind,delivered);
        f.LastIntent=note;
        if(delivered>0) { f.Memories.Add(new(Time,goal.TargetId,note)); TrimMemories(f); }
        ReleaseSettlementGoal(f,parcelOutcomeRecorded:true);
    }

    private bool StepDailyParcel(Frong f,SettlementGoal goal,float dt)
    {
        var cargo=goal.Cargo!;
        // Urgent hunger/low energy, a competing action, or removal of our own
        // stock abandons the nonessential errand. No goods were reserved or debited.
        if (!ProvisionHealthy(f) || f.PersonalInventory.Count(cargo.Kind) <= 1)
        {
            EndDailyParcel(f,goal,"abandoned_self_care","I stopped the trip and kept my remaining food.");
            return true;
        }
        var point=goal.HallCheckLocation!.Point;
        var movement=MoveForTask(f,point,dt);
        if(movement==WorkMoveResult.Blocked)
            EndDailyParcel(f,goal,"blocked","I could not reach the remembered hall.");
        if(movement!=WorkMoveResult.Arrived) return true;
        var hall=Buildings.Find(b=>b.Id==goal.TargetId && b.Kind=="town_hall" && b.Center==point);
        if(hall==null)
        {
            if(_knownHalls.TryGetValue(f.Id,out var known))
            {
                known.RemoveAll(h=>h.HallId==goal.TargetId && h.Location==goal.HallCheckLocation);
                if(known.Count==0)_knownHalls.Remove(f.Id);
            }
            EndDailyParcel(f,goal,"missing","The hall was not where I remembered it. I kept my food.");
            return true;
        }
        RememberHallLocation(f,hall,"visited");
        int room=Math.Max(0,HallFoodTarget-HallFoodCount(hall));
        int available=Math.Max(0,f.PersonalInventory.Count(cargo.Kind)-1);
        int n=Math.Min(cargo.Quantity,Math.Min(room,available));
        if(n==0||!DepositItem(f.Id,hall.Id,cargo.Kind,n))
            EndDailyParcel(f,goal,"not_needed","I left nothing in the hall. My remaining food stayed with me.");
        else
            EndDailyParcel(f,goal,"delivered",$"I left {n} {cargo.Kind} from my own pack in the hall.",n);
        return true;
    }
}
