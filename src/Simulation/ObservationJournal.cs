namespace Fronglet.Simulation;

public sealed partial class Frong
{
    public List<PerceptionEvent> EventJournal {get;}=[];
}
public sealed record InfluenceNode(Guid PersonId,Guid? LooksUpTo,string Role,float Confidence,string Basis,Guid[] Evidence);
public sealed partial class SimulationWorld
{
    private void JournalObservation(Frong self,PerceptionEvent observation)
    {self.EventJournal.Add(observation);while(self.EventJournal.Count>160)self.EventJournal.RemoveAt(0);SaveRevision++;}
    public InfluenceNode[] PerceivedHierarchy(Frong observer)
    {
        var known=observer.Beliefs.Keys.Concat(observer.Relationships.Keys).Concat(observer.EventJournal.SelectMany(p=>new[]{p.SubjectId,p.TargetId}).Where(id=>id.HasValue).Select(id=>id!.Value)).Append(observer.Id).Where(id=>Creatures.Any(f=>f.Id==id)).Distinct().ToArray();
        var result=new List<InfluenceNode>();
        foreach(var id in known)
        {
            var evidence=observer.EventJournal.Where(p=>p.SubjectId==id||p.SourceId==id||p.TargetId==id).ToArray();
            var skill=evidence.Where(p=>p.Direct&&p.SourceId==id&&p.Type is "work_completed" or "gift" or "trade").ToArray();
            var followers=observer.EventJournal.Where(p=>p.Type=="deference"&&p.TargetId==id&&p.SubjectId!=id).Select(p=>p.SubjectId).Distinct().Count();
            int gatherings=evidence.Count(p=>p.Direct&&p.Type=="group_organized"&&p.SubjectId==id);
            bool older=evidence.Any(p=>p.Direct&&p.Type=="older_companion"&&p.SubjectId==id);
            string role=id==observer.Id?"myself":followers>=3&&gatherings>=2?"possible big boss":gatherings>=2||followers>=2?"possible organizer / manager":older&&skill.Length>=2?"elder-like companion":skill.Length>=2?observer.Relationships.GetValueOrDefault(id,50)>=70?"someone I look up to":"helpful / skilled companion":"acquaintance";
            Guid? parent=observer.EventJournal.Where(p=>p.Type=="deference"&&p.SubjectId==id&&p.TargetId is {} leader&&leader!=id&&known.Contains(leader)).GroupBy(p=>p.TargetId).OrderByDescending(g=>g.Count()).ThenByDescending(g=>g.Max(p=>p.Time)).FirstOrDefault()?.Key;
            if(id==observer.Id&&parent==null)parent=known.Where(other=>other!=observer.Id&&observer.Relationships.GetValueOrDefault(other,50)>=70&&observer.EventJournal.Count(p=>p.Direct&&p.SourceId==other&&p.Type is "work_completed" or "gift")>=2).OrderByDescending(other=>observer.Relationships.GetValueOrDefault(other)).Select(other=>(Guid?)other).FirstOrDefault();
            float confidence=role=="acquaintance"?.15f:Math.Min(.9f,.3f+skill.Length*.05f+followers*.1f+gatherings*.1f);
            result.Add(new(id,parent,role,confidence,$"Personally observed skill/help: {skill.Length}; gatherings: {gatherings}; people heard expressing deference: {followers}. These are my impressions, not assigned ranks.",evidence.Select(e=>e.Id).Where(e=>e!=Guid.Empty).Distinct().TakeLast(12).ToArray()));
        }
        // Contradictory social impressions are possible; render a forest, never a cyclic tree.
        foreach(var node in result.ToArray())
        {
            var visited=new HashSet<Guid>{node.PersonId};Guid? at=node.LooksUpTo;
            while(at is {} person){if(!visited.Add(person)){int index=result.FindIndex(n=>n.PersonId==node.PersonId);result[index]=node with{LooksUpTo=null};break;}at=result.Find(n=>n.PersonId==person)?.LooksUpTo;}
        }
        return result.ToArray();
    }
    private void NoticeSocialSignals(Frong speaker,ConversationState session,ConversationLine line)
    {
        if(line.RecipientId is not {} respected)return;
        if(!new[]{"look up to","follow your","follow you","trust your","you lead","learn from you","you know more"}.Any(s=>line.Text.Contains(s,StringComparison.OrdinalIgnoreCase)))return;
        foreach(var observer in Creatures.Where(f=>line.HeardBy?.Contains(f.Id)==true&&!f.IsDead))
                Notice(observer,"deference:"+line.Id,line.Id!.Value,"deference",speaker.Id,speaker.Position,.25f,speaker.Name+" said to "+(Creatures.Find(f=>f.Id==respected)?.Name??"someone")+": "+line.Text,false,speaker.Id,respected);
    }
}
