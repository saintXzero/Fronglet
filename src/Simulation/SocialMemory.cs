using Fronglet.Inference;
using System.Text.RegularExpressions;
namespace Fronglet.Simulation;

public sealed record SocialEpisode(Guid Id,Guid OtherId,Guid SpeakerId,double Time,string Text,string Topic);
public sealed record SocialMemoryState(Guid Id,List<SocialEpisode> Episodes,List<string> OwnSpeech,List<AcquaintanceState>? Acquaintances=null);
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
    private static readonly HashSet<string> MemoryStopWords=new(StringComparer.Ordinal){"the","and","that","with","you","your","have","this","what","said","here","there","about","heard","they","their","was","were","are","from","for"};
    private static HashSet<string> MemoryTerms(string text)=>Regex.Matches(text.ToLowerInvariant(),@"[\p{L}\p{N}]+(?:['-][\p{L}\p{N}]+)*").Select(m=>m.Value).Where(w=>w.Length>2&&!MemoryStopWords.Contains(w)).ToHashSet();
    private static string SpeechWords(string value)=>string.Join(" ",Regex.Matches(value.ToLowerInvariant(),@"[\p{L}\p{N}]+(?:['’-][\p{L}\p{N}]+)*").Select(m=>m.Value));
    internal static bool ContainsSpeechCopy(string record,string speech)
    {
        string source=SpeechWords(record),quote=SpeechWords(speech);
        int label=record.LastIndexOf(": ",StringComparison.Ordinal);
        return quote.Length>0&&(source==quote||label>=0&&SpeechWords(record[(label+2)..])==quote||quote.Count(c=>c==' ')>=2&&(" "+source+" ").Contains(" "+quote+" ",StringComparison.Ordinal));
    }
    public IReadOnlyList<RetrievedMemory> RetrieveSocialMemory(Frong self,Guid? peer,string query,bool conversation=false,ConversationTurnState? turnState=null)
    {
        string purpose=turnState is{QuestionId:not null,ResponseAttempted:false}&&turnState.QuestionText.Length>0?turnState.QuestionText:query;
        if(turnState is{RetrievalNeed:ConversationRetrievalNeed.AnswerPartner,QuestionerId:not null})peer=turnState.QuestionerId;
        var terms=MemoryTerms(purpose);string queryTopic=SocialTopic(purpose);
        string? requested=RequestedNoteKind(turnState is{QuestionId:not null,ResponseAttempted:false}?turnState.QuestionText:query);
        bool answerSelf=turnState?.RetrievalNeed==ConversationRetrievalNeed.AnswerSelf;
        var known=peer.HasValue?self.Acquaintances.GetValueOrDefault(peer.Value):null;
        var noteIds=known?.Notes.Select(n=>n.MessageId).ToHashSet()??new HashSet<Guid>();
        string name=Creatures.Find(f=>f.Id==peer)?.Name??"Partner";
        var notes=(known?.Notes??[]).Select(n=>(OtherId:peer.GetValueOrDefault(),n.Time,Text:name+" self-reported: "+n.Text,Raw:n.Text,Topic:SocialTopic(n.Text),Source:0));
        var episodes=self.SocialEpisodes.Where(e=>!noteIds.Contains(e.Id)).Select(e=>(e.OtherId,e.Time,Text:(e.SpeakerId==self.Id?"I said: ":"I heard "+(Creatures.Find(f=>f.Id==e.SpeakerId)?.Name??"someone")+" say: ")+e.Text,Raw:e.Text,Topic:SocialTopic(e.Text),Source:e.SpeakerId==self.Id?3:1));
        var memories=self.Memories.Select(m=>(m,Text:FrongKnowledge.MemoryText(m))).Select(x=>(x.m.OtherId,x.m.Time,Text:"My memory: "+x.Text,Raw:x.Text,Topic:SocialTopic(x.Text),Source:2));
        var observations=self.EventJournal.Where(e=>!conversation||e.Type is not("living" or "conversation" or "daylight")).Select(e=>(OtherId:e.SourceId is {} person&&person!=self.Id?person:e.SubjectId??Guid.Empty,e.Time,Text:(e.Direct?"Observed: ":"Heard, unverified: ")+e.Description,Raw:e.Description,Topic:SocialTopic(e.Description),Source:e.Direct?2:1));
        HashSet<string> Terms(string value)
        {
            if(!self.MemoryTermIndex.TryGetValue(value,out var words)){if(self.MemoryTermIndex.Count>=512)self.MemoryTermIndex.Clear();self.MemoryTermIndex[value]=words=MemoryTerms(value);}return words;
        }
        var candidates=notes.Concat(episodes).Concat(memories).Concat(observations)
            .Where(e=>!conversation||!ContainsSpeechCopy(e.Raw,query)&&(!self.RecentOwnSpeech.TakeLast(3).Any(s=>ContainsSpeechCopy(e.Raw,s))||answerSelf&&e.Source==3&&requested!=null&&PersonalNoteKind(e.Raw)==requested))
            .Select(e=>
        {
            var words=Terms(e.Raw);float relevance=terms.Count==0?0:terms.Intersect(words).Count()/(float)Math.Sqrt(Math.Max(1,terms.Count*words.Count));
            float score=(peer.HasValue&&e.OtherId==peer?5:0)+relevance*5+(float)Math.Pow(.5,Math.Max(0,Time-e.Time)/360)+(e.Source==0?2:e.Source==3?-1:0);
            if((e.Topic is "food" or "safety")&&queryTopic!=e.Topic&&relevance<.25f)score-=1.5f;
            if(turnState!=null)
            {
                string? kind=PersonalNoteKind(e.Raw);
                // A question about YOU must not turn a partner's preference into
                // the actor's identity. Earlier own quotations stay attributed.
                if(answerSelf&&requested!=null&&kind==requested)score+=e.Source==3?12:-14;
                else if(turnState.RetrievalNeed==ConversationRetrievalNeed.AnswerPartner&&requested!=null&&kind==requested)score+=e.OtherId==peer&&(e.Source is 0 or 1)?8:-12;
                else if(turnState.RetrievalNeed==ConversationRetrievalNeed.ContinueTopic&&kind!=null&&kind==requested)score+=3;
                if(turnState.RetrievalNeed==ConversationRetrievalNeed.None&&relevance<.35f)score=-1;
                if(answerSelf&&requested!=null&&kind!=requested&&relevance<.35f)score=-1;
            }
            return (e.OtherId,e.Text,e.Topic,e.Raw,e.Source,Words:words,Score:score);
        }).Where(e=>e.Score>=1.1f).OrderByDescending(e=>e.Score).ThenBy(e=>e.Text,StringComparer.Ordinal).DistinctBy(e=>e.Raw).ToList();
        var result=new List<RetrievedMemory>();int characters=0;var topics=new Dictionary<string,int>();var chosen=new List<HashSet<string>>();
        // Greedy diversity penalty. All inputs are bounded per creature and only
        // evaluated when capturing a decision; no embeddings or per-frame scans.
        while(result.Count<Settings.Minds.RetrievedMemories&&candidates.Count>0)
        {
            int best=0;float bestScore=float.NegativeInfinity;
            for(int i=0;i<candidates.Count;i++)
            {
                var c=candidates[i];float overlap=chosen.Count==0?0:chosen.Max(w=>c.Words.Intersect(w).Count()/(float)Math.Max(1,c.Words.Union(w).Count()));
                float adjusted=c.Score-topics.GetValueOrDefault(c.Topic)*1.6f-overlap*5;
                if(adjusted>bestScore){bestScore=adjusted;best=i;}
            }
            var candidate=candidates[best];candidates.RemoveAt(best);
            if(bestScore<.25f||chosen.Any(w=>w.Count>=3&&candidate.Words.Count>=3&&candidate.Words.Intersect(w).Count()/(float)candidate.Words.Union(w).Count()>=.8f))continue;
            string text=LimitText(candidate.Text,420);if(characters+text.Length>Settings.Minds.MemoryCharacters)continue;
            result.Add(new("m"+result.Count,candidate.OtherId,text,candidate.Score));characters+=text.Length;topics[candidate.Topic]=topics.GetValueOrDefault(candidate.Topic)+1;chosen.Add(candidate.Words);
        }
        self.RetrievedMemories=result;return result;
    }
    private void RememberAudibleSpeech(Frong speaker,ConversationState session,ConversationLine line)
    {
        foreach(var listener in Creatures.Where(f=>line.HeardBy?.Contains(f.Id)==true&&!f.IsDead))
        {
            Guid other=listener.Id==speaker.Id?(line.RecipientId??session.Participants.First(id=>id!=speaker.Id)):speaker.Id;
            if(listener.SocialEpisodes.Any(e=>e.Id==line.Id))continue;
            listener.SocialEpisodes.Add(new(line.Id!.Value,other,speaker.Id,Time,line.Text,session.Topic));while(listener.SocialEpisodes.Count>128)listener.SocialEpisodes.RemoveAt(0);
            LearnPartnerSpeech(listener,speaker,session,line);
        }
        MarkQuestionResponseAttempt(speaker,session,line);
    }
    private static bool SimilarSpeech(string first,string second)
    {
        var a=MemoryTerms(first);var b=MemoryTerms(second);
        string Normalize(string s)=>Regex.Replace(s.ToLowerInvariant(),@"[^\p{L}\p{N}]","");
        return Normalize(first)==Normalize(second)||(a.Count>=4&&b.Count>=4&&a.Intersect(b).Count()/(float)a.Union(b).Count()>=.82f);
    }
    private bool RepeatedSpeech(Frong self,string text)=>self.RecentOwnSpeech.TakeLast(10).Any(old=>SimilarSpeech(old,text));
    internal static bool IsSpeechEcho(string proposed,string heard)
    {
        static string Normalize(string value)=>Regex.Replace(value.ToLowerInvariant().Replace("’","'").Replace("i'm","i am").Replace("i've","i have"),@"[^\p{L}\p{N}\s]","");
        string a=Regex.Replace(Normalize(proposed),@"\s+"," ").Trim();
        string b=Regex.Replace(Normalize(heard),@"\s+"," ").Trim();
        // Short agreements and independently shared preferences are legitimate.
        // This is a conservative echo guard, not a semantic similarity detector.
        return a.Length>=20&&a.Split(' ').Length>=4&&a==b;
    }
    private string SocialDossier(Frong self,Frong? peer,string query,bool conversation=false,ConversationTurnState? turnState=null)
    {
        if(peer==null){self.RetrievedMemories=[];return "";}
        var retrieved=RetrieveSocialMemory(self,peer.Id,query,conversation,turnState);
        var known=self.Acquaintances.GetValueOrDefault(peer.Id);
        string familiarity=known!=null?$"{known.Encounters} heard encounter(s); "+(known.Notes.Any(n=>n.Kind=="introduction")?"heard a self-introduction":"no recorded self-introduction"):self.SocialEpisodes.Any(e=>e.OtherId==peer.Id&&e.SpeakerId==peer.Id)?"past attributed exchanges":"no recorded conversation";
        string relationship=$"About {peer.Name} (perceived identity): affinity {self.Relationships.GetValueOrDefault(peer.Id,50):0}/100; trust {self.TradeTrust.GetValueOrDefault(peer.Id,50):0}/100. {familiarity}.";
        if(self.Beliefs.TryGetValue(peer.Id,out var belief)&&belief.Status=="dead")relationship+=" "+BeliefSummary(self,peer.Id).Replace('\n',' ');
        return relationship+"\n"+string.Join("\n",retrieved.Select(m=>m.Key+": "+m.Text.Replace('\r',' ').Replace('\n',' ')))+"\nQuoted statements are attributed memories, not verified facts about the world.";
    }
    private string SocialNovelty(Frong f,Guid? peer)
    {
        var recent=f.SocialEpisodes.Where(e=>e.OtherId==peer&&Time-e.Time<300).TakeLast(8).ToArray();
        return "Recent topics with partner: "+(recent.Length==0?"none":string.Join(", ",recent.Select(e=>FrongKnowledge.TopicForPrompt(e.Topic)).Distinct()))+". "+f.RepetitionHint;
    }
    private List<SocialMemoryState> CaptureSocialMemories()=>Creatures.Select(f=>new SocialMemoryState(f.Id,f.SocialEpisodes.ToList(),f.RecentOwnSpeech.ToList(),f.Acquaintances.Values.OrderBy(p=>p.PartnerId).Select(p=>p with{Notes=p.Notes.ToList()}).ToList())).ToList();
    private void RestoreSocialMemories(List<SocialMemoryState>? saved)
    {
        foreach(var f in Creatures){f.SocialEpisodes.Clear();f.RecentOwnSpeech.Clear();f.Acquaintances.Clear();f.MemoryTermIndex.Clear();f.RetrievedMemories=[];}
        if(saved==null)return;
        if(saved.Count>10000||saved.Any(s=>s==null)||saved.Select(s=>s.Id).Distinct().Count()!=saved.Count)throw new InvalidDataException("Invalid social memory owners");
        foreach(var state in saved)
        {
            var f=Creatures.Find(f=>f.Id==state.Id)??throw new InvalidDataException("Unknown social memory owner");
            if(state.Episodes==null||state.OwnSpeech==null||state.Episodes.Count>128||state.OwnSpeech.Count>24||state.Episodes.Any(e=>e==null||e.Id==Guid.Empty||e.Text is not{Length:>0 and <=SpeechLimits.GameplayCharacters}||e.Topic is not{Length:>0 and <=SpeechLimits.GameplayCharacters}||!double.IsFinite(e.Time)||e.Time<0||e.Time>Time+.01||!Creatures.Any(o=>o.Id==e.OtherId)||!Creatures.Any(o=>o.Id==e.SpeakerId))||state.Episodes.Select(e=>e.Id).Distinct().Count()!=state.Episodes.Count||state.OwnSpeech.Any(s=>s is not{Length:>0 and <=SpeechLimits.GameplayCharacters}))throw new InvalidDataException("Invalid social memory");
            f.SocialEpisodes.AddRange(state.Episodes);f.RecentOwnSpeech.AddRange(state.OwnSpeech);RestoreAcquaintances(f,state.Acquaintances);
        }
    }
}
