using System.Numerics;
using System.Text.Json.Serialization;

namespace Fronglet.Simulation;

// Location evidence; the opt-in deposit cue is a past witnessed event only.
// Neither observations nor check goals contain current stock,
// occupancy, a reservation, or a reference to a live BuildingState.
public sealed record HallLocation(float X,float Y)
{
    internal Vector2 Point=>new(X,Y);
}
public sealed record HallObservation(Guid HallId,HallLocation Location,double ObservedAt,string Source,double? LastCheckAt=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] HallDepositCue? LastDeposit=null);
public sealed record HallActorKnowledge(Guid ActorId,List<HallObservation> Halls);

public sealed partial class SimulationWorld
{
    // Private experimental policy; not a world preference and never enabled by
    // normal world construction or restore. A saved selected trip can finish.
    private bool _knownHallEvaluation;
    internal bool KnownHallAccessForEvaluation {get=>_knownHallEvaluation||DailyLifeCandidateEnabled||TrackHallMealWitness;set=>_knownHallEvaluation=value;}
    internal const int HallMemoryLimit=8;
    internal const double HallMemoryLifetime=120,HallCheckCooldown=25;
    private readonly Dictionary<Guid,List<HallObservation>> _knownHalls=[];

    internal void ObserveHallLocations(Frong f)
    {
        if(!KnownHallAccessForEvaluation||f.IsDead||f.Held||f.Action is "sleep" or "meditate")return;
        // An actual local visit or the existing sight predicate is the only
        // author of a location. No knowledge from a bed assignment or hearsay.
        foreach(var hall in Buildings.Where(b=>b.Kind=="town_hall"&&(At(f.Position,b.Center)||CanSee(f,b.Center)))
            .OrderBy(b=>Vector2.DistanceSquared(f.Position,b.Center)).ThenBy(b=>b.Id).Take(HallMemoryLimit).Reverse())
            RememberHallLocation(f,hall,At(f.Position,hall.Center)?"visited":"seen");
    }
    private void RememberHallLocation(Frong f,BuildingState hall,string source)
    {
        if(!_knownHalls.TryGetValue(f.Id,out var known))_knownHalls.Add(f.Id,known=[]);
        var old=known.Find(h=>h.HallId==hall.Id);
        // Keep a selected trip's personally evidenced destination pinned until
        // release. A newly seen relocation must not silently redirect it.
        var active=_settlementGoals.GetValueOrDefault(f.Id);
        Guid? pinned=active?.Action is "check_hall" or ShareSpare?active.TargetId:null;
        if(pinned==hall.Id&&old!=null&&old.Location.Point!=hall.Center)return;
        // Do not transplant an old transfer to a relocated hall. Forget a disproved cue
        // only after an actual visit, never by polling a remote stock or unseen eater.
        var cue=old?.Location.Point==hall.Center?old.LastDeposit:null;
        if(cue!=null && (Time-cue.At>HallDepositCueLifetime || source=="visited" && HallFoodCount(hall)==0))cue=null;
        var observation=new HallObservation(hall.Id,new(hall.Center.X,hall.Center.Y),Time,source,old?.LastCheckAt,cue);
        if(old==observation)return;
        known.RemoveAll(h=>h.HallId==hall.Id);known.Add(observation);
        if(known.Count>HallMemoryLimit)known.RemoveAt(known.FindIndex(h=>h.HallId!=pinned));
        SaveRevision++;
    }
    // A seen transfer is a past fact, not a reservation. Only a strictly newer
    // peer deposit can reopen this actor's cooldown; selection/arrival mark it
    // again, so the same observation never buys repeated trips.
    private bool FreshPeerTransferSinceCheck(HallObservation h)=>
        HallEvidenceRecheckEnabled && h.LastCheckAt is {} checkedAt &&
        RecentHallDepositCue(h) is {OwnTransfer:false} cue && cue.At>checkedAt;
    private bool RecentlyChecked(HallObservation h)=>h.LastCheckAt is {} checkedAt && Time-checkedAt<HallCheckCooldown;
    private bool HallCheckCoolingDown(HallObservation h)=>RecentlyChecked(h) && !FreshPeerTransferSinceCheck(h);
    private string? HallCheckBlocker(Frong f,HallObservation h)
    {
        if(Time-h.ObservedAt>HallMemoryLifetime)return "remembered_expired";
        if(HallCheckCoolingDown(h))return "remembered_cooldown";
        if(CanSee(f,h.Location.Point))return "remembered_location_visible";
        if(Vector2.DistanceSquared(f.Position,h.Location.Point)>4*VisionRadius*VisionRadius)return "remembered_too_far";
        if(!Reachable(f.Position,h.Location.Point))return "remembered_not_reachable";
        return null;
    }
    private SettlementOffer? KnownHallCheckOffer(Frong f,HallOfferObservation? trace)
    {
        if(!KnownHallAccessForEvaluation||f.Action is "sleep" or "meditate"||!_knownHalls.TryGetValue(f.Id,out var known))return null;
        SettlementOffer? offer=null;
        foreach(var h in known.OrderBy(h=>Vector2.DistanceSquared(f.Position,h.Location.Point)).ThenByDescending(h=>h.ObservedAt).ThenBy(h=>h.HallId))
        {
            string? blocked=HallCheckBlocker(f,h);
            var gate=trace?.Halls.Find(g=>g.HallId==h.HallId)??trace?.AddHall(h.HallId);
            var witnessed=RecentHallDepositCue(h);
            bool explainCue=HallMealWitnessEnabled || (RecentlyChecked(h) && FreshPeerTransferSinceCheck(h));
            var cue=explainCue?witnessed:null;
            if(gate!=null){gate.RememberedLocation=true;gate.RememberedOutcome=blocked??(cue!=null?"remembered_deposit_seen_stock_unknown":"remembered_stock_unknown");}
            if(offer==null&&blocked==null)
            {
                if(witnessed!=null&&trace!=null)HallOpportunityDiagnostics?.Record("hall_witness_option",
                    new HallWitnessOption(trace.Id,f.Id,h.HallId,witnessed.OwnTransfer,cue!=null));
                offer=new("check_hall",h.HallId,0,0,HallCheckLabel(cue),HallCheckLocation:h.Location);
            }
        }
        return offer;
    }
    private bool CanAcceptHallCheck(Frong f,SettlementOffer offer)
    {
        // The entire admission predicate depends on the actor, its own memory
        // and navigable remembered coordinates. Do not query current stock or
        // even require the remembered building to still exist remotely.
        if(!KnownHallAccessForEvaluation||f.Action is "sleep" or "meditate"||f.Hunger<=35||offer.HallCheckLocation==null||!_knownHalls.TryGetValue(f.Id,out var known))return false;
        var h=known.Find(x=>x.HallId==offer.TargetId&&x.Location==offer.HallCheckLocation);
        return h!=null&&Time-h.ObservedAt<=HallMemoryLifetime&&
            !HallCheckCoolingDown(h)&&
            Vector2.DistanceSquared(f.Position,h.Location.Point)<=4*VisionRadius*VisionRadius&&Reachable(f.Position,h.Location.Point);
    }
    private void MarkHallCheck(Frong f,Guid hall)
    {
        if(!_knownHalls.TryGetValue(f.Id,out var known))return;
        int index=known.FindIndex(h=>h.HallId==hall);
        if(index>=0){known[index]=known[index] with{LastCheckAt=Time};SaveRevision++;}
    }
    private bool StepKnownHallCheck(Frong f,SettlementGoal goal,float dt)
    {
        var location=goal.HallCheckLocation!;
        var movement=MoveForTask(f,location.Point,dt);
        if(movement!=WorkMoveResult.Arrived)
        {
            HallOpportunityDiagnostics?.Physical(Time,f.Id,goal.TargetId,movement==WorkMoveResult.Blocked?"route_blocked":"travel");
            if(movement==WorkMoveResult.Blocked){f.LastIntent="I could not reach the remembered hall.";ReleaseSettlementGoal(f);}
            return true;
        }
        HallOpportunityDiagnostics?.Physical(Time,f.Id,goal.TargetId,"arrived");
        // Only now inspect the actual hall and its finite store. Never reroute
        // to an unseen moved hall, reserve food, or grant an item on departure.
        var hall=Buildings.Find(b=>b.Id==goal.TargetId&&b.Kind=="town_hall"&&b.Center==location.Point);
        if(hall==null)
        {
            HallOpportunityDiagnostics?.Physical(Time,f.Id,goal.TargetId,"remembered_hall_missing_or_moved");
            if(_knownHalls.TryGetValue(f.Id,out var known)){known.RemoveAll(h=>h.HallId==goal.TargetId&&h.Location==location);if(known.Count==0)_knownHalls.Remove(f.Id);}
            f.LastIntent="The hall was not at its remembered location.";
        }
        else
        {
            RememberHallLocation(f,hall,"visited");
            if(f.Hunger<=35){HallOpportunityDiagnostics?.Physical(Time,f.Id,hall.Id,"arrived_no_hunger");f.LastIntent="I checked the hall, but no longer need a meal.";}
            else if(EatHallFood(f,hall))f.LastIntent="I ate one actual portion at the remembered hall.";
            else f.LastIntent="I checked the hall, but there was no available meal.";
        }
        ReleaseSettlementGoal(f);return true;
    }
    private List<HallActorKnowledge>? CaptureHallKnowledge()=>_knownHalls.Count==0?null:
        _knownHalls.Where(kv=>kv.Value.Count>0).OrderBy(kv=>kv.Key).Select(kv=>new HallActorKnowledge(kv.Key,kv.Value.ToList())).ToList();
    private bool ValidHallLocation(HallLocation? p)=>p!=null&&float.IsFinite(p.X)&&float.IsFinite(p.Y)&&CanWalk(p.Point);
    private bool EvidencedHallGoal(SettlementGoal goal)=>_knownHalls.TryGetValue(goal.ActorId,out var known)&&
        known.Any(h=>h.HallId==goal.TargetId&&h.Location==goal.HallCheckLocation&&h.LastCheckAt is {} checkedAt&&
            Math.Abs(goal.Expires-180-checkedAt)<.001);
    private void RestoreHallKnowledge(List<HallActorKnowledge>? knowledge)
    {
        _knownHalls.Clear();
        if(knowledge==null)return; // Older v3 worlds do not invent memories.
        if(knowledge.Count>Creatures.Count||knowledge.Any(k=>k==null||k.Halls==null||k.Halls.Count is <1 or >HallMemoryLimit||
            !Creatures.Any(f=>f.Id==k.ActorId)||k.Halls.Any(h=>h==null||h.HallId==Guid.Empty||!ValidHallLocation(h.Location)||
                h.Source is not("seen" or "visited")||!ValidHallDepositCue(h)||!double.IsFinite(h.ObservedAt)||h.ObservedAt<0||h.ObservedAt>Time||
                h.LastCheckAt is {} t&&(!double.IsFinite(t)||t<0||t>Time))||k.Halls.Select(h=>h.HallId).Distinct().Count()!=k.Halls.Count)||
            knowledge.Select(k=>k.ActorId).Distinct().Count()!=knowledge.Count)throw new InvalidDataException("Invalid remembered hall locations.");
        foreach(var k in knowledge)_knownHalls.Add(k.ActorId,k.Halls.ToList());
    }
}
