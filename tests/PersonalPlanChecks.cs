using System.Numerics;
using Fronglet.Inference;
using Fronglet.Simulation;

internal static class PersonalPlanChecks
{
    public static async Task RunAsync(Action<bool,string> check)
    {
        SimulationWorld Fixture()
        {
            var w=new SimulationWorld(new(){InitialPopulation=2,StartingHunger=35,StartingEnergy=90});w.Foods.Clear();w.Props.Clear();
            var a=w.Creatures[0];var b=w.Creatures[1];a.Position=a.PreviousPosition=a.Target=w.FindLand(new(760,490));b.Position=b.PreviousPosition=b.Target=w.FindLand(a.Position+new Vector2(40,0));
            a.FacingDirection=Vector2.UnitX;b.FacingDirection=-Vector2.UnitX;w.PlaceFood(w.FindLand(a.Position+new Vector2(60,0)),"berries");return w;
        }
        var world=Fixture();var self=world.Creatures[0];var peer=world.Creatures[1];float initial=world.Foods.Sum(f=>f.Portions);
        check(SimulationWorld.IsFoodPromise("I'll gather food for us.","")&&!SimulationWorld.IsFoodPromise("Can I get food for you?","")&&!SimulationWorld.IsFoodPromise("You will get food.","")&&!SimulationWorld.IsFoodPromise("I will gather timber.","I am hungry.")&&SimulationWorld.IsFoodPromise("I will get some. Do you want some?","I am hungry."),"only an explicit own food commitment can offer the food plan");
        check(world.StartFoodPlan(self.Id,peer.Id,peer.Position.X,peer.Position.Y)&&world.PlanFor(self.Id)?.Phase=="gather","a validated personal food plan starts without granting any items");
        check(!world.StartFoodPlan(self.Id,peer.Id,peer.Position.X,peer.Position.Y),"an actor cannot run two personal plans simultaneously");
        WorldSave? atDelivery=null;int ticks=0;
        while(ticks++<3000&&world.PlanFor(self.Id)?.Status is "active" or "paused")
        {
            world.Step(.05f);var p=world.PlanFor(self.Id)!;if(p.Phase=="return"&&atDelivery==null)atDelivery=WorldSnapshots.Capture(world);
        }
        var finished=world.PlanFor(self.Id)!;
        check(finished.Status=="completed"&&finished.Gathered==2&&finished.Eaten==1&&finished.Given==1&&peer.PersonalInventory.Count("berries")==1,"plan walks to finite food, gathers two, eats one, shares one and meets again");
        check(Math.Abs(initial-world.Foods.Sum(f=>f.Portions)-self.PersonalInventory.Count("berries")-peer.PersonalInventory.Count("berries")-finished.Eaten)<.001,"food plans conserve food across gathering, eating and giving");
        check(world.Conversations.Count==1&&world.Conversations[0].Lines.Count==0&&self.Memories.Any(m=>m.Text.Contains("I gave "))&&peer.Memories.Any(m=>m.Text.Contains("as promised")),"return conversation waits for a real opener grounded in both sides' transfer memories");
        var restored=WorldSnapshots.Restore(atDelivery??throw new Exception("No delivery checkpoint"));
        for(int i=0;i<3000&&restored.PlanFor(self.Id)?.Status is "active" or "paused";i++)restored.Step(.05f);
        check(restored.PlanFor(self.Id)?.Given==1&&restored.Creatures[1].PersonalInventory.Count("berries")==1,"rollback restores remaining plan steps without giving twice");
        var searching=WorldSnapshots.Restore(atDelivery!);var searchingActor=searching.Creatures[0];var movedPeer=searching.Creatures[1];
        movedPeer.Position=movedPeer.PreviousPosition=movedPeer.Target=searching.FindLand(new(movedPeer.Position.X,movedPeer.Position.Y+70));
        for(int i=0;i<500&&searching.PlanFor(self.Id)?.Phase!="search";i++)searching.Step(.05f);
        check(searching.PlanFor(self.Id)?.Phase=="search","returning to an empty remembered location starts a local look-around instead of immediate failure");
        var resumedSearch=WorldSnapshots.Restore(WorldSnapshots.Capture(searching));
        for(int i=0;i<1500&&resumedSearch.PlanFor(self.Id)?.Status is "active" or "paused";i++)resumedSearch.Step(.05f);
        check(resumedSearch.PlanFor(self.Id)?.Given==1&&resumedSearch.PlanFor(self.Id)?.Status=="completed","saved look-around finds a nearby off-cone companion and delivers exactly once");
        var missing=WorldSnapshots.Restore(atDelivery!);var missingPeer=missing.Creatures[1];
        missingPeer.Position=missingPeer.PreviousPosition=missingPeer.Target=missing.FindLand(missingPeer.Position+new Vector2(400,300));
        for(int i=0;i<1500&&missing.PlanFor(self.Id)?.Status is "active" or "paused";i++)missing.Step(.05f);
        check(missing.PlanFor(self.Id)?.Status=="failed"&&missing.PlanFor(self.Id)?.Given==0&&missing.Creatures[0].PersonalInventory.Count("berries")==1,"bounded local search cannot track an unseen distant companion and preserves undelivered food");
        var corrupt=atDelivery! with{Gameplay=atDelivery!.Gameplay! with{PersonalPlans=[atDelivery.Gameplay!.PersonalPlans!.Single() with{Given=2}]}};
        bool invalid=false;try{WorldSnapshots.Restore(corrupt);}catch(InvalidDataException){invalid=true;}check(invalid,"corrupt plan quantities are rejected during save validation");
        var empty=Fixture();empty.Foods.Clear();check(!empty.StartFoodPlan(empty.Creatures[0].Id,empty.Creatures[1].Id,empty.Creatures[1].Position.X,empty.Creatures[1].Position.Y),"unseen or invented food cannot start a plan");
        var gone=Fixture();var x=gone.Creatures[0];var y=gone.Creatures[1];gone.StartFoodPlan(x.Id,y.Id,y.Position.X,y.Position.Y);gone.Foods[0].Portions=0;
        for(int i=0;i<500&&gone.PlanFor(x.Id)?.Status=="active";i++)gone.Step(.05f);
        check(gone.PlanFor(x.Id)?.Status=="failed"&&x.PersonalInventory.Count("berries")==0,"a depleted source fails without duplicating food");
        var pause=Fixture();x=pause.Creatures[0];y=pause.Creatures[1];pause.StartFoodPlan(x.Id,y.Id,y.Position.X,y.Position.Y);x.Energy=10;pause.Step(.05f);
        check(pause.PlanFor(x.Id)?.Status=="paused","urgent needs pause promises for survival");
        var chat=Fixture();x=chat.Creatures[0];y=chat.Creatures[1];
        var session=new ConversationState(Guid.NewGuid(),x.Id,y.Id,chat.Time,(x.Position+y.Position)/2);
        session.Lines.Add(new(y.Id,"I'm hungry and have no food.",chat.Time,HeardBy:[x.Id,y.Id],Delivery:"delivered"));
        session.Lines.Add(new(x.Id,"I'll gather food for us.",chat.Time,y.Id,HeardBy:[x.Id,y.Id],Delivery:"delivered"));
        chat.Conversations.Add(session);x.ConversationPartnerId=y.Id;y.ConversationPartnerId=x.Id;chat.LeaveConversation(x.Id);
        var queued=WorldSnapshots.Restore(WorldSnapshots.Capture(chat));var provider=new Planner();await using var scheduler=new CognitionScheduler(provider,2,8,5);
        queued.QueueDecisions(scheduler);DecisionResult? response=null;
        for(int i=0;i<200&&(response==null||response.Context.CreatureId!=x.Id);i++)
        {
            if(scheduler.TryTake(out var r)){queued.Apply(r!);if(r!.Context.CreatureId==x.Id)response=r;}await Task.Delay(5);
        }
        check(response?.Context.SummaryMode==true&&response.Context.ReviewGoals!.Contains("gather_food_for_peer")&&queued.PlanFor(x.Id)?.Status=="active","persisted delivered promise becomes a model-selected plan through the ordinary inference queue");
        check(provider.Contexts.Where(c=>c.CreatureId==y.Id&&c.SummaryMode).All(c=>!c.ReviewGoals!.Contains("gather_food_for_peer")),"listeners cannot inherit another speaker's promise");
    }
    private sealed class Planner:IInferenceProvider
    {
        public string Label=>"Planning fixture";public List<DecisionContext> Contexts=[];
        public Task<Decision> DecideAsync(DecisionContext c,CancellationToken token)
        {
            lock(Contexts)Contexts.Add(c);
            return Task.FromResult(c.SummaryMode?new Decision("reflect",c.Position,"Remembered",ReflectionSummary:"I promised to gather food and bring one portion back.",ReflectionGoal:c.ReviewGoals!.Contains("gather_food_for_peer")?"gather_food_for_peer":"remember"):new Decision("wait",c.Position,"fixture"));
        }
    }
}
