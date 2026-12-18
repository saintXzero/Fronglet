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
    private static string[] EvidenceLines(DecisionContext c,TypedSpeechView? typed=null)
    {
        var heard=typed==null?LatestSpeech(c).Speech:typed.Heard;
        var own=typed==null?c.RecentOwnSpeech.Split(" | ",StringSplitOptions.RemoveEmptyEntries):typed.Packet.Window.Concat(new[]{typed.Packet.LastOwn}.OfType<TypedSpeechLine>()).Where(l=>l.SpeakerId==c.CreatureId).Select(l=>l.Text).ToArray();
        var result=new List<string>();
        foreach(string raw in c.SocialMemory.Split('\n',StringSplitOptions.RemoveEmptyEntries))
        {
            string line=raw.TrimEnd('\r');int colon=line.IndexOf(": ",StringComparison.Ordinal);
            if(colon<2||line[0]!='m'||!line[1..colon].All(char.IsDigit))continue;
            string value=line[(colon+2)..];
            // RetrievedMemory is an opaque existing memory row, not a delivered
            // message ID (OtherId is not necessarily its speaker). Preserve the
            // memory copy filter; only the speech inputs to it are typed.
            if(SimulationWorld.ContainsSpeechCopy(value,heard)||own.Any(s=>SimulationWorld.ContainsSpeechCopy(value,s))||(typed?.Facts??PromptTurnFacts(c)).Any(f=>SimulationWorld.ContainsSpeechCopy(value,f.Text))||c.Concern!=null&&SimulationWorld.ContainsSpeechCopy(value,c.Concern.Description))continue;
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
    private static readonly Dictionary<string,string> StyleActions=new(StringComparer.OrdinalIgnoreCase){["curious"]="explore new ideas",["reserved"]="keep to familiar interests",["sociable"]="enjoy company",["solitary"]="prefer quiet",["empathetic"]="notice their feelings",["detached"]="be matter-of-fact",["trusting"]="give them the benefit of doubt",["cautious"]="take time to trust",["ambitious"]="look for a next step",["content"]="enjoy simple things",["possessive"]="value your belongings",["generous"]="be willing to share",["easily frightened"]="be wary of danger"};
    private static string BehavioralStyle(string traits)=>string.Join("; ",traits.Split(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries).Where(StyleActions.ContainsKey).Take(2).Select(t=>StyleActions[t]));
    internal static string FormatCurrentActionOutcome(string outcome)=>outcome.StartsWith("Pledge outcome: ",StringComparison.Ordinal)
        ? outcome : "Actually done: "+outcome;
    private static string CompactSpeechPrompt(DecisionContext c,ModelProfile profile,PerceivedFrong[] people,SocialPlan? plan,int evidenceCount,bool includeExtras,TypedSpeechView? typed=null)
    {
        var intent=c.SocialIntent;var heard=typed==null?LatestSpeech(c).Speech:typed.Heard;
        string Name(PerceivedFrong p)=>typed?.Alias(p.Id)??p.Name;
        var text=new StringBuilder($"Your name is {c.Name}. You are a {c.Species} Frong, talking with "+string.Join(", ",people.Select(Name))+".\n");
        if(typed!=null&&typed.Alias(c.CreatureId)!=c.Name)text.AppendLine("Your conversation label: "+typed.Alias(c.CreatureId)+".");
        if(people.Length>1)text.AppendLine("Recipient codes: "+string.Join(", ",people.Select((p,i)=>"p"+i+"="+Name(p)))+"; all=everyone.");
        if(c.PreviewMode)text.AppendLine("First meeting; no earlier shared history or world observations.");
        bool alreadySpoke=typed?.AlreadySpoke??(c.ConversationMessage??"").Split(" | ",StringSplitOptions.RemoveEmptyEntries).Any(l=>l.StartsWith(c.Name+": ",StringComparison.Ordinal));
        string style=includeExtras&&!alreadySpoke&&!SimulationWorld.IsQuestion(heard)?BehavioralStyle(intent?.Traits??""):"";if(style.Length>0)text.AppendLine("Act naturally: "+style+". These are instructions, not your reply.");
        if(c.TurnState==null&&intent is{Goal.Length:>0}&&!SimulationWorld.IsQuestion(heard))text.AppendLine(intent.Goal.Split(". ",2,StringSplitOptions.None)[0].TrimEnd('.')+".");
        string relationship=RelationshipContext(c);if(relationship.Length>0&&relationship is not("You have heard them speak." or "You have heard them before." or "No earlier conversation heard."))text.AppendLine(relationship);
        if(intent is{Emotion.Length:>0})
        {
            string emotion=intent.Emotion;if(c.Concern!=null&&SimulationWorld.ContainsSpeechCopy(emotion,c.Concern.Description))emotion=emotion.Split(" Your appraisal: ",2,StringSplitOptions.None)[0];text.AppendLine(emotion);
        }
        if(intent is{Needs.Length:>0})text.AppendLine(intent.Needs);
        if(c.ActionOutcome.Length>0)text.AppendLine(FormatCurrentActionOutcome(c.ActionOutcome));
        if(c.CanGatherFood&&Regex.IsMatch(heard,@"\b(food|hungry|eat|berries)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))text.AppendLine("You could gather and share food. A promise is not a completed action.");
        if(c.Concern is{} concern)text.AppendLine((concern.Direct?"Observed: ":"Unverified report: ")+FlattenEvidence(concern.Description));
        foreach(var fact in typed?.Facts??PromptTurnFacts(c))text.AppendLine(typed==null?(fact.SpeakerId==c.CreatureId?"Earlier you said: ":"They earlier said: ")+QuoteSpeech(fact.Text):(fact.SpeakerId==c.CreatureId?"Earlier you said: ":typed.Alias(fact.SpeakerId)+" earlier said (self-report): ")+TypedSpeechView.Quote(fact.Text));
        var lines=EvidenceLines(c,typed).OrderByDescending(l=>plan?.Memory==EvidenceKey(l)).Take(evidenceCount).ToArray();
        foreach(string evidence in lines)text.AppendLine(EvidenceText(evidence));
        if(includeExtras&&lines.Length==0&&intent is{RelevantObservation.Length:>0}&&(heard.Length==0||!SimulationWorld.IsQuestion(heard))&&(c.Concern==null||!SimulationWorld.ContainsSpeechCopy(intent.RelevantObservation,c.Concern.Description)))text.AppendLine(intent.RelevantObservation);
        if(plan!=null&&(plan.Memory=="none"||lines.Any(l=>EvidenceKey(l)==plan.Memory))&&!SimulationWorld.IsQuestion(heard))text.AppendLine("Optional approach: "+(plan.Goal switch{"answer"=>"answer them directly","ask"=>"ask one related question","share"=>"share your own view","clarify"=>"clarify what they meant",_=>"offer appropriate help"})+".");
        if(c.TurnState?.TopicStatus=="fatigued"||c.TurnState==null&&c.SocialNovelty.Contains("repeat",StringComparison.OrdinalIgnoreCase))text.AppendLine("This topic has repeated. Move to a new detail or close naturally.");
        if(Regex.IsMatch(heard,@"\b(body|paws?|legs?|fly|flying|wings?|shell|fur|furry|ears?|eyes?|lens|lenses)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))text.AppendLine("Body constraints: two legs; paws; ears. Cannot fly. No shell.");
        text.AppendLine("Past events, possessions and shared experiences need evidence. New feelings, preferences and wishes are fine.");
        text.Append(c.ConversationMode&&c.CanLeaveConversation?"May leave naturally or for needs. ":"leave=false. ");
        text.Append(c.SpeechCharacterLimit<=100?"Reply under 100 characters. ":"Aim for 1–3 short sentences, at most 180 answer tokens. ");
        return text.ToString();
    }
    private static AttributedTurnFact[] PromptTurnFacts(DecisionContext c)=>
        (c.TurnState?.Facts??[]).Where(f=>f.MessageId!=Guid.Empty&&f.Text.Length<=180&&f.Kind!="feelings"&&!SimulationWorld.ContainsSpeechCopy(c.ConversationMessage??"",f.Text)&&!SimulationWorld.ContainsSpeechCopy(LatestSpeech(c).Speech,f.Text)).Take(1).ToArray();
    private static string NextTurnTask(DecisionContext c,string heard)
    {
        if(c.TurnState is{} state)
        {
            if(state.QuestionId!=null&&!state.ResponseAttempted)
                return state.RetrievalNeed==ConversationRetrievalNeed.AnswerSelf?" Answer about yourself; their preferences are not yours. Do not ask their question back.":" Answer their question using attributed facts or honest uncertainty.";
            if(state.TopicStatus=="fatigued")return " Add a new detail, or close naturally if allowed.";
            return " Respond directly; add something rather than restating their words.";
        }
        return SimulationWorld.IsQuestion(heard)?" First answer their question about yourself. Do not return their question. Prefer a specific answer or honest uncertainty; you do not need to ask back.":" Move this exchange forward with one concrete preference, immediate intention, or relevant question.";
    }
    private DecisionContext CompactPlanningContext(DecisionContext c)
    {
        var lines=EvidenceLines(c);var evidence=OfferedEvidence(c,lines);var valid=lines.Where(l=>evidence.Any(e=>e.Key==EvidenceKey(l))).ToArray();
        var (speaker,heard)=LatestSpeech(c);
        return c with{SocialMemory=RelationshipContext(c)+(valid.Length==0?"":"\n"+string.Join("\n",valid)),Evidence=evidence,ConversationMessage=heard.Length==0?null:speaker+" said "+QuoteSpeech(heard)};
    }
}
