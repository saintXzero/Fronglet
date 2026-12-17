namespace Fronglet.Simulation;

public sealed partial class SimulationWorld
{
    // Session-local counters for opt-in evaluation, not authoritative save fields.
    internal HallOpportunityTrace? HallOpportunityDiagnostics {get;set;}
    // Sample actual state, not scheduler predicates. This is explicitly called by
    // the private runner, never by Step or Capture in normal gameplay.
    internal void SampleHallOpportunityWindow()
    {
        var trace=HallOpportunityDiagnostics;if(trace==null)return;
        foreach(var hall in Buildings.Where(b=>b.Kind=="town_hall"))
        {
            var food=hall.Stock.Where(kv=>ItemCatalog.IsFood(kv.Key)).ToDictionary(kv=>kv.Key,kv=>kv.Value);
            int stock=food.Values.Sum();
            foreach(var f in Creatures)
                trace.Record("stock_sample",new HallActorSample(trace.Pass,Time,f.Id,hall.Id,f.Revision,f.PendingRequest,f.Action,f.Hunger,f.Energy,f.Position.X,f.Position.Y,f.FacingDirection.X,f.FacingDirection.Y,stock,food,HasActivePlan(f.Id),HasActiveHallProvision(f.Id),_friendVisits.ContainsKey(f.Id),_settlementGoals.ContainsKey(f.Id),f.NextDecision,f.Held,f.IsDead,f.FaceTarget?.X,f.FaceTarget?.Y));
        }
    }
    internal double FoodConsumedForDiagnostics {get;private set;}
    internal double FoodProducedForDiagnostics {get;private set;}
    internal double FoodSupplyForDiagnostics()=>Foods.Sum(f=>(double)f.Portions)
        +Creatures.Sum(f=>f.PersonalInventory.Items.Where(i=>ItemCatalog.IsFood(i.Kind)).Sum(i=>(double)i.Quantity))
        +DroppedItems.Where(i=>ItemCatalog.IsFood(i.Kind)).Sum(i=>(double)i.Quantity)
        +Inventory.Where(i=>ItemCatalog.IsFood(i.Key)).Sum(i=>(double)i.Value)
        +Buildings.Where(b=>b.Kind=="town_hall").Sum(b=>b.Stock.Where(i=>ItemCatalog.IsFood(i.Key)).Sum(i=>(double)i.Value));
}

// Private evaluation only. No callbacks into gameplay or I/O on simulation/provider
// threads. A bounded trial buffer is drained by the runner after scheduler shutdown.
internal sealed record HallTraceRow(long Sequence,string Kind,object Data);
internal sealed record HallActorSample(long Pass,double Time,Guid ActorId,Guid HallId,int Revision,Guid? PendingRequest,
    string Action,float Hunger,float Energy,float X,float Y,float FacingX,float FacingY,int Stock,
    Dictionary<string,int> Food,bool ActivePlan,bool ActiveProvision,bool FriendVisit,bool SettlementGoal,double NextDecision,bool Held,bool Dead,float? FaceX,float? FaceY);
internal sealed class HallGateObservation(Guid hallId)
{
    public Guid HallId {get;}=hallId;
    public bool? Visible {get;set;}
    public bool? Reachable {get;set;}
    public int? RetainedRank {get;set;}
    public bool? StockTest {get;set;}
    public bool? RememberedLocation {get;set;}
    public string? RememberedOutcome {get;set;}
}
internal sealed class HallOfferObservation(long id,long pass,double time,Frong actor)
{
    public long Id {get;}=id;
    public long Pass {get;}=pass;
    public double Time {get;}=time;
    public Guid ActorId {get;}=actor.Id;
    public int Revision {get;}=actor.Revision;
    public float Hunger {get;}=actor.Hunger;
    public string? BlockedBy {get;set;}
    public bool? Hungry {get;set;}
    public string? Commitment {get;set;}
    public bool? Urgent {get;set;}
    public List<HallGateObservation> Halls {get;}=[];
    public IReadOnlyList<SettlementOffer> Offers {get;set;}=[];
    public bool CandidatesTruncated {get;private set;}
    internal HallGateObservation? AddHall(Guid id)
    {
        if(Halls.Count>=512){CandidatesTruncated=true;return null;}
        var gate=new HallGateObservation(id);Halls.Add(gate);return gate;
    }
}
// Actual queue branch/admission evidence; not model input or saved state.
internal sealed record HallQueueObservation(long Pass,double Time,Guid ActorId,int Revision,string Mode,
    string Outcome,string? Reason,Guid? RequestId,int? ContextRevision,Guid? PendingRequest,string Action,double NextDecision);
internal sealed record HallQueued(long Pass,double Time,Guid ActorId,int Revision,Guid RequestId,
    IReadOnlyList<SettlementOffer>? Offers,bool Conversation,bool Summary,bool Meditation,string ModelProfile,float ExploreX,float ExploreY)
{
    public long? CaptureId {get;set;}
    public string Correlation {get;set;}="unknown";
}
internal sealed record HallResult(double Time,Guid ActorId,Guid RequestId,string Action,SettlementOffer? Selected,
    string? Error,bool Applied,string? CognitionOutcome,Fronglet.Inference.DecisionTiming? Timing,string? ErrorDetail,float TargetX,float TargetY,bool Censored=false);
internal sealed record HallPhysical(double Time,Guid? ActorId,Guid HallId,Guid? RequestId,string Stage,string? Resource=null,int Quantity=0,bool? ArrivalObserved=null);
internal sealed class HallOpportunityTrace(int capacity=65536)
{
    private readonly object _gate=new();
    private readonly List<HallTraceRow> _rows=[];
    private readonly List<HallOfferObservation> _passCaptures=[];
    private readonly List<HallQueued> _passQueued=[];
    private readonly int _capacity=capacity is >=1 and <=65536?capacity:throw new ArgumentOutOfRangeException(nameof(capacity));
    private const long AttemptTextLimit=16*1024*1024; // UTF-16 characters, not a byte claim
    private long _attemptTextChars;
    private bool _passOverflow;
    public bool CorrelationTruncated {get;private set;}
    public bool AttemptTextLimitExceeded {get;private set;}
    private readonly Dictionary<Guid,(Guid Hall,Guid Request)> _trips=[];
    private readonly HashSet<(Guid Actor,string Stage)> _travelSeen=[];
    private readonly HashSet<Guid> _arrived=[];
    private long _sequence,_captureId,_pass;
    private bool _inPass;
    public long Dropped {get;private set;}
    public long Pass=>_pass;
    public IReadOnlyList<HallTraceRow> Rows {get{lock(_gate)return _rows.ToArray();}}
    public long Attempted {get{lock(_gate)return _sequence;}}
    public bool Complete=>Dropped==0&&!CorrelationTruncated&&!Rows.Any(r=>r.Data is HallOfferObservation c&&c.CandidatesTruncated);
    internal void Record(string kind,object data)
    {
        lock(_gate)
        {
            long seq=++_sequence;
            if(_rows.Count>=_capacity){Dropped++;return;}
            if(data is Fronglet.Inference.PromptAttempt attempt)
            {
                long chars=(long)(attempt.Prompt?.Length??0)+(attempt.Schema?.Length??0)+(attempt.VisibleJson?.Length??0)+(attempt.RejectedVisibleJson?.Length??0);
                if(_attemptTextChars+chars>AttemptTextLimit){Dropped++;AttemptTextLimitExceeded=true;return;}
                _attemptTextChars+=chars;
            }
            _rows.Add(new(seq,kind,data));
        }
    }
    internal void BeginPass(){_pass++;_inPass=true;_passOverflow=false;_passCaptures.Clear();_passQueued.Clear();}
    internal void EndPass()
    {
        foreach(var queued in _passQueued)
        {
            var matches=_passCaptures.Where(x=>x.ActorId==queued.ActorId&&x.Revision==queued.Revision).Take(2).ToArray();
            // Correlate only after the whole pass: never guess from an earlier
            // capture if another same-actor capture occurred later in the pass.
            if(!_passOverflow&&matches.Length==1&&queued.Offers!=null&&matches[0].Offers.SequenceEqual(queued.Offers))
            {queued.CaptureId=matches[0].Id;queued.Correlation="unique_pass_actor_revision";}
            else queued.Correlation=_passOverflow?"pass_truncated":matches.Length>1?"ambiguous":"unknown";
        }
        _inPass=false;_passCaptures.Clear();_passQueued.Clear();
    }
    internal HallOfferObservation BeginOffer(double time,Frong actor)=>new(++_captureId,_inPass?_pass:0,time,actor);
    internal void EndOffer(HallOfferObservation capture,IReadOnlyList<SettlementOffer> offers)
    {
        capture.Offers=offers.ToArray();
        // Bounded correlation scratch. Overflow makes the capture join unknown.
        if(_inPass){if(_passCaptures.Count<512)_passCaptures.Add(capture);else{_passOverflow=true;CorrelationTruncated=true;}}
        Record("offer_capture",capture);
    }
    internal void ObserveQueue(double time,Frong actor,string mode,string outcome,string? reason=null,
        Fronglet.Inference.DecisionContext? context=null)
    {
        Record("queue_observation",new HallQueueObservation(_inPass?_pass:0,time,actor.Id,actor.Revision,mode,
            outcome,reason,context?.RequestId,context?.Revision,actor.PendingRequest,actor.Action,actor.NextDecision));
    }
    internal void Queued(double time,Fronglet.Inference.DecisionContext c)
    {
        var queued=new HallQueued(_inPass?_pass:0,time,c.CreatureId,c.Revision,c.RequestId,c.SettlementOffers?.ToArray(),c.ConversationMode,c.SummaryMode,c.MeditationMode,c.ModelProfile,c.ExploreTarget.X,c.ExploreTarget.Y);
        if(_inPass){if(_passQueued.Count<512)_passQueued.Add(queued);else{_passOverflow=true;CorrelationTruncated=true;queued.Correlation="pass_truncated";}}
        Record("queued",queued);
    }
    internal void Result(SimulationWorld world,Fronglet.Inference.DecisionResult result,bool applied,bool censored=false)
    {
        var c=result.Context;string action=result.Decision.Action;
        SettlementOffer? selected=action.StartsWith("settle",StringComparison.Ordinal)&&int.TryParse(action[6..],out int i)&&c.SettlementOffers is {} offers&&i>=0&&i<offers.Count?offers[i]:null;
        var outcome=censored?null:world.CognitionDiagnostics.LastOrDefault(d=>d.RequestId==c.RequestId)?.Outcome;
        Record("result",new HallResult(world.Time,c.CreatureId,c.RequestId,action,selected,result.Error,applied,outcome,result.Timing,result.ErrorDetail,result.Decision.Target.X,result.Decision.Target.Y,censored));
        if(applied&&!censored&&result.Error==null&&selected!=null&&SimulationWorld.IsHallMealAction(selected.Action)&&world.SettlementGoals.Any(g=>g.ActorId==c.CreatureId&&g.TargetId==selected.TargetId&&g.Action==selected.Action))
        {
            _trips[c.CreatureId]=(selected.TargetId,c.RequestId);_travelSeen.RemoveWhere(t=>t.Actor==c.CreatureId);_arrived.Remove(c.CreatureId);
            Physical(world.Time,c.CreatureId,selected.TargetId,"goal_accepted");
        }
    }
    internal void Physical(double time,Guid? actor,Guid hall,string stage,string? resource=null,int quantity=0)
    {
        Guid? request=null;
        if(stage!="hall_food_deposited"&&actor is {} id&&_trips.TryGetValue(id,out var trip)&&trip.Hall==hall)request=trip.Request;
        if((stage is "travel" or "route_blocked")&&actor is {} traveller&&!_travelSeen.Add((traveller,stage)))return;
        if(stage=="arrived"&&request!=null&&actor is {} arrived)_arrived.Add(arrived);
        bool? arrival=stage=="goal_released"&&request!=null&&actor is {} ending?_arrived.Contains(ending):null;
        Record("physical",new HallPhysical(time,actor,hall,request,stage,resource,quantity,arrival));
        if(stage=="goal_released"&&actor is {} released){_trips.Remove(released);_travelSeen.RemoveWhere(t=>t.Actor==released);_arrived.Remove(released);}
    }
}
