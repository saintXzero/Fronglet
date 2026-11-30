using System.Numerics;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Persistence;
using Fronglet.Simulation;

internal static class ConversationRepairChecks
{
    private static (SimulationWorld World, ConversationState Session, Frong Speaker, Frong Listener) Open(int population=4)
    {
        var world=new SimulationWorld(new(){InitialPopulation=population,Mode="mock"});
        world.Props.Clear();
        for(int i=0;i<population;i++)
        {
            var f=world.Creatures[i];
            f.Position=f.PreviousPosition=f.Target=world.FindLand(new(760+i*36,490));
            f.Hunger=0;f.Energy=90;f.NextDecision=1000;f.Action="wait";
        }
        var speaker=world.Creatures[0];var listener=world.Creatures[1];speaker.FaceTarget=listener.Position;
        var context=world.Capture(speaker);speaker.PendingRequest=context.RequestId;
        if(!world.Apply(new(context,new("speak",speaker.Position,"Fixture",listener.Id,"I found berries near the pond."))))throw new Exception("Repair fixture could not open.");
        var session=world.Conversations.Single();
        for(int i=0;i<240&&session.Phase=="approach"&&world.Conversations.Contains(session);i++)world.Step(.05f,false);
        if(session.Phase!="talk"||!world.Conversations.Contains(session))throw new Exception("Repair fixture could not rendezvous.");
        return (world,session,speaker,listener);
    }

    private static WorldSave Copy(SimulationWorld world)=>JsonSerializer.Deserialize<WorldSave>(JsonSerializer.Serialize(WorldSnapshots.Capture(world)))!;
    private static bool HasEpisode(Frong frong,Guid id)=>frong.SocialEpisodes.Any(e=>e.Id==id);
    private static bool HasReport(Frong frong,string text)=>frong.Perceptions.Any(e=>e.Type=="reported_claim"&&e.Description.Contains(text,StringComparison.Ordinal));
    private static DecisionContext Request(SimulationWorld world,Frong actor)
    {var c=world.Capture(actor);actor.PendingRequest=c.RequestId;return c;}

    public static void Run(Action<bool,string> check)
    {
        var (world,session,speaker,listener)=Open();
        var exiting=world.Creatures[2];var arriving=world.Creatures[3];
        exiting.Position=world.FindLand(session.Center+new Vector2(0,20));
        arriving.Position=world.FindLand(session.Center+new Vector2(250,0));
        check(world.CanHear(exiting,speaker.Position)&&!world.CanHear(arriving,speaker.Position),"hearing fixture has a nearby and a distant observer");
        Guid message=session.PresentationId!.Value;
        check(session.Lines.Single().Delivery=="pending"&&session.Lines.Single().HeardBy!.Count==0&&listener.Memories.Count==0&&!HasEpisode(listener,message)&&!HasReport(listener,"berries")&&!world.Capture(listener).ConversationMessage!.Contains("berries"),"accepted but unsubmitted speech changes neither hearing, greeting affinity, reports nor prompt transcript");
        check(world.TakeConversationPresentations().Single().MessageId==message&&!world.TakeConversationPresentations().Any(),"one bounded presentation command per accepted message");
        world.AdvanceConversationPresentation(2,playback:_=>SpeechPlayback.Pending);
        check(listener.SocialEpisodes.Count==0&&!world.ConversationReadySpeaker(listener.Id),"pending audio does not deliver semantic evidence or release the next speaker");
        exiting.Position=world.FindLand(session.Center+new Vector2(250,0));
        arriving.Position=world.FindLand(session.Center+new Vector2(0,-20));
        check(!world.CanHear(exiting,speaker.Position)&&world.CanHear(arriving,speaker.Position),"midpoint listener positions actually changed hearing eligibility");
        world.AdvanceConversationPresentation(.1,playback:_=>SpeechPlayback.Pending);
        exiting.Position=world.FindLand(session.Center+new Vector2(0,20)); // returning cannot requalify
        world.AdvanceConversationPresentation(3,playback:_=>SpeechPlayback.Completed);
        check(session.Lines.Single().Delivery=="delivered"&&session.Lines.Single().HeardBy!.Contains(listener.Id)&&HasEpisode(listener,message)&&HasReport(listener,"berries")&&listener.Memories.Count==2&&listener.Memories.Count(m=>m.OtherId==speaker.Id&&m.Text.StartsWith("I heard "+speaker.Name+" greet me: ",StringComparison.Ordinal))==1&&listener.Memories.Count(m=>m.Text.StartsWith("I heard a claim: ",StringComparison.Ordinal))==1&&listener.Relationships[speaker.Id]==51,"complete playback commits one greeting memory and one attributable claim memory, with hearing and affinity effects once");
        check(listener.KnownPartner(speaker.Id)?.Notes.Count(n=>n.MessageId==message)==1&&exiting.KnownPartner(speaker.Id)==null&&arriving.KnownPartner(speaker.Id)==null,"P2 only uninterrupted eligible listeners learn a partner note");
        var deliveredMemories=listener.Memories.ToArray();
        check(!HasEpisode(exiting,message)&&!HasEpisode(arriving,message)&&!HasReport(exiting,"berries")&&!HasReport(arriving,"berries"),"late arrivals and listeners who left hearing range receive no complete sentence");
        check(!world.ConversationReadySpeaker(listener.Id),"comprehension starts after presentation, not before");
        var delivered=Copy(world);
        var deliveredReload=WorldSnapshots.Restore(delivered);
        var loadedListener=deliveredReload.Creatures.Single(f=>f.Id==listener.Id);
        check(deliveredReload.Conversations.Single().ComprehensionRemaining==session.ComprehensionRemaining&&!deliveredReload.TakeConversationPresentations().Any(),"delivered snapshot preserves remaining comprehension without replay");
        deliveredReload.AdvanceConversationPresentation(2,playback:_=>SpeechPlayback.Completed);
        check(loadedListener.SocialEpisodes.Count(e=>e.Id==message)==1&&loadedListener.Memories.SequenceEqual(deliveredMemories)&&loadedListener.Relationships[speaker.Id]==51,"reload and repeated completion polling cannot duplicate delivered evidence");

        foreach(var outcome in new[]{SpeechPlayback.Virtual,SpeechPlayback.Interrupted,SpeechPlayback.Pending})
        {
            var (w,c,a,b)=Open(2);var cmd=w.TakeConversationPresentations().Single();
            w.AdvanceConversationPresentation(4.4,playback:_=>outcome);
            check(!HasEpisode(b,cmd.MessageId)&&!w.ConversationReadySpeaker(b.Id),$"{outcome}: minimum presentation window remains intact");
            w.AdvanceConversationPresentation(.2,playback:_=>outcome);
            if(outcome==SpeechPlayback.Pending)
            {
                check(c.PresentationId==cmd.MessageId&&!HasEpisode(b,cmd.MessageId),"stuck voice holds the turn until its bounded watchdog");
                w.AdvanceConversationPresentation(11,playback:_=>outcome);
            }
            check(c.PresentationId==null&&!w.ConversationReadySpeaker(b.Id),$"{outcome}: presentation ends in comprehension");
            check(HasEpisode(b,cmd.MessageId)==(outcome==SpeechPlayback.Virtual)&&c.Lines.Single().Delivery==(outcome==SpeechPlayback.Virtual?"delivered":"interrupted"),$"{outcome}: only complete virtual speech is attributable; interrupted or stuck audio is not");
            check((b.KnownPartner(a.Id)!=null)==(outcome==SpeechPlayback.Virtual),$"P2 {outcome}: acquaintance obeys the delivered/virtual gate");
            w.AdvanceConversationPresentation(2,playback:_=>outcome);
            check(w.ConversationReadySpeaker(b.Id),$"{outcome}: subsequent turn cannot deadlock");
        }

        var (mid,midSession,midSpeaker,midListener)=Open(2);
        var midCommand=mid.TakeConversationPresentations().Single();mid.AdvanceConversationPresentation(2,playback:_=>SpeechPlayback.Pending);
        var savedMid=Copy(mid);var restored=WorldSnapshots.Restore(savedMid);var loaded=restored.Conversations.Single();
        var restoredListener=restored.Creatures.Single(f=>f.Id==midListener.Id);
        check(loaded.Lines.Single().Id==midCommand.MessageId&&loaded.Lines.Single().Delivery=="interrupted"&&loaded.PresentationId==null&&loaded.SilentBarrierRemaining==13&&loaded.PresentationAge==midSession.PresentationAge,"mid-speech reload abandons uncompleted delivery and preserves the conservative barrier and watchdog age");
        check(!restored.TakeConversationPresentations().Any()&&!HasEpisode(restoredListener,midCommand.MessageId)&&restoredListener.Memories.Count==0,"mid-speech reload cannot replay audio or fabricate hearing");
        restored.AdvanceConversationPresentation(12.9);
        check(!restored.ConversationReadySpeaker(restoredListener.Id),"restored silent barrier does not permit premature turns");
        restored.AdvanceConversationPresentation(.2);restored.AdvanceConversationPresentation(1);
        check(restored.ConversationReadySpeaker(restoredListener.Id)&&!HasEpisode(restoredListener,midCommand.MessageId),"restored conversation continues without replaying the interrupted sentence");
        check(restored.Creatures.Single(f=>f.Id==midSpeaker.Id).RecentOwnSpeech.SequenceEqual(midSpeaker.RecentOwnSpeech)&&restored.Language.Count==mid.Language.Count,"accepted own speech and vocabulary survive mid-speech reload once");

        // Actual SQLite rollback uses only an isolated library; original owner saves are never opened.
        string root=Path.Combine(Directory.GetCurrentDirectory(),"work","checks-coda-hearing-"+Guid.NewGuid().ToString("N"));
        var library=new WorldLibrary(root);
        ModelProfile[] profiles=[new(){RegistryId="ground-default",ApiModelId="mock-ground"},new(){RegistryId="sun-default",ApiModelId="mock-sun"}];
        var entry=library.Create("Conversation delivery fixture",mid.Settings,profiles).Entry;
        library.Save(entry.Id,entry.Name,savedMid,profiles);
        mid.AdvanceConversationPresentation(4,playback:_=>SpeechPlayback.Completed);
        var after=Copy(mid);library.Save(entry.Id,entry.Name,after,profiles);
        var prior=library.ListBackups(entry.Id).First();
        var rollback=library.RestoreBackup(entry.Id,prior.BackupId,after,profiles).World;
        check(rollback.Conversations.Single().Lines.Single().Delivery=="interrupted"&&!HasEpisode(rollback.Creatures.Single(f=>f.Id==midListener.Id),midCommand.MessageId)&&!rollback.TakeConversationPresentations().Any(),"SQLite rollback to mid-speech never fabricates delivered speech");
        check(rollback.Creatures.Single(f=>f.Id==midListener.Id).KnownPartner(midSpeaker.Id)==null,"P2 rollback to mid-speech has no partner knowledge");
        var forward=library.RestoreBackup(entry.Id,library.ListBackups(entry.Id).First().BackupId).World;
        check(forward.Creatures.Single(f=>f.Id==midListener.Id).SocialEpisodes.Count(e=>e.Id==midCommand.MessageId)==1&&forward.Conversations.Single().Lines.Single().Delivery=="delivered","SQLite roll-forward restores exactly one delivered episode and marker");

        check(forward.Creatures.Single(f=>f.Id==midListener.Id).KnownPartner(midSpeaker.Id)?.Notes.Count(n=>n.MessageId==midCommand.MessageId)==1,"P2 SQLite roll-forward restores exactly one attributed partner note");
        var (held,heldSession,heldSpeaker,heldListener)=Open(2);
        var heldId=held.TakeConversationPresentations().Single().MessageId;
        held.AdvanceConversationPresentation(1,playback:_=>SpeechPlayback.Pending);
        check(held.BeginPickup(heldSpeaker.Id)&&!held.Conversations.Contains(heldSession)&&!HasEpisode(heldListener,heldId)&&heldListener.Memories.Count==0,"pickup cancels an active sentence without invented greeting or departure summary");
        var (dead,deadSession,deadSpeaker,deadListener)=Open(2);
        var deadId=dead.TakeConversationPresentations().Single().MessageId;
        for(int i=0;i<4;i++)dead.Stab(deadSpeaker.Id);
        check(deadSpeaker.IsDead&&!dead.Conversations.Contains(deadSession)&&!HasEpisode(deadListener,deadId),"speaker death invalidates active playback and never delivers the incomplete sentence");

        var (stale,staleSession,staleSpeaker,staleListener)=Open(2);
        ConversationFixture.UntilReady(stale,staleSession);
        var old=Request(stale,staleListener);int before=staleSession.Lines.Count;
        check(stale.BeginPickup(staleListener.Id)&&!stale.Apply(new(old,new("speak",staleListener.Position,"Late reply",staleSpeaker.Id,"I should not be heard.")))&&staleSession.Lines.Count==before,"held responder's late result is rejected without another accepted line");

        var (fair,fairSession,first,second)=Open(3);var third=fair.Creatures[2];
        third.Position=fair.FindLand(fairSession.Center+new Vector2(0,40));
        check(fair.JoinConversation(third.Id,fairSession.Id),"third participant joins the fairness fixture");
        for(int i=0;i<240&&fairSession.Joining.Contains(third.Id);i++)fair.Step(.05f);
        ConversationFixture.UntilReady(fair,fairSession);
        check(!fairSession.Joining.Contains(third.Id)&&fairSession.ResponderQueue.First()==second.Id,"directly addressed seated recipient heads the inspectable queue");
        string[] pairReplies={"How do you feel today?","Which trail should we explore?","I enjoy the shade. What about you?","Have you visited the east bank?","Would you help me make a shelter?"};
        foreach(string text in pairReplies)
        {
            var active=fair.Creatures.Single(f=>f.Id==fairSession.NextSpeakerId);
            check(active.Id!=third.Id,"direct address remains preferred before the starvation threshold");
            var peer=active.Id==first.Id?second:first;
            check(fair.Apply(new(Request(fair,active),new("speak",active.Position,"Reply",peer.Id,text))),"distinct directly addressed reply accepted");
            check(fairSession.ActiveSpeakerId==active.Id&&!fair.ConversationReadySpeaker(fairSession.NextSpeakerId),"current speaker identity differs from future responder during presentation");
            ConversationFixture.UntilReady(fair,fairSession);
        }
        check(fairSession.NextSpeakerId==third.Id&&fairSession.ResponderQueue.First()==third.Id,"an unserved seated participant is promoted after six accepted turns despite repeated direct addressing");
        var blocker=new BlockingProvider();var scheduler=new CognitionScheduler(blocker,1,8);
        try
        {
            check(fair.QueueDecisions(scheduler)==1&&fair.QueueDecisions(scheduler)==0&&fairSession.ReservedRequestId==third.PendingRequest,"one reserved turn and one pending decision are queued per group");
            check(blocker.Entered.Task.Wait(TimeSpan.FromSeconds(2)),"mock provider actually entered its request");
            fair.RefreshConversationRequestStages(scheduler);
            check(fairSession.TurnStage=="generating"&&third.CognitionStage=="generating","client activity distinguishes admitted provider execution from queued work");
            fair.CancelCognition();
            check(fairSession.ReservedRequestId==null&&third.PendingRequest==null&&fairSession.TurnStage=="selecting","cognition cancellation clears the reserved identity and visible stage");
        }
        finally {scheduler.DisposeAsync().AsTask().GetAwaiter().GetResult();}

        var (failure,failedSession,_,_)=Open(2);ConversationFixture.UntilReady(failure,failedSession);
        var failedActor=failure.Creatures.Single(f=>f.Id==failedSession.NextSpeakerId);var failureRequest=Request(failure,failedActor);
        check(!failure.Apply(new(failureRequest,new("wait",failedActor.Position,"Timeout"),"Timeout"))&&failedSession.ConsecutiveFailures==1,"backend timeout is recorded and bounded retry waits");
        var failureReload=WorldSnapshots.Restore(Copy(failure));var reloadedFailure=failureReload.Conversations.Single();
        check(reloadedFailure.ConsecutiveFailures==1&&reloadedFailure.ComprehensionRemaining==failedSession.ComprehensionRemaining,"failure retry state is persistent");
        ConversationFixture.UntilReady(failureReload,reloadedFailure);var again=failureReload.Creatures.Single(f=>f.Id==reloadedFailure.NextSpeakerId);
        check(!failureReload.Apply(new(Request(failureReload,again),new("wait",again.Position,"Timeout"),"Timeout"))&&failureReload.Conversations.Count==0&&failureReload.ConversationDiagnostics.Any(d=>d.Cause=="inference_timeout"),"second timeout terminates distinctly even across reload");
    }
}
