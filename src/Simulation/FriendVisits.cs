using System.Numerics;
namespace Fronglet.Simulation;

public sealed record FriendVisitOffer(Guid Id,string Name,float X,float Y);
public sealed record FriendVisit(Guid ActorId,Guid FriendId,float X,float Y,double Until,bool Developer=false);
public sealed partial class SimulationWorld
{
    private readonly Dictionary<Guid,FriendVisit> _friendVisits=[];
    internal FriendVisitOffer? ChooseFriendVisit(Frong self)
    {
        if(HasActivePlan(self.Id)||HasActiveHallProvision(self.Id)||_settlementGoals.ContainsKey(self.Id)||Time<self.NextSocialTime||self.Hunger>=65||self.Energy<=35||ConversationFor(self.Id)!=null)return null;
        var known=self.Beliefs.Values.Where(b=>b.Status=="alive"&&Time-b.LearnedAt<=300&&self.Relationships.GetValueOrDefault(b.SubjectId,40)>=60)
            .OrderByDescending(b=>self.Relationships.GetValueOrDefault(b.SubjectId,40)+self.Personality.Sociability*20-Vector2.Distance(self.Position,new(b.X,b.Y))*.08f);
        foreach(var belief in known)
        {
            var other=Creatures.Find(f=>f.Id==belief.SubjectId);var position=new Vector2(belief.X,belief.Y);
            if(other==null||Vector2.DistanceSquared(self.Position,position)<60*60||!CanWalk(position)||Navigation.Route(this,self.Position,position).Count==0)continue;
            return new(other.Id,other.Name,position.X,position.Y);
        }
        return null;
    }
    public bool RequestFriendVisit(Guid actorId,Guid friendId,bool developer=false)
    {
        var actor=Creatures.Find(f=>f.Id==actorId);var friend=Creatures.Find(f=>f.Id==friendId);
        if(actor==null||friend==null||actor==friend||actor.IsDead||actor.Held||actor.DeathResponse!=null||HasActivePlan(actorId)||HasActiveHallProvision(actorId)||actor.Hunger>=75||actor.Energy<=25||!developer&&ConversationFor(actorId)!=null||developer&&!Settings.DevMode)return false;
        Vector2 at;
        if(developer){if(friend.IsDead||friend.Held)return false;at=friend.Position;}
        else
        {
            var offer=ChooseFriendVisit(actor);if(offer?.Id!=friendId)return false;at=new(offer.X,offer.Y);
        }
        if(!CanWalk(at)||Navigation.Route(this,actor.Position,at).Count==0)return false;
        if(developer)LeaveConversation(actor.Id,"left to visit a friend");
        ReleaseSettlementGoal(actor,false);actor.ActiveTreeId=null;actor.WorkProgress=0;actor.PendingRequest=null;actor.Revision++;
        actor.Action="explore";actor.Route.Clear();actor.Target=at;actor.NextSocialTime=Time+30;actor.LastIntent="Looking for "+friend.Name+" to talk.";
        _friendVisits[actor.Id]=new(actor.Id,friend.Id,at.X,at.Y,Time+90,developer);SaveRevision++;return true;
    }
    private bool StepFriendVisit(Frong actor,float dt)
    {
        if(!_friendVisits.TryGetValue(actor.Id,out var visit))return false;
        var friend=Creatures.Find(f=>f.Id==visit.FriendId);
        bool seen=friend!=null&&CanSee(actor,friend.Position);
        if(Time>visit.Until||actor.Action!="explore"||actor.IsDead||actor.Held||actor.Hunger>=75||actor.Energy<=25||actor.DeathResponse!=null||ConversationFor(actor.Id)!=null||friend==null||seen&&friend.IsDead)
        {_friendVisits.Remove(actor.Id);actor.NextSocialTime=Time+20;actor.NextDecision=Time;if(actor.Action=="explore")Finish(actor);return false;}
        var at=new Vector2(visit.X,visit.Y);
        // Ordinary visits follow a remembered location; no tracking through fog.
        if(seen||visit.Developer&&Settings.DevMode)
        {at=friend!.Position;_friendVisits[actor.Id]=visit with{X=at.X,Y=at.Y};}
        actor.NextDecision=Time+1;
        if(seen&&Vector2.DistanceSquared(actor.Position,at)<60*60&&!friend!.Held)
        {
            var group=ConversationFor(friend.Id,false);
            if(group!=null&&JoinConversation(actor.Id,group.Id)){_friendVisits.Remove(actor.Id);return true;}
            if(group==null&&!HasCommittedPhysicalGoal(friend.Id)&&(!_friendVisits.TryGetValue(friend.Id,out var otherVisit)||otherVisit.FriendId==actor.Id)&&!IsWorkingAction(friend.Action)&&friend.DeathResponse==null&&friend.Hunger<85&&friend.Energy>15&&ActiveTalkers+2<=Settings.Minds.ActiveTalkers)
            {_friendVisits.Remove(actor.Id);BeginConversation(actor,friend,"");return true;}
        }
        MoveTo(actor,at,dt);return true;
    }
    private void RestoreFriendVisits(List<FriendVisit>? visits)
    {
        _friendVisits.Clear();if(visits==null)return;
        if(visits.Count>Creatures.Count)throw new InvalidDataException("Too many friend visits.");
        foreach(var visit in visits)
        {
            if(visit==null||visit.ActorId==visit.FriendId||!Creatures.Any(f=>f.Id==visit.ActorId&&!f.IsDead)||!Creatures.Any(f=>f.Id==visit.FriendId)||!CanWalk(new(visit.X,visit.Y))||!double.IsFinite(visit.Until)||visit.Until<0||visit.Until>Time+90.01||!_friendVisits.TryAdd(visit.ActorId,visit))throw new InvalidDataException("Invalid friend visit.");
        }
    }
}
