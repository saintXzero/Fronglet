using System.Numerics;
using Fronglet.Inference;
using Fronglet.Simulation;

internal static class FriendVisitChecks
{
    public static void Run(Action<bool,string> check)
    {
        var world=new SimulationWorld(new(){InitialPopulation=2,StartingHunger=0,StartingEnergy=90,DevMode=true});world.Props.Clear();world.Foods.Clear();
        var a=world.Creatures[0];var b=world.Creatures[1];
        a.Position=a.PreviousPosition=a.Target=world.FindLand(new(760,490));b.Position=b.PreviousPosition=b.Target=world.FindLand(new(1030,490));
        a.Relationships[b.Id]=80;a.Beliefs[b.Id]=new(b.Id,"alive","seen_alive",null,0,0,b.Position.X,b.Position.Y,Guid.NewGuid());
        check(world.Capture(a).FriendToVisit?.Id==b.Id,"a remembered friend is offered as a model-selected walking goal");
        var original=a.Position;
        check(world.RequestFriendVisit(a.Id,b.Id)&&a.Position==original,"seeking a friend schedules walking without teleportation");
        var saved=WorldSnapshots.Capture(world);var copy=WorldSnapshots.Restore(saved);
        check(copy.CaptureGameplay().FriendVisits?.Single().FriendId==b.Id,"friend visits survive save and rollback");
        for(int i=0;i<1800&&world.Conversations.Count==0;i++)world.Step(.05f);
        check(world.Conversations.Count==1&&Vector2.DistanceSquared(a.Position,original)>100,"a friend visit walks to a real meeting and starts a conversation");
        var session=world.Conversations.Single();ConversationFixture.UntilReady(world,session);
        check(session.Lines.Count==0&&session.NextSpeakerId==a.Id,"meeting opener is requested from the model, with no fabricated greeting");
        check(WorldSnapshots.Restore(WorldSnapshots.Capture(world)).Conversations.Single().Lines.Count==0,"an awaiting-model opening remains replay-safe");
        check(world.RequestFriendVisit(a.Id,b.Id,true)&&world.Conversations.Count==0,"an explicit developer visit can leave the actor's current conversation");
        var noDev=new SimulationWorld(new(){InitialPopulation=2,DevMode=false});
        check(!noDev.RequestFriendVisit(noDev.Creatures[0].Id,noDev.Creatures[1].Id,true),"developer walking override is rejected outside developer mode");
        var corrupt=saved with{Gameplay=saved.Gameplay! with{FriendVisits=[saved.Gameplay!.FriendVisits!.Single() with{X=float.NaN}]}};
        bool rejected=false;try{WorldSnapshots.Restore(corrupt);}catch(InvalidDataException){rejected=true;}
        check(rejected,"invalid visit coordinates are rejected before restore");

        var group=P2ConversationRun.MakeWorld("off","group");var gathering=group.Conversations.Single();
        var speaker=group.Creatures.First(f=>f.Id==gathering.NextSpeakerId);var c=group.Capture(speaker);speaker.PendingRequest=c.RequestId;
        check(group.Apply(new(c,new("speak",speaker.Position,"fixture",Message:"I enjoy exploring. What would you like to learn?"))),"group responder can give one turn");
        check(gathering.ActiveSpeakerId==speaker.Id&&group.Creatures.Count(f=>group.ConversationReadySpeaker(f.Id))==0,"one group voice excludes every other response during playback");
        ConversationFixture.UntilReady(group,gathering);
        var line=gathering.Lines.Last();
        check(gathering.Participants.All(id=>line.WasHeardBy(id)&&group.Creatures.First(f=>f.Id==id).SocialEpisodes.Any(e=>e.Id==line.Id)),"all nearby group members store the delivered attributed turn");
        check(group.Creatures.Count(f=>group.ConversationReadySpeaker(f.Id))==1,"exactly one group participant is eligible to reply after listening");
        var next=group.Creatures.First(f=>f.Id==gathering.NextSpeakerId);
        check(group.Capture(next).SocialIntent?.LatestOtherSpeech.EndsWith(line.Text)==true,"a group reply follows the newest heard turn rather than an older question");
    }
}
