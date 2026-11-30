using System.Text;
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
        if(c.Nearby!=null&&c.SocialOpportunity)text.AppendLine("Nearby: "+c.Nearby.Name+"; speak starts a conversation.");
        if(c.Concern!=null)text.AppendLine((c.Concern.Direct?"Observed: ":"Reported: ")+c.Concern.Description);
        if(c.NearbyConversationId!=null)text.AppendLine("Nearby group: join or listen.");
        if(c.WorkOpportunity)text.AppendLine("Work is available.");
        if(c.Economy!=null)foreach(var (option,index) in c.Economy.Select((o,i)=>(o,i)))text.AppendLine("item"+index+": "+option.Label);
        if(c.SocialIntent is {} intent&&c.Hunger<65&&c.Energy>35&&c.Concern==null)
        {
            if(intent.Traits.Length>0)text.AppendLine("Traits: "+intent.Traits);
            if(intent.RelevantObservation.Length>0)text.AppendLine(intent.RelevantObservation);
            else if(c.RecentMemory is {} memory&&memory.Length<=180)text.AppendLine("Memory: "+memory);
        }
        text.Append("Allowed actions: ").Append(string.Join(", ",actions)).Append(". Choose one.");return text.ToString();
    }
    private static string[] EvidenceLines(DecisionContext c)=>c.SocialMemory.Split('\n',StringSplitOptions.RemoveEmptyEntries).Where(l=>l.StartsWith('m')&&l.Contains(": ")).Take(3).ToArray();
    private static string FirstLine(string value)=>value.Split('\n',2)[0];
    private static string CompactSpeechPrompt(DecisionContext c,ModelProfile profile,PerceivedFrong[] people,string plan,int evidenceCount,bool includeExtras)
    {
        var intent=c.SocialIntent;
        var text=new StringBuilder($"You are {c.Name}, a {c.Species} Frong, speaking to {c.Nearby!.Name}.\n");
        if(includeExtras&&intent is {Traits.Length:>0})text.AppendLine("Traits: "+intent.Traits);
        string heard=intent==null?c.ConversationMessage??"":intent.LatestOtherSpeech;
        if(heard.Length>0)text.AppendLine("Latest heard speech: "+heard);
        text.AppendLine("Focus: "+(intent?.Goal??(heard.Length>0?"Answer their latest question or respond to their statement before asking a new question.":"Introduce yourself or discover a specific interest.")));
        if(c.SocialMemory.Length>0)text.AppendLine(FirstLine(c.SocialMemory));
        foreach(string evidence in EvidenceLines(c).Take(evidenceCount))text.AppendLine(evidence);
        if(evidenceCount>0)text.AppendLine("Evidence is personal or attributed, not proof of shared facts.");
        if(intent is {Emotion.Length:>0})text.AppendLine(intent.Emotion);
        if(intent is {Needs.Length:>0})text.AppendLine(intent.Needs);
        if(includeExtras&&intent is {RelevantObservation.Length:>0}&&(heard.Length==0||!SimulationWorld.IsQuestion(heard[(heard.IndexOf(':')+1)..])))text.AppendLine(intent.RelevantObservation);
        if(includeExtras)text.AppendLine("My recent sentences (do not repeat): "+(c.RecentOwnSpeech.Length>0?c.RecentOwnSpeech:"none"));
        else if(c.RecentOwnSpeech.Length>0)text.AppendLine("Do not repeat your last sentence.");
        if(c.SocialNovelty.Length>0&&includeExtras)text.AppendLine(c.SocialNovelty);
        if(plan.Length>0)text.AppendLine(plan);
        text.AppendLine("Recipients: all = group; "+string.Join(", ",people.Select((p,i)=>"p"+i+" = "+p.Name))+".");
        text.AppendLine(c.ConversationMode&&c.CanLeaveConversation?"Leave true only for a natural ending or your own needs; otherwise leave false.":"Continue this exchange; leave false.");
        // Never erase or truncate editable guidance to obtain a smaller prompt.
        text.AppendLine(profile.SocialPrompt);
        text.Append("Speak as a small creature, not an assistant. No external tools. One natural sentence, at most 12 words and 100 characters; do not invent facts.");
        return text.ToString();
    }
    private DecisionContext CompactPlanningContext(DecisionContext c)
    {
        var lines=EvidenceLines(c);var keys=lines.Select(l=>l[..l.IndexOf(':')]).ToHashSet(StringComparer.Ordinal);
        return c with{SocialMemory=FirstLine(c.SocialMemory)+(lines.Length==0?"":"\n"+string.Join("\n",lines)),Evidence=c.Evidence?.Where(e=>keys.Contains(e.Key)).ToArray(),ConversationMessage=c.SocialIntent?.LatestOtherSpeech??c.ConversationMessage};
    }
}
