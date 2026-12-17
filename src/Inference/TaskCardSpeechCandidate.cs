using System.Text;
using System.Text.RegularExpressions;
using Fronglet.Simulation;

namespace Fronglet.Inference;

// Evaluation-only answer framing. The existing compact system prompt still
// supplies the same guidance, needs, relationship, action/observation evidence
// and optional plan. Replace only the chat-history/current-turn presentation.
// No new memory, semantic classifier, action, parser or inference request.
internal static class TaskCardSpeechCandidate
{
    private const int TaskCardHistoryBytes=512;
    private static readonly Regex TaskCardPartnerPronoun=new(@"\b(?:my|mine)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);

    internal static object[] TaskCardMessages(DecisionContext c,ModelProfile profile,string instruction,string prompt,string repair,TypedSpeechView view)
    {
        // Use the packet's delivered, addressed question, not QuestionText
        // alone (which can refer to an attempted or inaccessible question).
        var question=view.Packet.OpenQuestion;
        var latest=view.Packet.LatestOther;
        var state=c.TurnState;
        bool selfQuestion=question!=null&&state?.RetrievalNeed==ConversationRetrievalNeed.AnswerSelf;
        bool partnerQuestion=question!=null&&state?.RetrievalNeed==ConversationRetrievalNeed.AnswerPartner&&
            (view.Facts.Any(f=>f.SpeakerId==question.SpeakerId)||TaskCardPartnerPronoun.IsMatch(question.Text));

        string TaskCardEarlier(Guid speaker,string text)=>speaker==c.CreatureId
            ?"Known evidence: your earlier words (your expression, not a verified event): "+TypedSpeechView.Quote(text)
            :"Heard from: "+view.Alias(speaker)+" (their words, not yours or a verified event): "+TypedSpeechView.Quote(text);
        // Prefer the existing requested fact, but if the subject made a more
        // recent statement of the same kind inside the heard window, expose
        // that as well/instead. A note kind is not a semantic match guarantee.
        // Never reduce a quotation to a newly asserted proposition.
        Guid? subject=selfQuestion?c.CreatureId:partnerQuestion?question!.SpeakerId:null;
        var fact=subject is {} id?view.Facts.FirstOrDefault(f=>f.SpeakerId==id):null;
        var kind=question==null?null:SimulationWorld.RequestedNoteKind(question.Text);
        var recent=subject is {} source&&kind!=null
            ?view.Packet.Window.Concat(new[]{view.Packet.LastOwn}.OfType<TypedSpeechLine>())
                .Where(l=>l.SpeakerId==source&&l.Text.Length<=180&&SimulationWorld.PersonalNoteKind(l.Text)==kind&&
                    question?.SameRecord(l)!=true&&latest?.SameRecord(l)!=true)
                .OrderByDescending(l=>l.Ordinal).FirstOrDefault():null;
        // A retrieved quote may be newer than the bounded packet's earlier
        // lines (e.g. another conversation). Only replace it when we can order
        // both by actual packet ordinals. Otherwise retain the retrieved quote.
        var factLine=fact==null?null:view.Packet.Window.Concat(new[]{view.Packet.LastOwn}.OfType<TypedSpeechLine>())
            .FirstOrDefault(l=>l.SpeakerId==fact.SpeakerId&&l.MessageId==fact.MessageId);
        if(fact!=null&&(factLine==null||recent==null||recent.Ordinal<=factLine.Ordinal))recent=null;
        string? anchor=recent!=null?TaskCardEarlier(recent.SpeakerId,recent.Text):fact!=null?TaskCardEarlier(fact.SpeakerId,fact.Text):null;

        string TaskCardHeard(TypedSpeechLine line)=>"Heard from: "+view.Alias(line.SpeakerId)+view.Address(line)+" "+TypedSpeechView.Quote(line.Text);
        string current=question!=null
            ?"Focus: "+view.Alias(question.SpeakerId)+(question.RecipientId==null?" asked everyone ":" asked you ")+TypedSpeechView.Quote(question.Text)+"\n"+
                (selfQuestion&&anchor!=null?"Answer about yourself, not the listener. Use your earlier expression if relevant; if your preference changed, say so plainly.":
                 partnerQuestion?"Answer about the questioner. Attribute what they told you; do not make it your own experience.":
                 "Answer the question as yourself. Distinguish your own knowledge from others' words.")
            :latest!=null
                ?TaskCardHeard(latest)+"\nFocus: "+(state?.ResponseAttempted==true?"An earlier question received a response attempt; do not reopen it merely because it was asked. ":"")+
                    (state?.TopicStatus=="fatigued"?"Add a new detail or close naturally if allowed.":"Respond to this turn with a relevant detail, view or question.")
                :"Focus: Begin or join the exchange with a concrete thought or relevant question; no addressed question is available.";
        current+="\nSpeech and reports are claims; plans and reflections are not completed actions. For past events use actual observations or completed actions; admit unknowns. New feelings and wishes are fine. Speak as the Frong, not an assistant; omit these labels."+repair;
        // The selected quote sits immediately before the focus; repeating one
        // system fact here is intentional (testing answer salience). Other
        // history is optional and whole-record bounded; no assistant-role
        // impersonation or synthetic answer example.
        string required=(anchor==null?"":anchor+"\n")+current;
        int available=profile.ContextLength-Math.Min(profile.MaxOutputTokens,SpeechLimits.OutputTokens)-
            (profile.EnableThinking?profile.ReasoningTokenBudget:0)-ModelRequestPolicy.EstimatePromptTokens(instruction+prompt+required)-64;
        int limit=Math.Clamp(available*2,0,TaskCardHistoryBytes),used=0;
        var retained=new List<string>();
        var candidates=view.History().Where(l=>recent?.SameRecord(l)!=true).ToList();
        if(question!=null&&latest!=null&&!latest.SameRecord(question))candidates.Add(latest);
        foreach(var line in candidates.OrderByDescending(l=>l.Ordinal))
        {
            string row=line.SpeakerId==c.CreatureId?TaskCardEarlier(line.SpeakerId,line.Text):TaskCardHeard(line);
            int bytes=Encoding.UTF8.GetByteCount(row)+1;
            if(used+bytes>limit)break;
            retained.Insert(0,row);used+=bytes;
        }
        // The production transport estimator, context pruning, allowance,
        // retries, reply validation and recipient enum remain authoritative.
        return [new{role="system",content=instruction+"\n"+prompt},
                new{role="user",content=(retained.Count==0?"":string.Join("\n",retained)+"\n")+required}];
    }
}
