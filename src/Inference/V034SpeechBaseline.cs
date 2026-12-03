using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Fronglet.Simulation;
namespace Fronglet.Inference;

// Exact v0.03.4 builders retained only for matched local evaluation.
public sealed partial class LocalInferenceProvider
{
    internal bool V034SpeechForEvaluation {get;init;}
    internal int? EvaluationSeed {get;init;}
    private static string V034SpeechPrompt(DecisionContext c,ModelProfile profile,PerceivedFrong[] people,SocialPlan? plan,int evidenceCount,bool includeExtras)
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
    private static object[] V034SpeechMessages(DecisionContext c,ModelProfile profile,string prompt,bool retry,bool baseline)
    {
        string instruction=ModelRequestPolicy.SystemInstruction(profile,"Reply complete JSON with speech, leave and to fields.");
        string repair=retry?"\nThe previous reply was invalid. Give a fresh, complete JSON reply in your own words. Frongs have fur, paws and ears, no shell or wings. Do not recite this note or copy another speaker.":"";
        if(baseline)return [new{role="system",content=instruction},new{role="user",content=prompt+repair}];
        var messages=new List<object>{new{role="system",content=instruction+"\n"+prompt}};
        var (speaker,heard)=LatestSpeech(c);
        // Capture supplies delivered, audible history only. Preserve identities:
        // our past outputs are assistant turns; another creature's words are user
        // turns. Unknown names never acquire the assistant role.
        var known=(c.GroupMembers??[]).Select(p=>p.Name).Append(c.Nearby!.Name).ToHashSet(StringComparer.Ordinal);
        foreach(string line in (c.ConversationMessage??"").Split(" | ",StringSplitOptions.RemoveEmptyEntries).TakeLast(4))
        {
            int colon=line.IndexOf(": ",StringComparison.Ordinal);if(colon<1)continue;
            string name=line[..colon],text=line[(colon+2)..];
            if(name==speaker&&text==heard)continue;
            if(name==c.Name)messages.Add(new{role="assistant",content=JsonSerializer.Serialize(new{speech=text,leave=false,to="all"})});
            else if(known.Contains(name))messages.Add(new{role="user",content=name+" said "+QuoteSpeech(text)});
        }
        messages.Add(new{role="user",content=(heard.Length>0?speaker+" just said "+QuoteSpeech(heard):"Begin the conversation.")+"\nReply as "+c.Name+" now."+(SimulationWorld.IsQuestion(heard)?" First answer their question about yourself. Do not return their question or reword it as your answer. A follow-up is optional after answering.":" Add your own reaction or detail; do not restate their sentence.")+repair});
        return messages.ToArray();
    }
}
