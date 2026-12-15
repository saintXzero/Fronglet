using System.Numerics;
using Fronglet.Inference;
using Fronglet.Simulation;

internal static partial class HallOpportunityTraceChecks
{
    private static async Task QueueCase(Action<bool,string> check,string name,
        Action<SimulationWorld,Frong> arrange,string mode,string outcome,string? reason,int captures,int permits=1)
    {
        var w=Fixture();var actor=w.Creatures[0];var hall=w.Buildings.Single();
        hall.Stock["apple"]=1;At(actor,hall.Center,Vector2.UnitX);actor.Hunger=50;actor.Energy=90;Due(w,actor);
        arrange(w,actor);var trace=Enable(w);var provider=new NeverAdmission();
        await using var scheduler=new CognitionScheduler(provider,permits,8,5){DecisionQueued=c=>trace.Queued(w.Time,c)};
        Pass(w,scheduler);
        var observations=trace.Rows.Select(r=>r.Data).OfType<HallQueueObservation>().Where(r=>r.ActorId==actor.Id).ToArray();
        var requests=trace.Rows.Select(r=>r.Data).OfType<HallQueued>().Where(r=>r.ActorId==actor.Id).ToArray();
        check(observations is [var row]&&row.Pass==1&&row.Mode==mode&&row.Outcome==outcome&&row.Reason==reason
            &&row.Revision==actor.Revision&&row.PendingRequest==actor.PendingRequest&&row.Action==actor.Action
            &&(outcome=="skipped"?row.RequestId==null&&row.ContextRevision==null:row.RequestId!=null&&row.ContextRevision==actor.Revision)
            &&(outcome=="queued"?requests is [var q]&&q.RequestId==row.RequestId&&actor.PendingRequest==row.RequestId:requests.Length==0)
            &&trace.Rows.Count(r=>r.Data is HallOfferObservation c&&c.ActorId==actor.Id)==captures&&provider.Calls==0,
            "Hall queue actual first branch: "+name);
    }
    private static void StartPlan(SimulationWorld w,Frong actor)
    {
        if(!w.StartFoodPlan(actor.Id,w.Creatures[1].Id,actor.Position.X,actor.Position.Y))
            throw new InvalidOperationException("Queue boundary fixture could not start a real food plan.");
    }
    private static async Task QueueGateChecks(Action<bool,string> check)
    {
        await QueueCase(check,"death before held",(_,f)=>{f.IsDead=true;f.Held=true;},"actor","skipped","dead",0);
        await QueueCase(check,"held before pending",(_,f)=>{f.Held=true;f.PendingRequest=Guid.NewGuid();},"actor","skipped","held",0);
        await QueueCase(check,"death response before routine",(w,f)=>f.DeathResponse=new(w.Creatures[1].Id,"panic",w.Time+3,w.Time+24,f.Position.X,f.Position.Y),"actor","skipped","death_response",0);
        await QueueCase(check,"pending before next-decision time",(w,f)=>{f.PendingRequest=Guid.NewGuid();f.NextDecision=w.Time+2;},"ordinary","skipped","pending",0);
        await QueueCase(check,"not due before sleeping",(w,f)=>{f.NextDecision=w.Time+2;f.Action="sleep";},"ordinary","skipped","not_due",0);
        await QueueCase(check,"sleeping while due",(_,f)=>f.Action="sleep","ordinary","skipped","sleeping",0);
        await QueueCase(check,"eating above five hunger",(_,f)=>{f.Action="eat";f.Hunger=5.01f;},"ordinary","skipped","eating",0);
        await QueueCase(check,"eating at five hunger can decide",(_,f)=>{f.Action="eat";f.Hunger=5;},"ordinary","queued",null,1);
        await QueueCase(check,"exploring below sixty-five hunger",(_,f)=>{f.Action="explore";f.Hunger=64.99f;f.Route.Add(f.Position);},"ordinary","skipped","exploring",0);
        await QueueCase(check,"exploring at sixty-five hunger can decide",(_,f)=>{f.Action="explore";f.Hunger=65;f.Route.Add(f.Position);},"ordinary","queued",null,1);
        await QueueCase(check,"physical work before pending",(_,f)=>{f.Action="craft";f.PendingRequest=Guid.NewGuid();},"physical_task","skipped","working_or_friend_visit",0);
        await QueueCase(check,"protected food plan below urgent hunger",(w,f)=>{StartPlan(w,f);f.Hunger=84.99f;},"personal_task","skipped","protected_personal_task",0);
        await QueueCase(check,"urgent food plan pauses before capturing",(w,f)=>{StartPlan(w,f);f.Hunger=85;},"ordinary","queued",null,1);
        await QueueCase(check,"meditation rejected with one permit",(w,f)=>f.NextMeditation=w.Time-1,"meditation","not_admitted",null,1);
        await QueueCase(check,"meditation queued with two permits",(w,f)=>f.NextMeditation=w.Time-1,"meditation","queued",null,1,2);
        await ConversationQueueChecks(check);
    }
    private static async Task ConversationQueueChecks(Action<bool,string> check)
    {
        var w=P2ConversationRun.MakeWorld("off","free-pair");var session=w.Conversations.Single();Due(w);
        var speaker=w.Creatures.Single(f=>f.Id==session.NextSpeakerId);
        var listener=w.Creatures.Single(f=>f.Id!=speaker.Id);var trace=Enable(w);var provider=new NeverAdmission();
        await using(var scheduler=new CognitionScheduler(provider,1,8,5){DecisionQueued=c=>trace.Queued(w.Time,c)})
        {
            Pass(w,scheduler);var rows=trace.Rows.Select(r=>r.Data).OfType<HallQueueObservation>().ToArray();
            check(rows.Single(r=>r.ActorId==speaker.Id) is {Mode:"conversation",Outcome:"queued"} accepted
                &&accepted.RequestId==session.ReservedRequestId
                &&rows.Single(r=>r.ActorId==listener.Id) is {Mode:"conversation",Outcome:"skipped",Reason:"conversation_not_ready_or_pending"}
                &&trace.Rows.Select(r=>r.Data).OfType<HallQueued>().Single().Conversation&&provider.Calls==0,
                "Hall queue observes the real ready speaker and listener skip without queuing a listener");
        }
        // A normally delivered opening creates summaries only when the real
        // conversation closes; do not inject private reflection jobs.
        w.CancelCognition();w.LeaveConversation(speaker.Id);Due(w);trace=Enable(w);provider=new NeverAdmission();
        await using(var scheduler=new CognitionScheduler(provider,1,8,5){DecisionQueued=c=>trace.Queued(w.Time,c)})
        {
            Pass(w,scheduler);var summaries=trace.Rows.Select(r=>r.Data).OfType<HallQueued>().ToArray();
            var observations=trace.Rows.Select(r=>r.Data).OfType<HallQueueObservation>().ToArray();
            check(summaries.Length==2&&summaries.All(q=>q.Summary)
                &&observations.Length==2&&observations.All(r=>r.Mode=="summary"&&r.Outcome=="queued"&&summaries.Any(q=>q.RequestId==r.RequestId))
                &&!trace.Rows.Any(r=>r.Data is HallOfferObservation)&&provider.Calls==0,
                "Hall queue records actual delivered-conversation summaries separately from settlement captures");
        }
    }
}
