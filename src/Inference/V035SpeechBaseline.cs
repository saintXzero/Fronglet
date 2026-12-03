using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Fronglet.Simulation;
namespace Fronglet.Inference;
// Exact v0.03.5 prompt/history builders for private matched evaluation, never a saved setting.
public sealed partial class LocalInferenceProvider
{
    internal bool V035SpeechForEvaluation {get;init;}
    private static string[] V035EvidenceLines(DecisionContext c)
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
    private static string V035SpeechPrompt(DecisionContext c,ModelProfile profile,PerceivedFrong[] people,SocialPlan? plan,int evidenceCount,bool includeExtras)
    {
        var intent=c.SocialIntent;var (_,heard)=LatestSpeech(c);
        var text=new StringBuilder($"Your name is {c.Name}. You are a {c.Species} Frong, talking with "+string.Join(", ",people.Select(p=>p.Name))+".\n");
        if(people.Length>1)text.AppendLine("Recipient codes: "+string.Join(", ",people.Select((p,i)=>"p"+i+"="+p.Name))+"; all=everyone.");
        if(c.PreviewMode)text.AppendLine("First meeting; no earlier shared history or world observations.");
        bool alreadySpoke=(c.ConversationMessage??"").Split(" | ",StringSplitOptions.RemoveEmptyEntries).Any(l=>l.StartsWith(c.Name+": ",StringComparison.Ordinal));
        string style=includeExtras&&!alreadySpoke&&!SimulationWorld.IsQuestion(heard)?BehavioralStyle(intent?.Traits??""):"";if(style.Length>0)text.AppendLine("Act naturally: "+style+". These are instructions, not your reply.");
        if(intent is{Goal.Length:>0}&&!SimulationWorld.IsQuestion(heard))text.AppendLine(intent.Goal.Split(". ",2,StringSplitOptions.None)[0].TrimEnd('.')+".");
        string relationship=RelationshipContext(c);if(relationship.Length>0&&relationship is not("You have heard them speak." or "You have heard them before." or "No earlier conversation heard."))text.AppendLine(relationship);
        if(intent is{Emotion.Length:>0})
        {
            string emotion=intent.Emotion;if(c.Concern!=null&&SimulationWorld.ContainsSpeechCopy(emotion,c.Concern.Description))emotion=emotion.Split(" Your appraisal: ",2,StringSplitOptions.None)[0];text.AppendLine(emotion);
        }
        if(intent is{Needs.Length:>0})text.AppendLine(intent.Needs);
        if(c.ActionOutcome.Length>0)text.AppendLine("Actually done: "+c.ActionOutcome);
        if(c.CanGatherFood&&Regex.IsMatch(heard,@"\b(food|hungry|eat|berries)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))text.AppendLine("You could gather and share food. A promise is not a completed action.");
        if(c.Concern is{} concern)text.AppendLine((concern.Direct?"Observed: ":"Unverified report: ")+FlattenEvidence(concern.Description));
        var lines=V035EvidenceLines(c).OrderByDescending(l=>plan?.Memory==EvidenceKey(l)).Take(evidenceCount).ToArray();
        foreach(string evidence in lines)text.AppendLine(EvidenceText(evidence));
        if(includeExtras&&lines.Length==0&&intent is{RelevantObservation.Length:>0}&&(heard.Length==0||!SimulationWorld.IsQuestion(heard))&&(c.Concern==null||!SimulationWorld.ContainsSpeechCopy(intent.RelevantObservation,c.Concern.Description)))text.AppendLine(intent.RelevantObservation);
        if(plan!=null&&(plan.Memory=="none"||lines.Any(l=>EvidenceKey(l)==plan.Memory))&&!SimulationWorld.IsQuestion(heard))text.AppendLine("Optional approach: "+(plan.Goal switch{"answer"=>"answer them directly","ask"=>"ask one related question","share"=>"share your own view","clarify"=>"clarify what they meant",_=>"offer appropriate help"})+".");
        if(c.SocialNovelty.Contains("repeat",StringComparison.OrdinalIgnoreCase))text.AppendLine("This topic has repeated. Move to a new detail or close naturally.");
        if(Regex.IsMatch(heard,@"\b(body|paws?|legs?|fly|flying|wings?|shell|fur|furry|ears?|eyes?|lens|lenses)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))text.AppendLine("Body constraints: two legs; paws; ears. Cannot fly. No shell.");
        text.AppendLine("Past events, possessions and shared experiences need evidence. New feelings, preferences and wishes are fine.");
        text.Append(c.ConversationMode&&c.CanLeaveConversation?"May leave naturally or for needs. ":"leave=false. ");
        text.Append(c.SpeechCharacterLimit<=100?"Reply under 100 characters. ":"Aim for 1–3 short sentences, at most 180 answer tokens. ");
        return text.ToString();
    }
    private static object[] V035SpeechMessages(DecisionContext c,ModelProfile profile,string prompt,bool retry,bool baseline)
    {
        string instruction=ModelRequestPolicy.SystemInstruction(profile,"Reply complete JSON with speech, leave and to fields.");
        string repair=retry?"\nThe previous reply was invalid. Your name is "+c.Name+". Give a fresh, complete JSON reply in your own words. Frongs have fur, paws and ears, no shell or wings. Do not recite this note or copy another speaker.":"";
        if(baseline)return [new{role="system",content=instruction},new{role="user",content=prompt+repair}];
        // Stable owner guidance precedes changing state. History and the latest
        // utterance appear once, rather than also being quoted as prohibitions.
        instruction+="\n"+profile.SocialPrompt+"\nSpeak directly to the others as yourself: use I for yourself and you for the listener. This is dialogue, not narration or analysis of their statement. History names identify different individuals; never copy their words or recite these instructions.";
        var messages=new List<object>{new{role="system",content=instruction+"\n"+prompt}};
        var (speaker,heard)=LatestSpeech(c);
        // Capture supplies delivered, audible history only. Preserve identities:
        // our past outputs are assistant turns; another creature's words are user
        // turns. Unknown names never acquire the assistant role.
        var known=(c.GroupMembers??[]).Select(p=>p.Name).Append(c.Nearby!.Name).ToHashSet(StringComparer.Ordinal);
        var history=new List<(string Name,string Text)>();
        foreach(string line in (c.ConversationMessage??"").Split(" | ",StringSplitOptions.RemoveEmptyEntries).TakeLast(4))
        {
            int colon=line.IndexOf(": ",StringComparison.Ordinal);if(colon<1)continue;
            string name=line[..colon],text=line[(colon+2)..];
            if(name==speaker&&text==heard)continue;
            if((name==c.Name||known.Contains(name))&&!history.Contains((name,text)))history.Add((name,text));
        }
        if(!history.Any(l=>l.Name==c.Name)&&c.RecentOwnSpeech.Split(" | ",StringSplitOptions.RemoveEmptyEntries).LastOrDefault() is{} own)history.Insert(0,(c.Name,own));
        int available=profile.ContextLength-Math.Min(profile.MaxOutputTokens,SpeechLimits.OutputTokens)-(profile.EnableThinking?profile.ReasoningTokenBudget:0)-ModelRequestPolicy.EstimatePromptTokens(instruction+prompt+heard)-64;
        int characters=Math.Clamp(available*2,0,512),used=0;var retained=new List<(string Name,string Text)>();
        foreach(var line in history.AsEnumerable().Reverse())
        {int cost=System.Text.Encoding.UTF8.GetByteCount(line.Name+line.Text)+40;if(used+cost>characters)break;retained.Insert(0,line);used+=cost;}
        foreach(var line in retained)
            if(line.Name==c.Name)messages.Add(new{role="assistant",content=JsonSerializer.Serialize(new{speech=line.Text,leave=false,to="all"})});
            else messages.Add(new{role="user",content=line.Name+" said "+QuoteSpeech(line.Text)});
        messages.Add(new{role="user",content=(heard.Length>0?speaker+" just said "+QuoteSpeech(heard):"Begin the conversation.")+"\nReply as "+c.Name+" now."+(SimulationWorld.IsQuestion(heard)?" First answer their question about yourself. Do not return their question. Prefer a specific answer or honest uncertainty; you do not need to ask back.":" Move this exchange forward with one concrete preference, immediate intention, or relevant question.")+repair});
        return messages.ToArray();
    }
}
