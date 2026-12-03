using System.Text.Json;
using Fronglet.Simulation;
namespace Fronglet.Inference;

public sealed partial class LocalInferenceProvider
{
    private static object[] SpeechMessages(DecisionContext c,ModelProfile profile,string prompt,bool retry,bool baseline)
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
