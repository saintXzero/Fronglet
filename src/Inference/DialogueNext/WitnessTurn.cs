using System.Text;
using System.Text.RegularExpressions;
using Fronglet.Inference;
using Fronglet.Simulation;

namespace Fronglet.Inference
{
    // No saved knowledge and no embedding of the whole journal. Read only the active actor's
    // own journal, not world events; Dir=true on a generated "self_review" is NOT world proof.
    public sealed record WitnessRecord(Guid Id,string Kind,string Text,Guid? Source);
    internal static partial class WitnessTurn
    {
        private const RegexOptions Opt=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.NonBacktracking;
        private static readonly Regex AboutEvent=new(@"\b(?:observed|seen|saw|witnessed|built|made|delivered|did we|did you (?:bring|give|deliver|finish|find|make|build|gather|return|manage)|remember when|happened|have you ever)\b",Opt);
        private static readonly Regex General=new(@"\bwhat\s+(?:(?:have|had|did)\s+you\s+(?:actually\s+)?(?:observed|seen|witnessed|made|built|delivered)|happened)\b",Opt);
        private static readonly Regex AboutHeard=new(@"\b(?:heard|hear|told|tell me what .*said)\b",Opt);
        private static readonly Regex Terms=new(@"[\p{L}\p{N}]+",Opt);
        private static readonly HashSet<string> Stops=new(("a an as by do did we us with you your I me my they their them remember when "+
            "that the this together have has had really actually what where how about once happened ever seen saw witnessed observed built made "+
            "Ive I've have you would could tell said other someone did it our who was were is are").Split(' ',StringSplitOptions.RemoveEmptyEntries),StringComparer.OrdinalIgnoreCase);
        private static HashSet<string> KeyWords(string text)=>Terms.Matches(text).Select(m=>m.Value.ToLowerInvariant()).Where(s=>s.Length>2&&!Stops.Contains(s)).Take(32).ToHashSet(StringComparer.Ordinal);
        internal static WitnessRecord[] Capture(IEnumerable<PerceptionEvent> journal)
        {
            // Use record order, not an untrusted timestamp. Never truncate a quotation into a different claim.
            var result=new List<WitnessRecord>();var seen=new HashSet<Guid>();
            foreach(var e in journal.TakeLast(32).Reverse())
            {
                if(e.Id==Guid.Empty||e.Description.Length is <1 or >220)continue;
                string? kind=(e.Direct,e.Type) switch{
                    (true,"discovery" or "work_completed" or "gift" or "trade" or "injury" or "corpse" or "death" or "item" or "resource")=>"observed",
                    (false,"report" or "reported_claim")=>"heard", _=>null};
                if(kind!=null&&seen.Add(e.Id)&&result.Count(x=>x.Kind==kind)<3)result.Add(new(e.Id,kind,e.Description,e.SourceId));
                if(result.Count==6)break;
            }
            return result.ToArray();
        }
        // Split only one clearly marked final question after a statement. If there are multiple questions,
        // quoted delimiters, or trailing material, preserve the original audible words intact.
        internal static string Focus(string line)
        {
            if(line.Count(ch=>ch=='?')!=1||!line.TrimEnd().EndsWith('?')||line.IndexOfAny(['"','“','”'])>=0)return line;
            int k=line.LastIndexOfAny(['.','!',';']);
            if(k<0)return line;string tail=line[(k+1)..].Trim();
            return Regex.IsMatch(tail,@"^(?:what|which|who|why|where|when|how|do|does|did|can|could|would|is|are|have)\b",Opt)?tail:line;
        }
        internal static bool IsMaterialQuestion(string question)=>AboutEvent.IsMatch(question)||AboutHeard.IsMatch(question);
        internal static IReadOnlyList<WitnessRecord> Relevant(TypedSpeechPacket p,string question)
        {
            if(!IsMaterialQuestion(question)||p.WitnessEvidence==null)return [];
            var words=KeyWords(question);
            var candidates=p.WitnessEvidence.Select((r,i)=>(r,i,score:KeyWords(r.Text).Count(words.Contains)))
                .Where(x=>x.score>0||General.IsMatch(question)).OrderByDescending(x=>x.score).ThenBy(x=>x.i);
            // At most one observation and one genuinely attributed report. A report, even
            // if relevant, must never be shown in place of a personal observation.
            return candidates.GroupBy(x=>x.r.Kind).Select(g=>g.First().r).OrderBy(r=>r.Kind=="observed"?0:1).ToArray();
        }
        internal static object[] Messages(DecisionContext c,ModelProfile profile,string instruction,string repair,TypedSpeechView v)
        {
            var p=v.Packet;var q=p.OpenQuestion;var current=q??p.LatestOther;
            bool answered=c.TurnState is {ResponseAttempted:true} st&&q==null&&current?.MessageId!=null&&st.QuestionId==current.MessageId;
            if(answered)current=null;
            string focus=q!=null?Focus(q.Text):current?.Text??"";
            var role=new StringBuilder(instruction).Append("\nYou are ").Append(v.Alias(c.CreatureId)).Append(", a ").Append(c.Species).AppendLine(" Frong.");
            var peers=(c.GroupMembers??(c.Nearby==null?[]:[c.Nearby])).Where(x=>x.Id!=c.CreatureId).ToArray();
            role.AppendLine("Speak to "+string.Join(", ",peers.Select(x=>v.Alias(x.Id)))+".");
            if(peers.Length>1)role.AppendLine("Recipients: "+string.Join(", ",peers.Select(x=>v.Code(x.Id)+"="+v.Alias(x.Id)))+"; all=everyone.");
            role.Append(c.ConversationMode&&c.CanLeaveConversation?"You can leave instead of speaking. ":"Stay for this turn. ");
            role.Append(c.SpeechCharacterLimit<=100?"Speak briefly, under 100 characters.":"Use a short spoken reply.");
            role.Append(" Wishes and reports are not things you personally saw or did.");
            // Preserve a salient bodily need without appending mixed-provenance retrieval, quoted
            // instructions, another person's narration or a generated plan as a physical result.
            if(c.SocialIntent?.Needs is {Length:>0 and <=180} need)role.AppendLine().Append(need);
            if(c.CanGatherFood&&Regex.IsMatch(focus,@"\b(food|eat|hungry|berries)\b",Opt))role.AppendLine().Append("You could gather food; offering is not delivering.");
            if(c.Concern is {Type:"attack" or "injury" or "corpse" or "death",Description.Length:>0 and <=180} danger)
                role.AppendLine().Append(danger.Direct?"Personally noticed: ":"Unverified warning: ").Append(TypedSpeechView.Quote(danger.Description));
            var user=new List<string>();
            // Preserve a small amount of real conversation continuity, only on an ongoing topic.
            // Never reopen an answered question or supply the previous answer to copy on a new topic.
            if(q==null&&current!=null&&c.TurnState is {ResponseAttempted:false,TopicStatus:"continuing"}&&
                p.LastOwn is {} last&&last.Ordinal<current.Ordinal&&last.Text.Length<=120&&!last.Text.Contains('?')&&
                profile.ContextLength-ModelRequestPolicy.EstimatePromptTokens(role.ToString()+last.Text+current.Text+repair)>
                    Math.Min(profile.MaxOutputTokens,SpeechLimits.OutputTokens)+(profile.EnableThinking?profile.ReasoningTokenBudget:0)+180)
                user.Add("Your last contribution on this topic: "+TypedSpeechView.Quote(last.Text));
            string activity;
            var bound=GroundedTurn.From(c);
            if(q!=null&&bound.Subject.HasValue)
            {
                if(bound.Quote!=null&&bound.QuoteOwner is {} owner)
                    user.Add((owner==c.CreatureId?"Your earlier preference: ":v.Alias(owner)+" told you: ")+TypedSpeechView.Quote(bound.Quote));
                else if(bound.Subject!=c.CreatureId)user.Add("No matching earlier preference from the questioner is available to you.");
                activity=bound.Subject==c.CreatureId?"Answer for yourself. A preference can change.":"Reply to the person about their own words, not yours.";
            }
            else if(q!=null&&IsMaterialQuestion(focus))
            {
                var facts=Relevant(p,focus);
                foreach(var e in facts)
                    user.Add((e.Kind=="observed"?"You directly noticed: ":v.KnownAlias(e.Source) is {} from?"Only a report from "+from+": ":"Only a report: ")+TypedSpeechView.Quote(e.Text));
                // This field can include a verified refusal, failure or partial result, not just success.
                // Keep it separate from witnessed events. A matching negative outcome is evidence too.
                bool relatedOutcome=c.ActionOutcome is {Length:>0 and <=200} outcome&&(General.IsMatch(focus)||KeyWords(outcome).Overlaps(KeyWords(focus)));
                if(relatedOutcome)user.Add("Your plan's recorded outcome (possibly unsuccessful): "+TypedSpeechView.Quote(c.ActionOutcome));
                if(facts.All(r=>r.Kind!="observed")&&!relatedOutcome)user.Add("No matching personal observation or recorded action outcome is available for this turn.");
                if(AboutHeard.IsMatch(focus)&&facts.Count==0)
                {
                    var previous=p.Window.LastOrDefault(l=>l.Ordinal<q.Ordinal&&l.MessageId!=q.MessageId&&l.SpeakerId==q.SpeakerId);
                    if(previous!=null&&previous.Text.Length<=180)user.Add("You heard "+v.Alias(previous.SpeakerId)+" say: "+TypedSpeechView.Quote(previous.Text));
                }
                activity="Answer from what you really know. Someone mentioning an event does not establish that it happened.";
            }
            else if(q!=null)activity="Answer the question itself. If it asks what you would do, that is a possibility, not something already done.";
            else if(answered)activity="Your reply already reached them. Say something new or finish if you want.";
            else if(c.TurnState?.TopicStatus=="fatigued"||bound.Move=="change-or-close")activity="This has come up before. Change the subject, disagree or finish if allowed.";
            else if(current!=null)activity="Respond to this turn, not an earlier question.";
            else activity="Begin with something on your mind.";
            // The planner has already run under its ordinary budget. Retain its valid conversational
            // goal only when no question takes precedence; no generated summary becomes world evidence.
            if(q==null&&v.WitnessPlanGoal is {} goal){
                string? suggestion=goal switch{"ask"=>"You could ask about this.","share"=>"You could share your view.","clarify"=>"You could ask what they meant.","help"=>"You could offer help.","answer"=>"You could respond directly.",_=>null};
                if(suggestion!=null)activity+=" "+suggestion;
            }
            if(current!=null)user.Add(v.Alias(current.SpeakerId)+(q!=null?" asks":" says")+v.Address(current)+": "+TypedSpeechView.Quote(focus));
            user.Add(activity+repair);
            return [new{role="system",content=role.ToString()},new{role="user",content=string.Join('\n',user)}];
        }
    }
}

namespace Fronglet.Simulation
{
    public sealed partial class SimulationWorld
    {
        // Captures evidence for a disposable evaluation or explicitly enabled launch only; not saved.
        public bool SpeechWitnessEvidenceEnabled {get;set;}
    }
}
