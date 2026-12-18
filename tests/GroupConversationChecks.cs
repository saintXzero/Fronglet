using System.Numerics;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Simulation;

public static class GroupConversationChecks
{
    public static void Run(Action<bool,string> Check)
    {
        DialogueAudienceRecapChecks.Run(Check);
        SimulationWorld World(int population=8,int limit=5)
        {
            var w=new SimulationWorld(new WorldSettings{InitialPopulation=population,MaxConversationParticipants=limit});w.Props.Clear();
            for(int i=0;i<w.Creatures.Count;i++){var f=w.Creatures[i];f.Position=f.PreviousPosition=w.FindLand(new(760+i%4*24,490+i/4*35));f.FaceTarget=new Vector2(772,490);f.Hunger=0;f.Energy=90;f.NextDecision=1000;}
            return w;
        }
        void Tick(SimulationWorld w,double seconds){for(int i=0;i<(int)Math.Ceiling(seconds/.05);i++)w.Step(.05f);}
        ConversationState Open(SimulationWorld w,int a=0,int b=1,string text="Hello friend")
        {
            var first=w.Creatures[a];var second=w.Creatures[b];first.FaceTarget=second.Position;var context=w.Capture(first);first.PendingRequest=context.RequestId;
            if(!w.Apply(new(context,new("speak",first.Position,"Greeting",second.Id,text))))throw new Exception("Could not create conversation fixture.");return w.Conversations.Last();
        }
        void Settle(SimulationWorld w,ConversationState c){for(int i=0;i<240&&c.Phase=="approach";i++)w.Step(.05f);}
        bool Say(SimulationWorld w,ConversationState c,string text,Guid? recipient=null)
        {
            var speaker=w.Creatures.First(f=>f.Id==c.NextSpeakerId);var context=w.Capture(speaker);speaker.PendingRequest=context.RequestId;
            return w.Apply(new(context,new("speak",speaker.Position,"A reply",recipient,text)));
        }
        bool Rejects(Action action){try{action();return false;}catch(InvalidDataException){return true;}}

        var basic=World();var group=Open(basic);var first=basic.Creatures[0];var second=basic.Creatures[1];
        Check(group.Participants.SequenceEqual(new[]{first.Id,second.Id})&&group.Contains(first.Id)&&group.Listeners.Count==0&&group.Topic=="general","paired conversation preserves its original participants without naming the world");
        Settle(basic,group);Check(group.Phase=="talk"&&first.FaceTarget!=null&&second.FaceTarget!=null,"paired participants rendezvous and face the speaker before ordinary turns");
        var joiner=basic.Creatures[2];joiner.Position=basic.FindLand(group.Center+new Vector2(75,0));
        Check(basic.TryNearbyConversation(joiner)?.Id==group.Id&&basic.JoinConversation(joiner.Id,group.Id)&&group.Participants.Contains(joiner.Id)&&joiner.ConversationPartnerId!=null,"a nearby third creature may join without unanimous approval");
        Check(group.Joining.Contains(joiner.Id)&&!basic.ConversationReadySpeaker(joiner.Id)&&group.Seats.Where(p=>p.Key!=joiner.Id).All(p=>Vector2.Distance(p.Value,group.Seats[joiner.Id])>15),"arriving participants reserve a separate seat and cannot speak before reaching it");
        Tick(basic,4);Check(!group.Joining.Contains(joiner.Id)&&Vector2.Distance(joiner.Position,group.Seats[joiner.Id])<7&&joiner.FaceTarget!=null,"new participants physically approach the group before becoming eligible speakers");
        var fourth=basic.Creatures[3];var fifth=basic.Creatures[4];var sixth=basic.Creatures[5];
        Check(basic.JoinConversation(fourth.Id,group.Id)&&basic.JoinConversation(fifth.Id,group.Id)&&!basic.JoinConversation(sixth.Id,group.Id)&&group.Participants.Count==5,"active conversation size follows its configurable participant limit");
        Check(basic.JoinConversation(sixth.Id,group.Id,true)&&group.Listeners.Contains(sixth.Id)&&!group.Contains(sixth.Id)&&sixth.ConversationPartnerId==null,"additional nearby creatures can listen without occupying active speaker slots");
        Check(!basic.JoinConversation(sixth.Id,group.Id,true)&&!basic.JoinConversation(first.Id,group.Id)&&!basic.JoinConversation(first.Id,group.Id,true),"duplicate joins cannot duplicate participants or listeners");
        Check(basic.LeaveConversation(fifth.Id)&&basic.JoinConversation(sixth.Id,group.Id)&&!group.Listeners.Contains(sixth.Id)&&group.Participants.Contains(sixth.Id),"listeners may become active participants after a slot opens");
        Check(basic.LeaveConversation(fourth.Id)&&basic.Conversations.Contains(group)&&group.Participants.Count==4&&fourth.ConversationPartnerId==null&&fourth.Action=="explore","a participant can leave while the remaining conversation continues");
        var far=basic.Creatures[7];far.Position=basic.FindLand(group.Center+new Vector2(200,0));
        Check(basic.TryNearbyConversation(far)==null&&!basic.JoinConversation(far.Id,group.Id)&&!basic.JoinConversation(far.Id,group.Id,true),"conversation joining and listening require local perception distance");
        Tick(basic,3);ConversationFixture.UntilReady(basic,group);group.NextSpeakerId=second.Id;
        Check(Say(basic,group,"Thanks friend",joiner.Id)&&group.NextSpeakerId==joiner.Id,"directly addressed seated participants receive the next speaking turn");
        var excludedSpeaker=group.NextSpeakerId;var wrong=basic.Creatures.First(f=>group.Contains(f.Id)&&f.Id!=excludedSpeaker);var badContext=basic.Capture(wrong);wrong.PendingRequest=badContext.RequestId;
        Check(!basic.Apply(new(badContext,new("speak",wrong.Position,"Interrupting",null,"I interrupt")))&&group.NextSpeakerId==excludedSpeaker,"ordinary group speech rejects out-of-turn responses");
        ConversationFixture.UntilReady(basic,group);Check(Say(basic,group,"I found food near the pond"),"a participant can address the entire group rather than one recipient");
        Check(group.NextSpeakerId!=excludedSpeaker&&!group.Joining.Contains(group.NextSpeakerId)&&group.Participants.Contains(group.NextSpeakerId),"broadcast speaker selection chooses one ready responder rather than replying with every participant");
        ConversationFixture.UntilReady(basic,group);var speakerOfClaim=basic.Creatures.First(f=>f.Id==group.LastSpeakerId);var hearer=basic.Creatures.First(f=>group.Contains(f.Id)&&f.Id!=speakerOfClaim.Id);
        Check(hearer.Perceptions.Any(p=>p.Type=="reported_claim"&&!p.Direct&&p.SourceId==speakerOfClaim.Id&&p.Description.Contains("food")),"important public speech is remembered as an attributed claim rather than firsthand observation");

        var listening=World();var heardGroup=Open(listening);Settle(listening,heardGroup);var eavesdropper=listening.Creatures[2];listening.JoinConversation(eavesdropper.Id,heardGroup.Id,true);ConversationFixture.UntilReady(listening,heardGroup);heardGroup.NextSpeakerId=listening.Creatures[1].Id;
        bool warningAccepted=Say(listening,heardGroup,"I saw a fire near the trees");ConversationFixture.UntilReady(listening,heardGroup);
        Check(warningAccepted&&eavesdropper.Perceptions.Any(p=>p.Type=="reported_claim"&&!p.Direct&&p.Description.Contains("fire")),"nearby listeners learn significant warnings without generating their own response request");
        Check(listening.LeaveConversation(eavesdropper.Id)&&!heardGroup.Listeners.Contains(eavesdropper.Id)&&eavesdropper.FaceTarget==null,"listeners may leave without terminating or taking over a conversation");

        var simultaneous=World();for(int i=4;i<8;i++){var f=simultaneous.Creatures[i];f.Position=f.PreviousPosition=simultaneous.FindLand(new(1150+(i-4)*24,490));}
        var one=Open(simultaneous,0,1);var two=Open(simultaneous,4,5);simultaneous.JoinConversation(simultaneous.Creatures[2].Id,one.Id);simultaneous.JoinConversation(simultaneous.Creatures[6].Id,two.Id);Tick(simultaneous,4);
        Check(simultaneous.Conversations.Count==2&&!simultaneous.JoinConversation(simultaneous.Creatures[2].Id,two.Id)&&one.Participants.Intersect(two.Participants).Count()==0,"multiple spatially separate groups maintain exclusive membership");
        foreach(var f in simultaneous.Creatures)f.NextDecision=1000;ConversationFixture.UntilReady(simultaneous,one);ConversationFixture.UntilReady(simultaneous,two);
        var scheduler=new CognitionScheduler(new MockInferenceProvider(),2,8);
        int queued=simultaneous.QueueDecisions(scheduler),again=simultaneous.QueueDecisions(scheduler);
        Check(queued==2&&again==0&&simultaneous.Creatures.Count(f=>f.PendingRequest!=null)==2,"two simultaneous groups queue one responder each and deduplicate outstanding decisions");
        scheduler.DisposeAsync().AsTask().GetAwaiter().GetResult();simultaneous.CancelCognition();

        var persistence=World();var original=Open(persistence);Settle(persistence,original);persistence.JoinConversation(persistence.Creatures[2].Id,original.Id);persistence.JoinConversation(persistence.Creatures[3].Id,original.Id,true);Tick(persistence,.1);
        var json=JsonSerializer.Deserialize<GameplaySnapshot>(JsonSerializer.Serialize(persistence.CaptureGameplay()))!;var saved=WorldSnapshots.Capture(persistence);var restored=WorldSnapshots.Restore(saved);var loaded=restored.Conversations.Single();
        Check(loaded.Participants.SequenceEqual(original.Participants)&&loaded.Listeners.SequenceEqual(original.Listeners)&&loaded.Joining.SetEquals(original.Joining)&&loaded.Center==original.Center&&loaded.Topic==original.Topic&&loaded.LastSpeakerId==original.LastSpeakerId,"save/load retains active participants, listeners, approaching members, center and topic");
        Check(loaded.Seats.All(p=>original.Seats[p.Key]==p.Value)&&loaded.Lines.Single().Id==original.Lines.Single().Id&&loaded.NextSpeakerId==original.NextSpeakerId&&loaded.LastActivity==original.LastActivity,"conversation persistence preserves positions, actual message identities and speaker timing");
        var invalid=json with{Conversations=json.Conversations.Select(c=>c with{Participants=[c.FirstId,c.SecondId,c.FirstId]}).ToList()};
        Check(Rejects(()=>restored.RestoreGameplay(invalid)),"duplicate active membership is rejected during snapshot validation");
        var overlap=json with{Conversations=[json.Conversations[0],json.Conversations[0] with{Id=Guid.NewGuid()}]};
        Check(Rejects(()=>restored.RestoreGameplay(overlap)),"one creature cannot load into two simultaneous conversations");
        var orphan=json with{Conversations=json.Conversations.Select(c=>c with{Joining=[Guid.NewGuid()]}).ToList()};
        Check(Rejects(()=>restored.RestoreGameplay(orphan)),"unknown approaching speakers are rejected before session replacement");
        var old=json with{Conversations=json.Conversations.Select(c=>c with{Participants=null,Listeners=null,Joining=null,Seats=null,LastSpoke=null,LastSpeakerId=null,Topic=null,LastActivity=null,CenterX=null,CenterY=null,HistoryParticipants=null,HeardFrom=null,Summarized=null,Progress=null,Lines=c.Lines.Select(l=>l with{Delivery="legacy"}).ToList()}).ToList()};
        var oldWorld=WorldSnapshots.Restore(saved with{Gameplay=old});
        Check(oldWorld.Conversations.Single().Participants.SequenceEqual(new[]{original.FirstId,original.SecondId}),"legacy paired conversation snapshots migrate without inventing group members");

        var departures=World();var ongoing=Open(departures);Settle(departures,ongoing);var departing=departures.Creatures[2];departures.JoinConversation(departing.Id,ongoing.Id);Tick(departures,2);departing.Hunger=90;Tick(departures,.1);
        Check(!ongoing.Contains(departing.Id)&&departing.ConversationPartnerId==null&&departures.Conversations.Contains(ongoing),"survival needs release one participant without starving the rest of the group");
        var replacement=departures.Creatures[3];departures.JoinConversation(replacement.Id,ongoing.Id);Tick(departures,2);var founder=departures.Creatures[0];for(int i=0;i<4;i++)departures.Stab(founder.Id);
        Check(founder.IsDead&&!departures.Conversations.Contains(ongoing)&&departures.Creatures.Any(f=>!f.IsDead&&f.DeathResponse?.Phase=="panic"),"witnessing a founder death interrupts the group for panic and warnings");
        Tick(departures,24);Check(departures.Conversations.Count==0&&departures.Creatures.All(f=>f.ConversationPartnerId==null),"group conversations finish within bounded duration and clear every participant");

        var unlimited=World(8,7);var larger=Open(unlimited);Settle(unlimited,larger);for(int i=2;i<7;i++)unlimited.JoinConversation(unlimited.Creatures[i].Id,larger.Id);
        Check(larger.Participants.Count==7&&unlimited.JoinConversation(unlimited.Creatures[7].Id,larger.Id,true),"group architecture honors larger configured limits instead of hardcoding five members");
        var pacing=World();var paced=Open(pacing);Settle(pacing,paced);int lineCount=paced.Lines.Count;
        Check(!Say(pacing,paced,"I respond too early")&&paced.Lines.Count==lineCount,"engine validates turn timing even if an early response is submitted directly");
        var duplicatedLine=json with{Conversations=json.Conversations.Select(c=>c with{Lines=[c.Lines[0],c.Lines[0] with{Text="Another claim with duplicate ID"}]}).ToList()};
        Check(Rejects(()=>restored.RestoreGameplay(duplicatedLine)),"saved public messages cannot reuse one identity for different claims");
    }
}
