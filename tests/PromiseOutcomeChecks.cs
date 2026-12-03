using System.Numerics;
using Fronglet.Inference;
using Fronglet.Simulation;
internal static class PromiseOutcomeChecks
{
    public static void Run(Action<bool,string> check)
    {
        SimulationWorld Fixture()
        {
            var w=new SimulationWorld(new(){InitialPopulation=2,StartingHunger=35,StartingEnergy=90});w.Foods.Clear();w.Props.Clear();
            var a=w.Creatures[0];var b=w.Creatures[1];a.Position=a.PreviousPosition=a.Target=w.FindLand(new(760,490));b.Position=b.PreviousPosition=b.Target=w.FindLand(a.Position+new Vector2(40,0));a.FacingDirection=Vector2.UnitX;b.FacingDirection=-Vector2.UnitX;
            w.PlaceFood(w.FindLand(a.Position+new Vector2(60,0)),"berries");if(!w.StartFoodPlan(a.Id,b.Id,b.Position.X,b.Position.Y))throw new Exception("Promise fixture could not start.");
            for(int i=0;i<2000&&w.PlanFor(a.Id)?.Given!=1;i++)w.Step(.05f);
            if(w.PlanFor(a.Id)?.Given!=1)throw new Exception("Promise fixture did not deliver.");return w;
        }
        var timeout=Fixture();var actor=timeout.Creatures[0];var peer=timeout.Creatures[1];peer.Held=true;
        for(int i=0;i<190;i++)timeout.Step(1);
        var delivered=timeout.PlanFor(actor.Id)!;
        check(delivered.Given==1&&delivered.Status=="completed"&&peer.PersonalInventory.Count("berries")==1,"fulfilled food promise stays completed when follow-up cannot happen before deadline");
        var copy=WorldSnapshots.Restore(WorldSnapshots.Capture(timeout));
        check(copy.PlanFor(actor.Id)!.Given==1&&copy.PlanFor(actor.Id)!.Status=="completed"&&copy.Creatures[1].PersonalInventory.Count("berries")==1,"fulfilled promise survives reload without repeating its material transfer");
        var speaking=Fixture();actor=speaking.Creatures[0];peer=speaking.Creatures[1];speaking.Step(.05f);var admitted=speaking.PlanFor(actor.Id)!;
        check(admitted.FollowupState=="admitted"&&admitted.FollowupConversationId==speaking.Conversations.Single().Id,"promise follow-up admission is recorded separately from actual speech delivery");
        var abandoned=WorldSnapshots.Restore(WorldSnapshots.Capture(speaking));abandoned.LeaveConversation(actor.Id);
        var closed=WorldSnapshots.Restore(WorldSnapshots.Capture(abandoned)).PlanFor(actor.Id)!;
        check(closed.Status=="completed"&&closed.Given==1&&closed.FollowupState=="unavailable","an admitted but unheard follow-up closes truthfully without undoing delivery, including on reload");
        var session=speaking.Conversations.Single();
        for(int i=0;i<3&&speaking.PlanFor(actor.Id)!.FollowupState!="spoken";i++)
        {
            ConversationFixture.UntilReady(speaking,session);var responder=speaking.Creatures.Single(f=>f.Id==session.NextSpeakerId);var turn=speaking.Capture(responder);responder.PendingRequest=turn.RequestId;
            if(!speaking.Apply(new(turn,new("speak",responder.Position,"fixture",Message:responder.Id==actor.Id?"I brought a portion back for you.":"Thank you for bringing me some food."))))throw new Exception("Follow-up fixture reply rejected.");
            ConversationFixture.UntilReady(speaking,session);
        }
        check(speaking.PlanFor(actor.Id)!.FollowupState=="spoken","follow-up speech is recorded only after the companion actually hears the actor");
        var remembered=new SimulationWorld(new(){InitialPopulation=2});actor=remembered.Creatures[0];peer=remembered.Creatures[1];var known=(actor.Position+peer.Position)/2;
        var past=new ConversationState(Guid.NewGuid(),actor.Id,peer.Id,remembered.Time,known);
        past.Lines.Add(new(actor.Id,"I will bring food for you.",remembered.Time,peer.Id,Guid.NewGuid(),[actor.Id,peer.Id],"delivered"));remembered.Conversations.Add(past);actor.ConversationPartnerId=peer.Id;peer.ConversationPartnerId=actor.Id;
        peer.Position=peer.PreviousPosition=peer.Target=remembered.FindLand(peer.Position+new Vector2(700,300));remembered.LeaveConversation(actor.Id);
        var job=WorldSnapshots.Capture(remembered).Gameplay!.ConversationReflections!.Single(j=>j.ActorId==actor.Id);
        check(new Vector2(job.PeerX,job.PeerY)!=peer.Position,"conversation reflection retains a known meeting location instead of leaking an unseen companion's current coordinates");
        var blocked=Fixture();actor=blocked.Creatures[0];peer=blocked.Creatures[1];var at=blocked.FindLand(actor.Position);var plot=PlotTerrain.At(at);blocked.Terrain.Plots.Clear();blocked.Terrain.Plots.Add(plot);
        actor.Position=actor.PreviousPosition=actor.Target=plot.Center;peer.Position=peer.PreviousPosition=peer.Target=plot.Center+new Vector2(1,0);actor.FacingDirection=Vector2.UnitX;peer.FacingDirection=-Vector2.UnitX;
        blocked.Step(.05f);var notMet=blocked.PlanFor(actor.Id)!;
        check(blocked.Conversations.Count==0&&notMet.Given==1&&!notMet.Note.Contains("We met again"),"failed meeting admission does not claim that a promised follow-up meeting happened");
    }
}
