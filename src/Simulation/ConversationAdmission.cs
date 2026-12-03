using Fronglet.Inference;
namespace Fronglet.Simulation;

public sealed record ConversationInvitation(Guid Id,Guid FirstId,Guid SecondId,string Opening,double Created,double Expires);
public sealed partial class SimulationWorld
{
    public List<ConversationInvitation> WaitingConversations {get;}=[];
    public int ActiveTalkers=>Conversations.Sum(c=>c.Participants.Count);
    private bool HasCommittedPhysicalGoal(Guid id)=>HasActivePlan(id)||HasActiveHallProvision(id)||_settlementGoals.ContainsKey(id);
    private bool AdmitOrQueueConversation(Frong first,Frong second,string opening)
    {
        if(HasCommittedPhysicalGoal(first.Id)||HasCommittedPhysicalGoal(second.Id))return false;
        if(ActiveTalkers+2<=Settings.Minds.ActiveTalkers){BeginConversation(first,second,opening);return true;}
        if(WaitingConversations.Any(c=>c.FirstId==first.Id||c.SecondId==first.Id||c.FirstId==second.Id||c.SecondId==second.Id))return false;
        WaitingConversations.Add(new(Guid.NewGuid(),first.Id,second.Id,opening,Time,Time+45));first.Action="wait";first.LastIntent="Waiting for room to talk; I can keep taking care of myself.";first.NextSocialTime=Time+5;SaveRevision++;return true;
    }
    private void StepConversationAdmission()
    {
        foreach(var invite in WaitingConversations.ToArray())
        {
            var first=Creatures.Find(f=>f.Id==invite.FirstId);var second=Creatures.Find(f=>f.Id==invite.SecondId);
            bool ready(Frong? f)=>f!=null&&!f.IsDead&&!f.Held&&f.DeathResponse==null&&f.ConversationPartnerId==null&&f.Hunger<85&&f.Energy>15;
            if(Time>invite.Expires||!ready(first)||!ready(second)){WaitingConversations.Remove(invite);SaveRevision++;continue;}
            if(ActiveTalkers+2>Settings.Minds.ActiveTalkers)break;
            // Invitations preserve interest, not a right to teleport or interrupt work.
            if(!CanSee(first!,second!.Position)&&!CanHear(first!,second!.Position))continue;
            if(IsWorkingAction(first!.Action)||IsWorkingAction(second!.Action)||HasCommittedPhysicalGoal(first.Id)||HasCommittedPhysicalGoal(second.Id)||_friendVisits.ContainsKey(first.Id)||_friendVisits.ContainsKey(second.Id))continue;
            WaitingConversations.Remove(invite);BeginConversation(first,second,invite.Opening);SaveRevision++;
        }
    }
    private void RestoreConversationAdmission(List<ConversationInvitation>? saved)
    {
        WaitingConversations.Clear();if(saved==null)return;var owners=new HashSet<Guid>();
        if(saved.Count>500)throw new InvalidDataException("Too many waiting conversations");
        foreach(var item in saved)
        {
            if(item==null||item.Id==Guid.Empty||item.FirstId==item.SecondId||!owners.Add(item.FirstId)||!owners.Add(item.SecondId)||!Creatures.Any(f=>f.Id==item.FirstId)||!Creatures.Any(f=>f.Id==item.SecondId)||item.Opening is not{Length:>0 and <=SpeechLimits.GameplayCharacters}||!double.IsFinite(item.Created)||!double.IsFinite(item.Expires)||item.Created<0||item.Created>Time+.01||item.Expires<item.Created||item.Expires-item.Created>45.01)throw new InvalidDataException("Invalid waiting conversation");
            WaitingConversations.Add(item);
        }
    }
}
