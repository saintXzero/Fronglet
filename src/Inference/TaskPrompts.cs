using System.Text;
using System.Text.RegularExpressions;
using Fronglet.Simulation;

namespace Fronglet.Inference;

public sealed partial class LocalInferenceProvider
{
    // Evaluation only: never persisted or exposed as a gameplay switch. The
    // baseline builders remain available for paired requests with identical inputs.
    internal bool LegacyPromptsForEvaluation {get;init;}
    private static string CompactActionPrompt(DecisionContext c,List<string> actions)
    {
        var text=new StringBuilder($"{c.Name}, {c.Species} Frong. Hunger {(int)c.Hunger}/100 (high=hungry); energy {(int)c.Energy}/100 (low=tired).\n");
        if(c.NearestFood!=null)text.AppendLine("Food seen: eat.");
        if(c.FriendToVisit is {} friend)text.AppendLine("Remembered friend: "+friend.Name+". seek_friend walks to their last known location to talk.");
        if(c.Nearby!=null&&c.SocialOpportunity)text.AppendLine("Nearby: "+c.Nearby.Name+"; speak starts a conversation.");
        if(c.Concern!=null)text.AppendLine((c.Concern.Direct?"Observed: ":"Reported: ")+c.Concern.Description);
        if(c.NearbyConversationId!=null)text.AppendLine("Nearby group: join or listen.");
        if(c.WorkOpportunity)text.AppendLine("Work is available.");
        if(c.SettlementOffers!=null)foreach(var (offer,index) in c.SettlementOffers.Select((o,i)=>(o,i)))text.AppendLine("settle"+index+": "+offer.Label);
        if(c.Economy!=null)foreach(var (option,index) in c.Economy.Select((o,i)=>(o,i)))text.AppendLine("item"+index+": "+option.Label);
        if(c.SocialIntent is {} intent&&c.Hunger<65&&c.Energy>35&&c.Concern==null)
        {
            if(intent.Traits.Length>0)text.AppendLine("Traits: "+intent.Traits);
            if(intent.RelevantObservation.Length>0)text.AppendLine(intent.RelevantObservation);
            else if(c.RecentMemory is {} memory&&memory.Length<=180)text.AppendLine("Memory: "+memory);
        }
        text.Append("Allowed actions: ").Append(string.Join(", ",actions)).Append(". Choose one.");return text.ToString();
    }
    private static string FirstLine(string value)=>value.Split('\n',2)[0].TrimEnd('\r');
    private static string FlattenEvidence(string value)=>value.Replace('\r',' ').Replace('\n',' ');
    private static (string Speaker,string Speech) LatestSpeech(DecisionContext c)
    {
        // The structured intent already selects a delivered, addressed utterance.
        // Never fall back to unaddressed history when it explicitly has no utterance.
        string heard=c.SocialIntent?.LatestOtherSpeech??(c.ConversationMessage??"").Split(" | ",StringSplitOptions.RemoveEmptyEntries).LastOrDefault(s=>!s.StartsWith(c.Name+": ",StringComparison.Ordinal))??"";
        int colon=heard.IndexOf(": ",StringComparison.Ordinal);
        if(colon>0)
        {
            string name=heard[..colon];
            if(name==c.Nearby?.Name||c.GroupMembers?.Any(p=>p.Id!=c.CreatureId&&p.Name==name)==true)return(name,heard[(colon+2)..]);
        }
        return(c.Nearby?.Name??"Other creature",heard);
    }
    private static string RelationshipContext(DecisionContext c)
    {
        string text=c.SocialIntent?.Relationship??"";
        // Older/test contexts can supply a plain evidence-based relationship line.
        // The production dossier contains numeric appraisal metadata; omit it.
        string first=FirstLine(c.SocialMemory);
        int colon=first.IndexOf(": ",StringComparison.Ordinal);
        if(first.StartsWith("About ",StringComparison.Ordinal)&&colon>=0&&!first.Contains("perceived identity",StringComparison.OrdinalIgnoreCase)&&!DossierSpeech.IsMatch(first))
            text+=(text.Length>0?" ":"")+first[(colon+2)..];
        return text;
    }
    private static string[] EvidenceLines(DecisionContext c)
    {
        var (_,heard)=LatestSpeech(c);
        var own=c.RecentOwnSpeech.Split(" | ",StringSplitOptions.RemoveEmptyEntries);
        var result=new List<string>();
        foreach(string raw in c.SocialMemory.Split('\n',StringSplitOptions.RemoveEmptyEntries))
        {
            string line=raw.TrimEnd('\r');int colon=line.IndexOf(": ",StringComparison.Ordinal);
            if(colon<2||line[0]!='m'||!line[1..colon].All(char.IsDigit))continue;
            string value=line[(colon+2)..];
            if(SimulationWorld.ContainsSpeechCopy(value,heard)||own.Any(s=>SimulationWorld.ContainsSpeechCopy(value,s))||c.Concern!=null&&SimulationWorld.ContainsSpeechCopy(value,c.Concern.Description))continue;
            if(c.Nearby!=null&&value.TrimEnd('.').Equals("Observed: "+c.Nearby.Name+" is nearby",StringComparison.OrdinalIgnoreCase))continue;
            if(result.Any(old=>old[(old.IndexOf(": ",StringComparison.Ordinal)+2)..]==value))continue;
            result.Add(line);if(result.Count==3)break;
        }
        return result.ToArray();
    }
    private static string EvidenceKey(string line)=>line[..line.IndexOf(':')];
    private static string EvidenceText(string line)=>line[(line.IndexOf(": ",StringComparison.Ordinal)+2)..];
    private static RetrievedMemory[] OfferedEvidence(DecisionContext c,string[] lines)=>
        (c.Evidence??Array.Empty<RetrievedMemory>()).Where(e=>lines.Any(l=>EvidenceKey(l)==e.Key&&EvidenceText(l)==FlattenEvidence(e.Text))).ToArray();
    private static string QuoteSpeech(string value)=>"\""+FlattenEvidence(value).Replace("\"","'")+"\"";
    private static string CompactSpeechPrompt(DecisionContext c,ModelProfile profile,PerceivedFrong[] people,SocialPlan? plan,int evidenceCount,bool includeExtras)
    {
        var intent=c.SocialIntent;var (speaker,heard)=LatestSpeech(c);
        var text=new StringBuilder($"You are {c.Name}. You are talking with {c.Nearby!.Name}, a different individual.\n");
        text.AppendLine("Private character notes, not dialogue:");
        if(c.SpeechCharacterLimit>100)text.AppendLine("This is a first-meeting chat with no world observations or earlier shared history. Ground and Sun are both small walking creatures with paws, legs and ears; the type names do not mean rooted or floating. Ask about interests, feelings or plans. Do not invent scenery, possessions or an earlier exchange.");
        if(includeExtras&&intent is {Traits.Length:>0})text.AppendLine("Your traits: "+intent.Traits+".");
        string relationship=RelationshipContext(c);if(relationship.Length>0&&relationship is not("You have heard them speak." or "You have heard them before." or "No earlier conversation heard."))text.AppendLine(relationship);
        string goal=intent?.Goal??(heard.Length>0?"Answer their question or react to what they said.":"Introduce yourself or learn one thing about them.");
        text.AppendLine(goal);
        if(intent is {Emotion.Length:>0})
        {
            string emotion=intent.Emotion;
            if(c.Concern!=null&&SimulationWorld.ContainsSpeechCopy(emotion,c.Concern.Description))
                emotion=emotion.Split(" Your appraisal: ",2,StringSplitOptions.None)[0];
            text.AppendLine(emotion);
        }
        if(intent is {Needs.Length:>0})text.AppendLine(intent.Needs);
        if(c.ActionOutcome.Length>0)text.AppendLine("Your actual recent action: "+c.ActionOutcome);
        if(c.CanGatherFood&&Regex.IsMatch(heard,@"\b(food|hungry|eat|berries)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))text.AppendLine("You can gather food and bring a portion back. Offer only if you want to; an explicit commitment can become a personal plan. Do not claim you have done it yet.");
        if(c.Concern is {} concern)text.AppendLine((concern.Direct?"You observed: ":"Someone reported, unverified: ")+FlattenEvidence(concern.Description));
        var lines=EvidenceLines(c).OrderByDescending(l=>plan?.Memory==EvidenceKey(l)).Take(evidenceCount).ToArray();
        if(lines.Length>0)
        {
            text.AppendLine("Earlier evidence (not new speech):");
            foreach(string evidence in lines)text.AppendLine(EvidenceText(evidence));
        }
        if(includeExtras&&lines.Length==0&&intent is {RelevantObservation.Length:>0}&&(heard.Length==0||!SimulationWorld.IsQuestion(heard))&&(c.Concern==null||!SimulationWorld.ContainsSpeechCopy(intent.RelevantObservation,c.Concern.Description)))text.AppendLine(intent.RelevantObservation);
        bool repetition=c.SocialNovelty.Contains("repeat",StringComparison.OrdinalIgnoreCase);
        if(includeExtras&&c.SpeechCharacterLimit<=100)
        {
            var prior=c.RecentOwnSpeech.Split(" | ",StringSplitOptions.RemoveEmptyEntries).TakeLast(repetition?2:1);
            string previous=string.Join(" | ",prior);
            text.AppendLine("My recent sentences to avoid: "+(previous.Length>0?QuoteSpeech(previous):"none"));
        }
        else if(c.RecentOwnSpeech.Length>0)text.AppendLine("Do not repeat your last sentence.");
        // Planning may prioritize one retained record. No positional memory keys
        // or contradictory cached intention are shown to the speaking model.
        if(plan!=null&&(plan.Memory=="none"||lines.Any(l=>EvidenceKey(l)==plan.Memory))&&!SimulationWorld.IsQuestion(heard))
            text.AppendLine("Optional approach: "+(plan.Goal switch{"answer"=>"answer them directly", "ask"=>"ask one related question", "share"=>"share your own view", "clarify"=>"clarify what they meant", _=>"offer appropriate help"})+".");
        if(includeExtras&&repetition)text.AppendLine("Try a genuinely different reply or subject.");
        text.AppendLine("Recipients: all = group; "+string.Join(", ",people.Select((p,i)=>"p"+i+" = "+p.Name))+".");
        text.AppendLine(c.ConversationMode&&c.CanLeaveConversation?"Leave true only for a natural ending or your own needs; otherwise leave false.":"Continue this exchange; leave false.");
        // Editable guidance is never erased to fit context.
        text.AppendLine(profile.SocialPrompt);
        if(Regex.IsMatch(heard,@"\b(body|paws?|legs?|fly|flying|wings?|shell|fur|furry|ears?|eyes?|lens|lenses)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))
            text.AppendLine("Body constraints (never recite): furry; two legs; paws; ears. Cannot fly. No shell.");
        text.Append("Past events, possessions and shared experiences need evidence. New feelings, preferences and wishes are fine. "+(c.SpeechCharacterLimit<=100?"Write your own complete reply, under 100 characters (roughly 12 words). ":"Aim for one to three short sentences, about 30–50 words. The reply has a 180-token budget including JSON. Finish your sentences. ")+"Answer their actual question, then optionally ask a different follow-up. Their statements describe them; do not adopt or echo their words. Never narrate who said what. If you have no past experience, say so or express a wish instead of inventing one.");
        return text.ToString();
    }
    private DecisionContext CompactPlanningContext(DecisionContext c)
    {
        var lines=EvidenceLines(c);var evidence=OfferedEvidence(c,lines);var valid=lines.Where(l=>evidence.Any(e=>e.Key==EvidenceKey(l))).ToArray();
        var (speaker,heard)=LatestSpeech(c);
        return c with{SocialMemory=RelationshipContext(c)+(valid.Length==0?"":"\n"+string.Join("\n",valid)),Evidence=evidence,ConversationMessage=heard.Length==0?null:speaker+" said "+QuoteSpeech(heard)};
    }
}
