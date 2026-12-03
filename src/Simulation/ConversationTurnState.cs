namespace Fronglet.Simulation;

public enum ConversationRetrievalNeed { None, AnswerSelf, AnswerPartner, ContinueTopic, ResolveConcern }
public enum ConversationTurnPolicy { Answer, Respond, NewDetailOrClose, Deliberate }
public sealed record AttributedTurnFact(Guid SpeakerId,Guid MessageId,string Kind,string Text);
// Derived only from the actor's delivered hearing window and existing quotations.
// A response attempt is observable; correctness is deliberately not represented.
public sealed record ConversationTurnState(Guid SessionId,Guid ActorId,Guid? AddresseeId,Guid? LatestMessageId,
    Guid? QuestionId,Guid? QuestionerId,string QuestionText,bool ResponseAttempted,string Topic,string TopicStatus,
    int TopicTurns,ConversationRetrievalNeed RetrievalNeed,ConversationTurnPolicy Policy,string PlanningReason,
    IReadOnlyList<AttributedTurnFact> Facts);

public sealed partial class SimulationWorld
{
    internal static string? RequestedNoteKind(string question)
    {
        if(Preference.IsMatch(question))return "preferences";
        if(Feeling.IsMatch(question))return "feelings";
        if(Intro.IsMatch(question)||System.Text.RegularExpressions.Regex.IsMatch(question,@"\bname\b",System.Text.RegularExpressions.RegexOptions.IgnoreCase))return "introduction";
        if(Plans.IsMatch(question)||System.Text.RegularExpressions.Regex.IsMatch(question,@"\b(?:would|going to|next)\b",System.Text.RegularExpressions.RegexOptions.IgnoreCase))return "plans";
        if(Experience.IsMatch(question))return "experience";
        return null;
    }
    internal static bool QuestionAboutSelf(string question)=>
        !System.Text.RegularExpressions.Regex.IsMatch(question,@"\b(?:my|me)\b",System.Text.RegularExpressions.RegexOptions.IgnoreCase)&&
        System.Text.RegularExpressions.Regex.IsMatch(question,@"\b(?:you|your)\b",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    internal ConversationTurnState? BuildConversationTurnState(Frong self,Frong? peer,ConversationState? session,ConversationLine? latest)
    {
        if(session is not{Phase:"talk"}||!session.Participants.Contains(self.Id)||session.Joining.Contains(self.Id))return null;
        var heard=session.Lines.Skip(session.HeardFrom.GetValueOrDefault(self.Id,0)).Where(l=>l.WasHeardBy(self.Id)).ToArray();
        bool ActiveOther(ConversationLine l)=>l.SpeakerId!=self.Id&&session.Participants.Contains(l.SpeakerId)&&!session.Joining.Contains(l.SpeakerId);
        var concern=self.Perceptions.LastOrDefault(p=>p.Direct&&p.Severity>=.5f&&Time-p.Time<90);
        var state=DeriveTurnState(session.Id,self.Id,peer?.Id,heard,latest,ActiveOther,concern!=null?"salient_concern":session.ConsecutiveFailures>0?"failed_turn":"");
        string? kind=RequestedNoteKind(state.QuestionId!=null&&!state.ResponseAttempted?state.QuestionText:latest?.Text??"");var facts=new List<AttributedTurnFact>();
        if(kind!=null&&state.RetrievalNeed==ConversationRetrievalNeed.AnswerSelf)
        {
            var own=self.SocialEpisodes.LastOrDefault(e=>e.SpeakerId==self.Id&&PersonalNoteKind(e.Text)==kind);
            if(own!=null)facts.Add(new(self.Id,own.Id,kind,own.Text));
        }
        else if(kind!=null&&(state.RetrievalNeed is ConversationRetrievalNeed.AnswerPartner or ConversationRetrievalNeed.ContinueTopic))
        {
            Guid? source=state.RetrievalNeed==ConversationRetrievalNeed.AnswerPartner?state.QuestionerId:peer?.Id;
            if(source is {} id&&self.Acquaintances.TryGetValue(id,out var known))
            {var note=known.Notes.LastOrDefault(n=>n.Kind==kind);if(note!=null)facts.Add(new(id,note.MessageId,kind,note.Text));}
        }
        return state with{Facts=facts};
    }
    internal static ConversationTurnState BuildPreviewTurnState(Guid sessionId,Guid actorId,Guid? peerId,IReadOnlyList<ConversationLine> acceptedChatLines)
    {
        var heard=acceptedChatLines.Where(l=>l.WasHeardBy(actorId)).ToArray();
        var latest=heard.LastOrDefault(l=>l.SpeakerId!=actorId&&(l.RecipientId==null||l.RecipientId==actorId));
        var state=DeriveTurnState(sessionId,actorId,peerId,heard,latest,l=>l.SpeakerId!=actorId,"");
        string? kind=RequestedNoteKind(state.QuestionText);var facts=new List<AttributedTurnFact>();
        if(kind!=null&&state.RetrievalNeed==ConversationRetrievalNeed.AnswerSelf)
        {
            var own=heard.LastOrDefault(l=>l.SpeakerId==actorId&&l.Id!=null&&PersonalNoteKind(l.Text)==kind);
            if(own!=null)facts.Add(new(actorId,own.Id!.Value,kind,own.Text));
        }
        else if(kind!=null&&state.RetrievalNeed==ConversationRetrievalNeed.AnswerPartner&&state.QuestionerId is {} questioner)
        {
            var report=heard.LastOrDefault(l=>l.SpeakerId==questioner&&l.Id!=null&&PersonalNoteKind(l.Text)==kind);
            if(report!=null)facts.Add(new(questioner,report.Id!.Value,kind,report.Text));
        }
        return state with{Facts=facts};
    }
    private static ConversationTurnState DeriveTurnState(Guid sessionId,Guid actorId,Guid? peerId,ConversationLine[] heard,ConversationLine? latest,Func<ConversationLine,bool> activeOther,string planningReason)
    {
        var questions=new Dictionary<Guid,(ConversationLine Line,bool Attempted)>();ConversationLine? lastQuestion=null;bool attempted=false;
        foreach(var line in heard)
        {
            if(activeOther(line)&&(line.RecipientId==null||line.RecipientId==actorId)&&IsQuestion(line.Text))
            {questions[line.SpeakerId]=(line,false);lastQuestion=line;attempted=false;}
            else if(line.SpeakerId==actorId&&HasResponseAttempt(line.Text))
            {
                var target=questions.Values.Where(q=>!q.Attempted&&(line.RecipientId==null||line.RecipientId==q.Line.SpeakerId)&&line.WasHeardBy(q.Line.SpeakerId)).OrderBy(q=>Array.IndexOf(heard,q.Line)).LastOrDefault();
                if(target.Line!=null){questions[target.Line.SpeakerId]=(target.Line,true);if(lastQuestion?.Id==target.Line.Id)attempted=true;}
            }
        }
        var pending=questions.Values.Where(q=>!q.Attempted).OrderBy(q=>Array.IndexOf(heard,q.Line)).ToArray();
        var question=pending.LastOrDefault().Line??lastQuestion;
        bool open=question!=null&&pending.Any(q=>q.Line==question);if(open)attempted=false;
        string topic=SocialTopic(latest?.Text??question?.Text??"");bool fatigued=TopicFatigued(heard);
        bool aboutSelf=open&&QuestionAboutSelf(question!.Text);
        var need=open?(aboutSelf?ConversationRetrievalNeed.AnswerSelf:ConversationRetrievalNeed.AnswerPartner):
            latest!=null&&PersonalNoteKind(latest.Text)!=null?ConversationRetrievalNeed.ContinueTopic:ConversationRetrievalNeed.None;
        string reason=planningReason.Length>0?planningReason:pending.Length>1?"competing_questions":"";
        if(planningReason=="salient_concern"&&!open)need=ConversationRetrievalNeed.ResolveConcern;
        var policy=reason.Length>0?ConversationTurnPolicy.Deliberate:open?ConversationTurnPolicy.Answer:fatigued?ConversationTurnPolicy.NewDetailOrClose:ConversationTurnPolicy.Respond;
        int topicTurns=heard.Reverse().TakeWhile(l=>SocialTopic(l.Text)==topic).Count();
        return new(sessionId,actorId,open?question!.SpeakerId:peerId,latest?.Id,question?.Id,question?.SpeakerId,question?.Text??"",attempted,topic,
            fatigued?"fatigued":topicTurns>1?"continuing":"new",topicTurns,need,policy,reason,[]);
    }
}
