using System.Diagnostics;
using System.Net;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Fronglet.Inference;
using Fronglet.Simulation;

internal static partial class HallOpportunityTraceChecks
{
    private static SimulationWorld Fixture()=>HallProvisioningChecks.Fixture();
    private static void At(Frong f,Vector2 point,Vector2 facing)
    {f.Position=f.PreviousPosition=f.Target=point;f.FacingDirection=facing;f.FaceTarget=null;f.Velocity=Vector2.Zero;f.Route.Clear();f.Action="wait";}
    private static void Due(SimulationWorld w,Frong? only=null)
    {foreach(var f in w.Creatures){f.NextDecision=only==null||f==only?w.Time:w.Time+1000;f.NextMeditation=w.Time+1000;f.NextSocialTime=w.Time+1000;}}
    private static HallOpportunityTrace Enable(SimulationWorld w,int capacity=65536)=>w.HallOpportunityDiagnostics=new(capacity);
    private static HallOfferObservation Observe(SimulationWorld w,Frong f)
    {w.GetSettlementOffers(f);return w.HallOpportunityDiagnostics!.Rows.Select(r=>r.Data).OfType<HallOfferObservation>().Last();}
    private static HallGateObservation Gate(HallOfferObservation c,BuildingState hall)=>c.Halls.Single(h=>h.HallId==hall.Id);
    private static bool Meal(HallOfferObservation c,Guid hall)=>c.Offers.Any(o=>o.Action=="eat_hall"&&o.TargetId==hall);
    private static void Pass(SimulationWorld w,CognitionScheduler s)
    {
        var trace=w.HallOpportunityDiagnostics;
        if(trace==null){w.QueueDecisions(s);return;}
        trace.BeginPass();try{w.SampleHallOpportunityWindow();w.QueueDecisions(s);}finally{trace.EndPass();}
    }
    private static void GateChecks(Action<bool,string> check)
    {
        var w=Fixture();var hall=w.Buildings.Single();var actor=w.Creatures[1];Enable(w);hall.Stock["apple"]=2;At(actor,hall.Center,Vector2.UnitX);
        actor.Hunger=35;var c=Observe(w,actor);check(c.Hungry==false&&Gate(c,hall).StockTest==null&&!Meal(c,hall.Id),"Hall trace hunger exactly 35 stops before stock predicate");
        actor.Hunger=35.01f;c=Observe(w,actor);check(c.Hungry==true&&Gate(c,hall).Visible==true&&Gate(c,hall).Reachable==true&&Gate(c,hall).RetainedRank==1&&Gate(c,hall).StockTest==true&&Meal(c,hall.Id),"Hall trace hunger >35 observes real visible reachable stocked meal offer");
        actor.Held=true;c=Observe(w,actor);check(c.BlockedBy=="held"&&c.Halls.Count==0&&c.Hungry==null&&!Meal(c,hall.Id),"Hall trace unvisited early gates remain unknown");actor.Held=false;
        var donor=w.Creatures[0];donor.Hunger=50;donor.FaceTarget=null;donor.FacingDirection=Vector2.Normalize(donor.Position-hall.Center);c=Observe(w,donor);
        check(Gate(c,hall).Visible==false&&Gate(c,hall).Reachable==null&&Gate(c,hall).StockTest==null&&!Meal(c,hall.Id),"Hall trace invisible hall does not evaluate route or stock");
        // Remove the destination plot in this isolated, unsaved gate fixture.
        w.Terrain.Plots.Remove(PlotTerrain.At(hall.Center));c=Observe(w,actor);
        check(Gate(c,hall).Visible==true&&Gate(c,hall).Reachable==false&&Gate(c,hall).RetainedRank==null&&Gate(c,hall).StockTest==null&&!Meal(c,hall.Id),"Hall trace real route failure is distinct from invisibility");

        w=SettlementFixture.Create(new(){Mode="mock",Seed=4317,InitialPopulation=2,StartingHunger=50,StartingEnergy=100,DayLengthSeconds=3600});
        w.Props.Clear();w.Buildings.Clear();actor=w.Creatures[0];At(actor,actor.Position,Vector2.UnitY);actor.Hunger=50;Enable(w);
        // Four nonoverlapping dry footprints in the fixture's wide clearing.
        foreach(var offset in new[]{new Vector2(0,20),new Vector2(-60,80),new Vector2(0,80),new Vector2(60,80)})
        {var b=new BuildingState(Guid.NewGuid(),"town_hall",actor.Position+offset-new Vector2(20,20));b.Stock["apple"]=1;w.Buildings.Add(b);}
        c=Observe(w,actor);var selected=c.Offers.Single(o=>o.Action=="eat_hall");
        check(c.Halls.Count==4&&c.Halls.All(g=>g.Visible==true&&g.Reachable==true)&&c.Halls.Count(g=>g.RetainedRank==null)==1&&c.Halls.Count(g=>g.StockTest==true)==1&&c.Halls.Single(g=>g.HallId==selected.TargetId).RetainedRank==1,"Hall trace observes top-three exclusion and first-stocked short circuit without ranking again");

        w=Fixture();hall=w.Buildings.Single();actor=w.Creatures[0];At(actor,hall.Center,Vector2.UnitX);hall.Stock["apple"]=1;Enable(w);
        check(w.StartFoodPlan(actor.Id,w.Creatures[1].Id,hall.Center.X,hall.Center.Y),"Hall trace commitment fixture starts real personal plan");
        actor.Hunger=84.99f;c=Observe(w,actor);check(c.Commitment=="personal_plan"&&c.Urgent==false&&c.BlockedBy=="commitment"&&Gate(c,hall).StockTest==true&&!Meal(c,hall.Id),"Hall trace observes committed actor meal suppression below 85");
        actor.Hunger=85;c=Observe(w,actor);check(c.Commitment=="personal_plan"&&c.Urgent==true&&Meal(c,hall.Id),"Hall trace observes urgent commitment override at 85");
    }
    private sealed class NeverAdmission:IInferenceProvider,IModelAdmission
    {
        public string Label=>"No admission fixture";
        public int Calls;
        public bool ModelAvailable(DecisionContext c)=>false;
        public IDisposable? TryReserveModel(DecisionContext c)=>null;
        public Task<Decision> DecideReservedAsync(DecisionContext c,CancellationToken t)=>DecideAsync(c,t);
        public Task<Decision> DecideAsync(DecisionContext c,CancellationToken t){Interlocked.Increment(ref Calls);throw new InvalidOperationException("Blocked provider must not run.");}
    }
    private static async Task QueueChecks(Action<bool,string> check)
    {
        var w=Fixture();var hall=w.Buildings.Single();hall.Stock["apple"]=2;foreach(var f in w.Creatures){At(f,hall.Center,Vector2.UnitX);f.Hunger=50;}Due(w);
        var trace=Enable(w);var provider=new NeverAdmission();
        await using(var scheduler=new CognitionScheduler(provider,1,1,5){DecisionQueued=c=>trace.Queued(w.Time,c)})
        {
            Pass(w,scheduler);var queued=trace.Rows.Select(r=>r.Data).OfType<HallQueued>().Single();
            var captures=trace.Rows.Select(r=>r.Data).OfType<HallOfferObservation>().ToArray();
            check(captures.Length==3&&captures.All(c=>Meal(c,hall.Id))&&queued.CaptureId!=null&&w.Creatures.Count(f=>f.PendingRequest!=null)==1&&provider.Calls==0,"Hall trace real full queue leaves captured offers without successful admission, never model refusals");
            var decisions=trace.Rows.Select(r=>r.Data).OfType<HallQueueObservation>().ToArray();
            check(decisions.Length==3&&decisions.Count(r=>r.Outcome=="queued"&&r.RequestId==queued.RequestId)==1
                &&decisions.Count(r=>r.Outcome=="not_admitted"&&r.RequestId!=null&&r.PendingRequest==null)==2
                &&decisions.All(r=>r.Mode=="ordinary"&&r.Reason==null&&r.ContextRevision==r.Revision),
                "Hall queue observes every actual admission attempt and its exact request ID");
            Pass(w,scheduler);var samples=trace.Rows.Select(r=>r.Data).OfType<HallActorSample>().Where(s=>s.Pass==2&&s.ActorId==queued.ActorId).ToArray();
            check(samples.Single().PendingRequest==queued.RequestId&&!trace.Rows.Select(r=>r.Data).OfType<HallOfferObservation>().Any(c=>c.Pass==2&&c.ActorId==queued.ActorId),"Hall trace pending actor has stocked sample but no settlement capture on next queue pass");
            var pending=trace.Rows.Select(r=>r.Data).OfType<HallQueueObservation>().Single(r=>r.Pass==2&&r.ActorId==queued.ActorId);
            check(pending is {Mode:"ordinary",Outcome:"skipped",Reason:"pending",RequestId:null}&&pending.PendingRequest==queued.RequestId,
                "Hall queue pending skip points to the existing request without inventing another attempt");
            using var report=JsonDocument.Parse(JsonSerializer.Serialize(HallOpportunityReport.Build(trace.Rows,w.Time)));
            var funnels=report.RootElement.GetProperty("funnels").EnumerateArray().ToArray();
            check(funnels.Sum(f=>f.GetProperty("offerQueueUnknownOrRejected").GetInt32())>=2&&funnels.Sum(f=>f.GetProperty("pendingWithoutObservedSettlementCapture").GetInt32())==1,"Hall trace report keeps missing queue admissions and pending/no-capture stages separate");
            check(funnels.Sum(f=>f.GetProperty("observedQueueDecisions").GetInt32())==6
                &&funnels.Sum(f=>f.GetProperty("observedQueueAccepted").GetInt32())==1
                &&funnels.Sum(f=>f.GetProperty("observedQueueRejections").GetInt32())==4
                &&funnels.Sum(f=>f.GetProperty("unobservedQueuePasses").GetInt32())==0
                &&funnels.Sum(f=>f.GetProperty("observedQueueSkips").TryGetProperty("pending",out var n)?n.GetInt32():0)==1,
                "Hall queue funnel separates observed admission, rejection and pending skips in stocked windows");
            var legacyRows=trace.Rows.Where(r=>r.Data is not HallQueueObservation).ToArray();
            using var legacyReport=JsonDocument.Parse(JsonSerializer.Serialize(HallOpportunityReport.Build(legacyRows,w.Time)));
            var legacy=legacyReport.RootElement.GetProperty("funnels").EnumerateArray().ToArray();
            check(legacy.Sum(f=>f.GetProperty("unobservedQueuePasses").GetInt32())==6
                &&legacy.All(f=>f.GetProperty("observedQueueDecisions").GetInt32()==0
                    &&!f.GetProperty("observedQueueSkips").EnumerateObject().Any()),
                "Hall queue missing historical observations stay unknown rather than reconstructing skip predicates");
        }
        w=Fixture();trace=Enable(w);var a=w.Creatures[1];provider=new NeverAdmission();
        await using(var scheduler=new CognitionScheduler(provider,1,2,5){DecisionQueued=c=>trace.Queued(w.Time,c)})
        {
            trace.BeginPass();var first=w.Capture(a);check(scheduler.TryEnqueue(first),"Hall trace ambiguity fixture queues one actual request");w.Capture(a);trace.EndPass();
            var row=trace.Rows.Select(r=>r.Data).OfType<HallQueued>().Single();check(row.CaptureId==null&&row.Correlation=="ambiguous","Hall trace refuses ambiguous same-pass actor/revision join even when duplicate capture follows queue callback");
        }
    }
    private sealed class Transport(string choice,bool fail):HttpMessageHandler
    {
        public int Calls;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            Interlocked.Increment(ref Calls);if(fail)throw new HttpRequestException("isolated scripted dispatch failure");
            using var body=JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));var root=body.RootElement;
            string action=choice;
            if(choice is "meal" or "provision" or "check" or "witness_check" or "parcel")
            {
                string prompt=string.Join("\n",root.GetProperty("messages").EnumerateArray().Select(m=>m.GetProperty("content").GetString()));
                var match=Regex.Match(prompt,choice=="witness_check"?@"(?m)^settle\d+(?=: "+Regex.Escape(SimulationWorld.HallCheckLabel(new(0,"mushroom",false)))+@"\r?$)":choice=="parcel"?@"(?m)^settle\d+(?=: Visit a hall I know; if its store needs food, leave up to 1 of my mushroom and keep at least one\r?$)":choice=="check"?@"(?m)^settle\d+(?=: Check a remembered hall \(food unknown\); eat one portion only if food is there and I am still hungry\r?$)":choice=="meal"?@"(?m)^settle\d+(?=: Eat from the nearby hall's finite food store\r?$)":@"(?m)^settle\d+(?=: Gather [0-9]+ [^\r\n]+ and bring food to the nearby hall; its store is low\r?$)");
                if(!match.Success)throw new InvalidOperationException("Actual dispatched hall label missing.");action=match.Value;
            }
            return new(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(new{model=root.GetProperty("model").GetString(),choices=new[]{new{finish_reason="stop",message=new{content=JsonSerializer.Serialize(new{action})}}}}),Encoding.UTF8,"application/json")};
        }
    }
    internal static async Task<HallResult> OneAsync(SimulationWorld w,Frong actor,string choice,bool fail=false,bool stale=false)
    {
        Due(w,actor);var trace=w.HallOpportunityDiagnostics!;
        using var transport=new Transport(choice,fail);using var http=new HttpClient(transport);
        ModelProfile[] profiles=[new(){RegistryId="ground-default",ApiModelId="hall-ground",Endpoint="http://127.0.0.1:9999/v1",ContextLength=4096,MaxOutputTokens=120,RequestTimeoutSeconds=2,ConcurrencyLimit=1,ResponseMode="schema"},new(){RegistryId="sun-default",ApiModelId="hall-sun",Endpoint="http://127.0.0.1:9999/v1",ContextLength=4096,MaxOutputTokens=120,RequestTimeoutSeconds=2,ConcurrencyLimit=1,ResponseMode="schema"}];
        var provider=new LocalInferenceProvider(profiles,http){EvaluationTrace=a=>trace.Record("http_attempt",a)};
        await using var scheduler=new CognitionScheduler(provider,2,8,5){DecisionQueued=c=>trace.Queued(w.Time,c)};
        Pass(w,scheduler);DecisionResult? result=null;var clock=Stopwatch.StartNew();while(!scheduler.TryTake(out result)&&clock.Elapsed.TotalSeconds<5)await Task.Delay(2);
        if(result==null||result.Context.CreatureId!=actor.Id)throw new InvalidOperationException("Single-actor hall fixture did not produce the expected result.");
        if(stale)actor.Revision++;
        bool applied=w.Apply(result);trace.Result(w,result,applied);
        return trace.Rows.Select(r=>r.Data).OfType<HallResult>().Last();
    }
    private static void UntilReleased(SimulationWorld w,Frong actor)
    {for(int i=0;i<4000&&w.SettlementGoals.Any(g=>g.ActorId==actor.Id);i++)w.Step(.05f);}
    private static async Task OutcomeChecks(Action<bool,string> check)
    {
        var w=Fixture();var hall=w.Buildings.Single();var actor=w.Creatures[1];At(actor,hall.Center,Vector2.UnitX);actor.Hunger=50;hall.Stock["apple"]=1;var trace=Enable(w);
        var r=await OneAsync(w,actor,"wait",fail:true);check(r.Error=="ConnectionFailed"&&!r.Applied&&trace.Rows.Select(x=>x.Data).OfType<PromptAttempt>().Any(a=>a.RequestId==r.RequestId&&a.WasDispatched&&a.Outcome=="ConnectionFailed"),"Hall trace records actual dispatch failure without attributing a choice");
        r=await OneAsync(w,actor,"wait");var q=trace.Rows.Select(x=>x.Data).OfType<HallQueued>().Single(q=>q.RequestId==r.RequestId);var attempt=trace.Rows.Select(x=>x.Data).OfType<PromptAttempt>().Single(a=>a.RequestId==r.RequestId);var offered=q.Offers??throw new InvalidOperationException("Queued meal fixture has no offers.");int index=offered.ToList().FindIndex(o=>o.Action=="eat_hall");
        check(index>=0&&HallOpportunityReport.Exposure(attempt,index,offered[index].Label)==(true,true)&&attempt.Outcome=="validated"&&r.Action=="wait"&&r.Applied&&r.Selected==null,"Hall trace verifies real prompt label and schema enum, distinguishes valid alternative action from refusal");
        r=await OneAsync(w,actor,"meal",stale:true);check(r.Selected?.Action=="eat_hall"&&!r.Applied&&r.CognitionOutcome=="stale_actor_revision"&&hall.Stock["apple"]==1,"Hall trace stale applied revision rejects a validated meal choice without debit");
        using(var report=JsonDocument.Parse(JsonSerializer.Serialize(HallOpportunityReport.Build(trace.Rows,w.Time))))
        {
            var f=report.RootElement.GetProperty("funnels").EnumerateArray().Single(f=>f.GetProperty("actorId").GetGuid()==actor.Id);var outcomes=f.GetProperty("resultOutcomes");
            check(outcomes.GetProperty("request_failed_after_dispatch").GetInt32()==1&&outcomes.GetProperty("validated_alternative_applied").GetInt32()==1&&outcomes.GetProperty("stale_application").GetInt32()==1,"Hall trace report separates failed, alternative and stale outcomes");
            check(report.RootElement.GetProperty("inputTokens").GetProperty("reportedSubtotal").ValueKind==JsonValueKind.Null,"Hall trace missing token telemetry stays unknown");
        }
        // The travelling actor has a real offer and goal; another resident removes
        // the one portion through the normal transfer API before arrival.
        w=Fixture();hall=w.Buildings.Single();actor=w.Creatures[0];actor.Hunger=50;actor.FacingDirection=Vector2.Normalize(hall.Center-actor.Position);actor.FaceTarget=null;hall.Stock["apple"]=1;trace=Enable(w);
        r=await OneAsync(w,actor,"meal");check(r.Applied&&r.Selected?.Action=="eat_hall","Hall trace depleted-arrival fixture starts actual meal goal");
        check(w.TakeStoredItem(w.Creatures[1].Id,hall.Id,"apple"),"Hall trace competing resident physically withdraws remaining portion");UntilReleased(w,actor);
        var physical=trace.Rows.Select(x=>x.Data).OfType<HallPhysical>().Where(p=>p.RequestId==r.RequestId).ToArray();
        check(physical.Any(p=>p.Stage=="travel")&&physical.Any(p=>p.Stage=="arrived")&&physical.Any(p=>p.Stage=="arrived_depleted")&&physical.Any(p=>p.Stage=="goal_released")&&!physical.Any(p=>p.Stage=="hall_meal"),"Hall trace actual travel and depleted arrival are not rejected decisions or meal debits");

        w=Fixture();hall=w.Buildings.Single();var donor=w.Creatures[0];actor=w.Creatures[1];trace=Enable(w);double initial=w.FoodSupplyForDiagnostics();
        At(donor,w.Foods.Single().Position,Vector2.UnitX);check(w.TakeFood(donor.Id,w.Foods.Single().Id,2),"Hall trace finite donor collects two existing portions");At(donor,hall.Center,Vector2.UnitX);
        check(w.DepositItem(donor.Id,hall.Id,"mushroom",2),"Hall trace observes real finite hall deposit");At(actor,hall.Center,Vector2.UnitX);actor.Hunger=50;
        var beneficiary=await OneAsync(w,actor,"meal");UntilReleased(w,actor);donor.Hunger=50;var self=await OneAsync(w,donor,"meal");UntilReleased(w,donor);
        physical=trace.Rows.Select(x=>x.Data).OfType<HallPhysical>().ToArray();
        check(beneficiary.Applied&&self.Applied&&physical.Count(p=>p.Stage=="hall_meal"&&p.RequestId==beneficiary.RequestId)==1&&physical.Count(p=>p.Stage=="hall_meal"&&p.RequestId==self.RequestId)==1&&hall.Stock.GetValueOrDefault("mushroom")==0&&Math.Abs(initial+w.FoodProducedForDiagnostics-w.FoodConsumedForDiagnostics-w.FoodSupplyForDiagnostics())<.001,"Hall trace joins two real request-linked meal debits and conserves food");
        using(var report=JsonDocument.Parse(JsonSerializer.Serialize(HallOpportunityReport.Build(trace.Rows,w.Time))))
            check(report.RootElement.GetProperty("strictNoncontributorBeneficiaries").EnumerateArray().Select(v=>v.GetGuid()).SequenceEqual(new[]{actor.Id}),"Hall trace excludes contributor's own meal from strict noncontributor beneficiaries");
        using(var partial=JsonDocument.Parse(JsonSerializer.Serialize(HallOpportunityReport.Build(trace.Rows,w.Time,false))))
            check(partial.RootElement.GetProperty("strictNoncontributorBeneficiaries").ValueKind==JsonValueKind.Null,"Hall trace incomplete evidence cannot classify beneficiaries");
    }
    private sealed class Script(Guid donor,Guid beneficiary):IInferenceProvider
    {
        public string Label=>"Frozen hall parity script";public int Calls;
        public Task<Decision> DecideAsync(DecisionContext c,CancellationToken t)
        {
            Interlocked.Increment(ref Calls);string kind=c.CreatureId==donor?"provision_hall":c.CreatureId==beneficiary?"eat_hall":"";
            int index=c.SettlementOffers?.ToList().FindIndex(o=>o.Action==kind)??-1;
            return Task.FromResult(new Decision(index<0?"wait":"settle"+index,c.Position,"Frozen hall parity script"));
        }
    }
    private sealed record ParityResult(string Contexts,string Results,string Events,string State,int Calls,int Queued,int Captures,ulong RandomState,long Routes,double Supply,double Consumed,double Produced,int Meals,bool TraceComplete);
    // World and actor/hall identities from the frozen snapshot are never masked.
    // New GUIDs from actual domain operations (plan/event IDs) are canonicalized
    // by first occurrence while preserving all cross-references and other bytes.
    private static string Canonical(string json,HashSet<string> frozen)
    {
        var map=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        return Regex.Replace(json,@"(?i)\b[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\b",m=>
        {if(frozen.Contains(m.Value))return m.Value;if(!map.TryGetValue(m.Value,out var id))map[m.Value]=id="new-guid-"+map.Count;return id;});
    }
    private static async Task<ParityResult> ParityArm(WorldSave frozen,HashSet<string> ids,bool enabled,HallFrozenInput? exact=null)
    {
        var w=exact?.Restore()??WorldSnapshots.Restore(frozen);if(exact==null)foreach(var f in w.Creatures){f.NextDecision=w.Time;f.NextMeditation=w.Time+1000;f.NextSocialTime=w.Time+1000;}
        var trace=enabled?Enable(w):null;var provider=new Script(w.Creatures[0].Id,w.Creatures[1].Id);var contexts=new List<DecisionContext>();var chosen=new List<object>();var passContexts=new List<DecisionContext>();
        await using(var scheduler=new CognitionScheduler(provider,2,8,5){DecisionQueued=c=>{contexts.Add(c);passContexts.Add(c);trace?.Queued(w.Time,c);}})
        {
            for(int i=0;i<1800&&w.SettlementEventCounts.GetValueOrDefault("hall_meal")==0;i++)
            {
                passContexts.Clear();Pass(w,scheduler);var results=new Dictionary<Guid,DecisionResult>();var watch=Stopwatch.StartNew();
                while(results.Count<passContexts.Count&&watch.Elapsed.TotalSeconds<5)
                {while(scheduler.TryTake(out var result))results.Add(result!.Context.RequestId,result);if(results.Count<passContexts.Count)await Task.Delay(2);}
                if(results.Count!=passContexts.Count)throw new InvalidOperationException("Frozen parity request did not complete.");
                // Freeze application order, not provider thread completion order.
                foreach(var c in passContexts)
                {
                    var d=results[c.RequestId];bool applied=w.Apply(d);trace?.Result(w,d,applied);chosen.Add(new{c.CreatureId,c.Revision,action=d.Decision.Action,d.Decision.Target.X,d.Decision.Target.Y,applied,d.Error});
                }
                w.Step(.05f);
            }
        }
        string state=Canonical(JsonSerializer.Serialize(WorldSnapshots.Capture(w)),ids);
        return new(JsonSerializer.Serialize(contexts.Select(c=>new{c.CreatureId,c.Revision,c.SettlementOffers,exploreX=c.ExploreTarget.X,exploreY=c.ExploreTarget.Y,c.Hunger,c.Energy,c.ConversationMode,c.SummaryMode,c.MeditationMode})),JsonSerializer.Serialize(chosen),JsonSerializer.Serialize(w.RecentSettlementEvents),state,provider.Calls,contexts.Count,trace?.Rows.Count(r=>r.Data is HallOfferObservation)??0,w.RandomState,w.WorkRouteSearches,w.FoodSupplyForDiagnostics(),w.FoodConsumedForDiagnostics,w.FoodProducedForDiagnostics,(int)w.SettlementEventCounts.GetValueOrDefault("hall_meal"),trace?.Complete??true);
    }
    private static async Task ParityChecks(Action<bool,string> check)
    {
        var frozen=WorldSnapshots.Capture(Fixture());var ids=Regex.Matches(JsonSerializer.Serialize(frozen),@"(?i)\b[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\b").Select(m=>m.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var off=await ParityArm(frozen,ids,false);var on=await ParityArm(frozen,ids,true);
        check(off.Meals>0&&on.Meals==off.Meals&&off.Contexts==on.Contexts&&off.Results==on.Results&&off.Events==on.Events,"Hall trace off/on frozen script preserves actual offered/chosen order, targets, apply outcomes and settlement event sequence");
        check(off.State==on.State&&off.RandomState==on.RandomState&&off.Routes==on.Routes&&off.Supply==on.Supply&&off.Consumed==on.Consumed&&off.Produced==on.Produced,"Hall trace off/on frozen script preserves normalized full save, RNG, route work and food balance");
        check(off.Calls==off.Queued&&on.Calls==on.Queued&&off.Calls==on.Calls&&off.Captures==0&&on.Captures==on.Queued&&on.TraceComplete,"Hall trace off/on frozen script has no extra Capture/requests and complete trace");
        check(!on.State.Contains("HallOpportunityDiagnostics",StringComparison.Ordinal)&&WorldSnapshots.Restore(frozen).HallOpportunityDiagnostics==null,"Hall trace is transient and absent from world saves/reload");
    }
    internal static async Task<bool> ReplayParityAsync(HallFrozenInput input,Action<object> report)
    {
        var ids=Regex.Matches(JsonSerializer.Serialize(input.Snapshot),@"(?i)\b[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\b").Select(m=>m.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var off=await ParityArm(input.Snapshot,ids,false,input);var on=await ParityArm(input.Snapshot,ids,true,input);
        bool equal=off.Contexts==on.Contexts&&off.Results==on.Results&&off.Events==on.Events&&off.State==on.State&&off.RandomState==on.RandomState&&off.Routes==on.Routes&&off.Supply==on.Supply&&off.Consumed==on.Consumed&&off.Produced==on.Produced&&off.Meals==on.Meals&&off.Calls==on.Calls&&off.Calls==off.Queued&&on.Calls==on.Queued&&on.TraceComplete;
        report(new{input.Case,input.Seed,input.Variant,parity=equal,off.Calls,off.Meals,off.Supply,off.Consumed,off.Produced,on.TraceComplete,note="Deterministic scripted trace parity only, up to 90 simulated seconds; no model acceptance. A meal is not required for parity."});return equal;
    }
    internal static async Task KnownHallTraceChecks(Action<bool,string> check)
    {
        var(w,actor,hall)=HallKnowledgeChecks.Known();var trace=Enable(w);double initial=w.FoodSupplyForDiagnostics();
        HallKnowledgeChecks.Deposit(w,w.Creatures[1],hall);
        var alternative=await OneAsync(w,actor,"wait");
        var selected=await OneAsync(w,actor,"check");
        check(alternative.Applied&&alternative.Selected==null&&selected.Applied&&selected.Selected?.Action=="check_hall"&&hall.Stock["mushroom"]==1,
            "Known hall loopback dispatch validates actual remembered option and a legitimate alternative with no remote debit");
        UntilReleased(w,actor);
        using var report=JsonDocument.Parse(JsonSerializer.Serialize(HallOpportunityReport.Build(trace.Rows,w.Time)));
        var root=report.RootElement;var funnel=root.GetProperty("funnels").EnumerateArray().Single(x=>x.GetProperty("actorId").GetGuid()==actor.Id);
        var outcomes=funnel.GetProperty("resultOutcomes");
        check(funnel.GetProperty("rememberedUnknownStockOffers").GetInt32()==2&&funnel.GetProperty("visibleStockOffers").GetInt32()==0&&
            outcomes.GetProperty("validated_alternative_applied").GetInt32()==1&&outcomes.GetProperty("meal_goal_applied").GetInt32()==1,
            "Known hall trace separately classifies remembered unknown-stock options and validated alternatives");
        check(root.GetProperty("strictNoncontributorBeneficiaries").EnumerateArray().Single().GetGuid()==actor.Id&&
            root.GetProperty("noncontributorMealDebits").GetInt32()==1&&root.GetProperty("observedVoluntaryChainBeneficiaries").GetArrayLength()==0&&
            Math.Abs(initial+w.FoodProducedForDiagnostics-w.FoodConsumedForDiagnostics-w.FoodSupplyForDiagnostics())<.001,
            "Known hall trace links actual noncontributor meal but does not mislabel scripted deposit as a voluntary model chain");
        var trip=trace.Rows.Select(r=>r.Data).OfType<HallPhysical>().Where(p=>p.RequestId==selected.RequestId).ToArray();
        check(trip.Any(p=>p.Stage=="goal_accepted")&&trip.Any(p=>p.Stage=="arrived")&&trip.Any(p=>p.Stage=="hall_meal"&&p.Quantity==1)&&trip.Any(p=>p.Stage=="goal_released"),
            "Known hall check selected request is correlated through physical arrival, debit and release");
    }

    internal static async Task MatrixChainChecks(Action<bool,string> check)
    {
        var w=Fixture();var donor=w.Creatures[0];var eater=w.Creatures[1];var hall=w.Buildings.Single();var trace=Enable(w);double initial=w.FoodSupplyForDiagnostics();
        var provision=await OneAsync(w,donor,"provision");check(provision.Applied&&provision.Selected?.Action=="provision_hall","Hall matrix loopback validates an actual offered provision through the production scheduler and Apply");
        for(int i=0;i<3600&&(w.HallProvisionFor(donor.Id)?.Status is "active" or "paused");i++)w.Step(.05f);
        check(w.HallProvisionFor(donor.Id)?.Status=="completed"&&hall.Stock.GetValueOrDefault("mushroom")>0,"Hall matrix loopback completes actual finite deposit before beneficiary request");
        At(eater,hall.Center,Vector2.UnitX);eater.Hunger=50;var meal=await OneAsync(w,eater,"meal");UntilReleased(w,eater);
        using var report=JsonDocument.Parse(JsonSerializer.Serialize(HallOpportunityReport.Build(trace.Rows,w.Time,trace.Complete)));
        check(meal.Applied&&report.RootElement.GetProperty("observedVoluntaryChainBeneficiaries").EnumerateArray().Select(v=>v.GetGuid()).SequenceEqual(new[]{eater.Id})&&Math.Abs(initial+w.FoodProducedForDiagnostics-w.FoodConsumedForDiagnostics-w.FoodSupplyForDiagnostics())<.001,"Hall matrix loopback records a complete selected provision/meal chain and conserved food; scripted not live evidence");
        using var censored=JsonDocument.Parse(JsonSerializer.Serialize(HallOpportunityReport.Build(trace.Rows.Where(r=>r.Data is not PromptAttempt).ToArray(),w.Time)));
        check(censored.RootElement.GetProperty("observedVoluntaryChainBeneficiaries").GetArrayLength()==0&&censored.RootElement.GetProperty("physicalBeneficiariesWithoutVerifiedVoluntaryChain").EnumerateArray().Select(v=>v.GetGuid()).SequenceEqual(new[]{eater.Id}),"Hall matrix missing actual dispatch/validation evidence cannot upgrade physical beneficiary into a model-selected chain");
    }
    private static void BoundsChecks(Action<bool,string> check)
    {
        var w=Fixture();var f=w.Creatures[0];f.Held=true;var before=JsonSerializer.Serialize(WorldSnapshots.Capture(w));
        for(int i=0;i<20;i++)w.GetSettlementOffers(f);long start=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<1000;i++)w.GetSettlementOffers(f);long off=GC.GetAllocatedBytesForCurrentThread()-start;
        check(w.HallOpportunityDiagnostics==null&&JsonSerializer.Serialize(WorldSnapshots.Capture(w))==before,"Hall trace disabled path does not allocate diagnostic records or modify held fixture state");
        var trace=Enable(w,2);start=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<1000;i++)w.GetSettlementOffers(f);long on=GC.GetAllocatedBytesForCurrentThread()-start;
        check(off<on&&trace.Rows.Count==2&&trace.Attempted==1000&&trace.Dropped==998&&!trace.Complete&&trace.Rows.Select(r=>r.Sequence).SequenceEqual(new long[]{1,2}),"Hall trace disabled allocation probe and bounded overflow are explicit (not an FPS benchmark)");
        bool failed=false;try{HallOpportunityReport.WriteRows(trace.Rows,_=>throw new IOException("fixture sink failure"));}catch(IOException){failed=true;}
        check(failed,"Hall trace sink failure propagates from private writer, not a gameplay fallback");
        w=Fixture();double total=w.FoodSupplyForDiagnostics();w.Inventory["apple"]=3;var restaurant=new BuildingState(Guid.NewGuid(),"restaurant",w.Buildings.Single().Position);restaurant.Stock["apple"]=3;w.Buildings.Add(restaurant);
        check(Math.Abs(w.FoodSupplyForDiagnostics()-total-3)<.001,"Hall trace accounting does not double-count nonhall stock already in shared aggregate inventory");
    }
    public static async Task RunAsync(Action<bool,string> check)
    {GateChecks(check);await QueueChecks(check);await QueueGateChecks(check);await OutcomeChecks(check);await ParityChecks(check);BoundsChecks(check);}
}
