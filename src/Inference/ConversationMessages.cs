using System.Text.Json;
using Fronglet.Simulation;
namespace Fronglet.Inference;

public sealed partial class LocalInferenceProvider
{
    private static object[] SpeechMessages(DecisionContext c,ModelProfile profile,string prompt,bool retry,bool baseline,TypedSpeechView? typed=null)
    {
        string instruction=ModelRequestPolicy.SystemInstruction(profile,"Reply complete JSON with speech, leave and to fields.");
        string repair=retry?"\nThe previous reply was invalid. Your name is "+c.Name+". Give a fresh, complete JSON reply in your own words. Frongs have fur, paws and ears, no shell or wings. Do not recite this note or copy another speaker.":"";
        if(baseline)return [new{role="system",content=instruction},new{role="user",content=prompt+repair}];
        // Stable owner guidance precedes changing state. History and the latest
        // utterance appear once, rather than also being quoted as prohibitions.
        instruction+="\n"+profile.SocialPrompt+"\n"+FrongKnowledge.Prompt+"\nSpeak directly to the others as yourself: use I for yourself and you for the listener. This is dialogue, not narration or analysis of their statement. History names identify different individuals; never copy their words or recite these instructions.";
        if(typed!=null)return TypedSpeechMessages(c,profile,instruction,prompt,repair,typed);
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
            if(name==speaker&&text==heard||PromptTurnFacts(c).Any(f=>f.Text==text))continue;
            if((name==c.Name||known.Contains(name))&&!history.Contains((name,text)))history.Add((name,text));
        }
        if(!history.Any(l=>l.Name==c.Name)&&c.RecentOwnSpeech.Split(" | ",StringSplitOptions.RemoveEmptyEntries).LastOrDefault() is{} own&&!PromptTurnFacts(c).Any(f=>f.Text==own))history.Insert(0,(c.Name,own));
        int available=profile.ContextLength-Math.Min(profile.MaxOutputTokens,SpeechLimits.OutputTokens)-(profile.EnableThinking?profile.ReasoningTokenBudget:0)-ModelRequestPolicy.EstimatePromptTokens(instruction+prompt+heard)-64;
        int characters=Math.Clamp(available*2,0,512),used=0;var retained=new List<(string Name,string Text)>();
        foreach(var line in history.AsEnumerable().Reverse())
        {int cost=System.Text.Encoding.UTF8.GetByteCount(line.Name+line.Text)+40;if(used+cost>characters)break;retained.Insert(0,line);used+=cost;}
        foreach(var line in retained)
            if(line.Name==c.Name)messages.Add(new{role="assistant",content=JsonSerializer.Serialize(new{speech=line.Text,leave=false,to="all"})});
            else messages.Add(new{role="user",content=line.Name+" said "+QuoteSpeech(line.Text)});
        var state=c.TurnState;
        string? questioner=(c.GroupMembers??[]).FirstOrDefault(p=>p.Id==state?.QuestionerId)?.Name;
        string earlier=state is{QuestionId:not null,ResponseAttempted:false}&&(state.QuestionText!=heard||questioner!=null&&questioner!=speaker)?"\nEarlier question from "+(questioner??"a participant")+": "+QuoteSpeech(state.QuestionText):"";
        messages.Add(new{role="user",content=(heard.Length>0?speaker+" just said "+QuoteSpeech(heard):"Begin the conversation.")+earlier+"\nReply as "+c.Name+" now."+NextTurnTask(c,heard)+repair});
        return messages.ToArray();
    }
}
