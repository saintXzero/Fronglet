namespace Fronglet.Simulation;

// One last local observation per existing bounded hall-memory entry. No quantity,
// donor identifier, expiry promise or realtime stock. Not a location broadcast.
public sealed record HallDepositCue(double At,string Food,bool OwnTransfer);
internal sealed record HallWitnessOption(long CaptureId,Guid ActorId,Guid HallId,bool OwnTransfer,bool Presented);
internal sealed record HallWitnessObserved(double Time,Guid ActorId,Guid HallId,bool OwnTransfer);

// The witness presentation arm alone does not choose, rank, reserve, change
// decision times or poll distant stock. The separate recheck arm consumes the
// same local observations to reopen an otherwise suppressed optional trip.
public sealed partial class SimulationWorld
{
    public bool HallMealWitnessEnabled {get;set;}  // launch/session only
    public bool HallEvidenceRecheckEnabled {get;set;}  // separate default-off cooldown experiment
    internal bool HallMealWitnessObserveOnly {get;set;} // paired control records the same observation
    internal bool TrackHallMealWitness=>HallMealWitnessEnabled||HallMealWitnessObserveOnly||HallEvidenceRecheckEnabled;
    internal const double HallDepositCueLifetime=45; // simulated seconds, not a freshness assertion about food
    internal const string PlainHallCheckLabel="Check a remembered hall (food unknown); eat one portion only if food is there and I am still hungry";

    // Coordinator invokes at the positive, post-transfer hall_food_deposited event
    // inside TraceSettlement. Do not call for intention, gossip or a public inventory delta.
    internal void ObserveHallMealDeposit(Guid? actor,Guid hallId,string food,int quantity)
    {
        if(!TrackHallMealWitness||actor is not Guid donor||quantity<=0||!ItemCatalog.IsFood(food))return;
        var hall=Buildings.Find(b=>b.Id==hallId&&b.Kind=="town_hall");
        var source=Creatures.Find(f=>f.Id==donor);
        if(hall==null||source==null||source.IsDead||source.Held)return;
        foreach(var f in Creatures)
        {
            if(f.IsDead||f.Held||f.Action is "sleep" or "meditate")continue;
            bool own=f.Id==donor;
            // A transfer can happen some distance from the building. A bystander
            // must actually perceive BOTH ends at that instant; hearing is not sight.
            if(own ? !At(f.Position,hall.Center)&&!CanSee(f,hall.Center)
                   : !CanSee(f,hall.Center)||!CanSee(f,source.Position))continue;
            RememberHallLocation(f,hall,At(f.Position,hall.Center)?"visited":"seen");
            var list=_knownHalls[f.Id];int i=list.FindIndex(x=>x.HallId==hall.Id);
            if(i<0||list[i].Location.Point!=hall.Center)continue; // existing pinned trip: no redirection
            list[i]=list[i] with{LastDeposit=new(Time,food,own)};
            SaveRevision++;
            HallOpportunityDiagnostics?.Record("hall_witness_observed",new HallWitnessObserved(Time,f.Id,hallId,own));
        }
    }

    private static bool ValidHallDepositCue(HallObservation h)=>h.LastDeposit is not {} d ||
        double.IsFinite(d.At)&&d.At>=0&&d.At<=h.ObservedAt&&d.Food!=null&&ItemCatalog.IsFood(d.Food);
    private HallDepositCue? RecentHallDepositCue(HallObservation h)=>
        TrackHallMealWitness&&h.LastDeposit is {} cue&&Time-cue.At is >=0 and <=HallDepositCueLifetime?cue:null;
    internal static string HallCheckLabel(HallDepositCue? cue)=>cue==null?PlainHallCheckLabel:
        $"Check my remembered hall: I {(cue.OwnTransfer?"left":"saw someone leave")} {cue.Food.Replace('_',' ')} there recently. Food now unknown; eat one portion only if available and I am hungry.";
}
