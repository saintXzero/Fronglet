using System.Text.RegularExpressions;
namespace Fronglet.Simulation;

public sealed record SocialEpisode(Guid Id,Guid OtherId,Guid SpeakerId,double Time,string Text,string Topic);
public sealed record SocialMemoryState(Guid Id,List<SocialEpisode> Episodes,List<string> OwnSpeech);
public sealed record RetrievedMemory(string Key,Guid OtherId,string Text,float Score);
public sealed partial class Frong
{
    public List<SocialEpisode> SocialEpisodes {get;}=[];
    public List<string> RecentOwnSpeech {get;}=[];
    public IReadOnlyList<RetrievedMemory> RetrievedMemories {get;internal set;}=[];
    internal int RepeatedReplies;
    internal string RepetitionHint="";
    internal Dictionary<string,HashSet<string>> MemoryTermIndex {get;}=[];
}
public sealed partial class SimulationWorld
{
    private static HashSet<string> MemoryTerms(string text)=>Regex.Matches(text.ToLowerInvariant(),@"[\p{L}\p{N}]+(?:['-][\p{L}\p{N}]+)*").Select(m=>m.Value).Where(w=>w.Length>2&&!new[]{"the","and","that","with","you","your","have","this","what","said","here","there","about"}.Contains(w)).ToHashSet();
    public IReadOnlyList<RetrievedMemory> RetrieveSocialMemory(Frong self,Guid? peer,string query)
    {
        var terms=MemoryTerms(query);var episodes=self.SocialEpisodes.Select(e=>(e.Id,e.OtherId,e.Time,Text:(e.SpeakerId==self.Id?"I said: ":"I heard "+(Creatures.Find(f=>f.Id==e.SpeakerId)?.Name??"someone")+" say: ")+e.Text+" [topic: "+e.Topic+"]"))
            .Concat(self.Memories.Select((m,i)=>(Id:Guid.Empty,OtherId:m.OtherId,Time:m.Time,Text:"My memory: "+m.Text)))
            .Concat(self.EventJournal.Select(p=>(Id:p.Id,OtherId:p.SourceId is {} person&&person!=self.Id?person:p.SubjectId??Guid.Empty,Time:p.Time,Text:(p.Direct?"Observed: ":"Heard, unverified: ")+p.Description)));
        var candidates=episodes.Select(e=>
        {
            if(!self.MemoryTermIndex.TryGetValue(e.Text,out var words)){if(self.MemoryTermIndex.Count>=512)self.MemoryTermIndex.Clear();self.MemoryTermIndex[e.Text]=words=MemoryTerms(e.Text);}float relevance=terms.Count==0?0:terms.Intersect(words).Count()/(float)Math.Sqrt(Math.Max(1,terms.Count*words.Count));
            float score=(peer.HasValue&&e.OtherId==peer?5:0)+relevance*4+(float)Math.Pow(.5,Math.Max(0,Time-e.Time)/360);
            return (e.OtherId,e.Text,Score:score);
        }).Where(e=>e.Score>=1.1f).OrderByDescending(e=>e.Score).ThenBy(e=>e.Text,StringComparer.Ordinal).DistinctBy(e=>e.Text).ToList();
        var result=new List<RetrievedMemory>();int characters=0;
        foreach(var candidate in candidates)
        {
            if(result.Count>=Settings.Minds.RetrievedMemories)break;
            string text=candidate.Text.Length>420?candidate.Text[..420]+"…":candidate.Text;if(characters+text.Length>Settings.Minds.MemoryCharacters)continue;
            result.Add(new("m"+result.Count,candidate.OtherId,text,candidate.Score));characters+=text.Length;
        }
        self.RetrievedMemories=result;return result;
    }
    private void RememberAudibleSpeech(Frong speaker,ConversationState session,ConversationLine line)
    {
        speaker.RecentOwnSpeech.Add(line.Text);while(speaker.RecentOwnSpeech.Count>24)speaker.RecentOwnSpeech.RemoveAt(0);
        foreach(var listener in Creatures.Where(f=>line.HeardBy?.Contains(f.Id)==true&&!f.IsDead))
        {
            Guid other=listener.Id==speaker.Id?(line.RecipientId??session.Participants.First(id=>id!=speaker.Id)):speaker.Id;
            listener.SocialEpisodes.Add(new(line.Id!.Value,other,speaker.Id,Time,line.Text,session.Topic));while(listener.SocialEpisodes.Count>128)listener.SocialEpisodes.RemoveAt(0);
        }
    }
    private static bool SimilarSpeech(string first,string second)
    {
        var a=MemoryTerms(first);var b=MemoryTerms(second);
        string Normalize(string s)=>Regex.Replace(s.ToLowerInvariant(),@"[^\p{L}\p{N}]","");
        return Normalize(first)==Normalize(second)||(a.Count>=4&&b.Count>=4&&a.Intersect(b).Count()/(float)a.Union(b).Count()>=.82f);
    }
    private bool RepeatedSpeech(Frong self,string text)=>self.RecentOwnSpeech.TakeLast(10).Any(old=>SimilarSpeech(old,text));
    private string SocialDossier(Frong self,Frong? peer,string query)
    {
        if(peer==null){self.RetrievedMemories=[];return "";}
        var retrieved=RetrieveSocialMemory(self,peer.Id,query);
        string relationship=$"About {peer.Name}: affinity {self.Relationships.GetValueOrDefault(peer.Id,50):0}/100; trust {self.TradeTrust.GetValueOrDefault(peer.Id,50):0}/100. "+BeliefSummary(self,peer.Id)+" My social impression: "+(PerceivedHierarchy(self).FirstOrDefault(n=>n.PersonId==peer.Id)?.Role??"unfamiliar")+" (subjective).";
        return relationship+"\n"+string.Join("\n",retrieved.Select(m=>m.Key+": "+m.Text))+"\nQuoted statements are attributed memories, not verified facts about the world.";
    }
    private string SocialNovelty(Frong f,Guid? peer)
    {
        var recent=f.SocialEpisodes.Where(e=>e.OtherId==peer&&Time-e.Time<300).TakeLast(8).ToArray();
        return "Recently discussed with this person: "+(recent.Length==0?"no shared conversation yet":string.Join(", ",recent.Select(e=>e.Topic).Distinct()))+". Follow up on a specific remembered preference, plan or unresolved question; do not restart an old greeting. "+f.RepetitionHint;
    }
    private List<SocialMemoryState> CaptureSocialMemories()=>Creatures.Select(f=>new SocialMemoryState(f.Id,f.SocialEpisodes.ToList(),f.RecentOwnSpeech.ToList())).ToList();
    private void RestoreSocialMemories(List<SocialMemoryState>? saved)
    {
        foreach(var f in Creatures){f.SocialEpisodes.Clear();f.RecentOwnSpeech.Clear();}
        if(saved==null)return;
        if(saved.Count>10000||saved.Any(s=>s==null)||saved.Select(s=>s.Id).Distinct().Count()!=saved.Count)throw new InvalidDataException("Invalid social memory owners");
        foreach(var state in saved)
        {
            var f=Creatures.Find(f=>f.Id==state.Id)??throw new InvalidDataException("Unknown social memory owner");
            if(state.Episodes==null||state.OwnSpeech==null||state.Episodes.Count>128||state.OwnSpeech.Count>24||state.Episodes.Any(e=>e==null||e.Id==Guid.Empty||e.Text is not{Length:>0 and <=120}||e.Topic is not{Length:>0 and <=120}||!double.IsFinite(e.Time)||e.Time<0||e.Time>Time+.01||!Creatures.Any(o=>o.Id==e.OtherId)||!Creatures.Any(o=>o.Id==e.SpeakerId))||state.Episodes.Select(e=>e.Id).Distinct().Count()!=state.Episodes.Count||state.OwnSpeech.Any(s=>s is not{Length:>0 and <=120}))throw new InvalidDataException("Invalid social memory");
            f.SocialEpisodes.AddRange(state.Episodes);f.RecentOwnSpeech.AddRange(state.OwnSpeech);
        }
    }
}
