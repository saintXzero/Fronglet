using System.Text;
using Fronglet.Simulation;
namespace Fronglet.Inference;
public sealed partial class LocalInferenceProvider
{
    // Exact v0.03.1 builder, evaluation only. Never a saved gameplay preference.
    internal bool PreviousSpeechForEvaluation {get;init;}
    private static string PreviousSpeechPrompt(DecisionContext c,ModelProfile profile,PerceivedFrong[] people,SocialPlan? plan,int evidenceCount,bool includeExtras)
    {
        var intent=c.SocialIntent;var (speaker,heard)=LatestSpeech(c);
        var text=new StringBuilder($"You are {c.Name}, a {c.Species} Frong: a small furry biped with paws and ears, no wings or shell. Talk to {c.Nearby!.Name}.\n");
        if(includeExtras&&intent is {Traits.Length:>0})text.AppendLine("Your traits: "+intent.Traits+".");
        string relationship=RelationshipContext(c);if(relationship.Length>0&&includeExtras)text.AppendLine(relationship);
        if(heard.Length>0)text.AppendLine(speaker+" just said "+QuoteSpeech(heard));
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
        if(c.Concern is {} concern)text.AppendLine((concern.Direct?"You observed: ":"Someone reported, unverified: ")+FlattenEvidence(concern.Description));
        var lines=EvidenceLines(c).OrderByDescending(l=>plan?.Memory==EvidenceKey(l)).Take(evidenceCount).ToArray();
        if(lines.Length>0)
        {
            text.AppendLine("Earlier evidence (not new speech):");
            foreach(string evidence in lines)text.AppendLine(EvidenceText(evidence));
        }
        if(includeExtras&&lines.Length==0&&intent is {RelevantObservation.Length:>0}&&(heard.Length==0||!SimulationWorld.IsQuestion(heard))&&(c.Concern==null||!SimulationWorld.ContainsSpeechCopy(intent.RelevantObservation,c.Concern.Description)))text.AppendLine(intent.RelevantObservation);
        bool repetition=c.SocialNovelty.Contains("repeat",StringComparison.OrdinalIgnoreCase);
        if(includeExtras)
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
        text.Append("Speak only your own words, not names as labels, quotes or notes. Past events, possessions and shared experiences need evidence. New feelings, preferences and wishes are fine. Answer first; optionally ask a related question. One or two brief sentences, about 12 words, at most 100 characters.");
        return text.ToString();
    }
}
