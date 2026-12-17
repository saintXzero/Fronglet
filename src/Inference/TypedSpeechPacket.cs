using Fronglet.Simulation;

namespace Fronglet.Inference;

// Request-local transport only. No audience list or persistent identity is
// synthesized. Ordinal is scoped to the filtered hearing window of this packet.
public sealed record TypedSpeechLine(Guid? MessageId,Guid SpeakerId,Guid? RecipientId,
    string SpeakerName,string Text,int Ordinal,string Delivery,bool ExplicitAudience)
{
    internal bool SameRecord(TypedSpeechLine other)=>MessageId is {} id
        ? other.MessageId==id : other.MessageId==null&&Ordinal==other.Ordinal;
}

public sealed class TypedSpeechPacket
{
    public IReadOnlyList<TypedSpeechLine> Window {get;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<WitnessRecord>? WitnessEvidence {get;}
    public TypedSpeechLine? LatestOther {get;}
    public TypedSpeechLine? OpenQuestion {get;}
    public TypedSpeechLine? LastOwn {get;}

    private TypedSpeechPacket(TypedSpeechLine[] window,TypedSpeechLine? latest,TypedSpeechLine? question,TypedSpeechLine? own,IEnumerable<PerceptionEvent>? journal)
    {Window=Array.AsReadOnly(window);WitnessEvidence=journal==null?null:Array.AsReadOnly(WitnessTurn.Capture(journal));LatestOther=latest;OpenQuestion=question;LastOwn=own;}

    // Callers supply their existing hearing window (including join cutoff), not
    // the whole session. Recheck delivery/audience here for defensive isolation.
    internal static TypedSpeechPacket Project(Guid actor,IReadOnlyList<ConversationLine> heard,
        ConversationLine? latest,ConversationTurnState? state,Func<Guid,string?> name,int windowSize=6,IEnumerable<PerceptionEvent>? journal=null)
    {
        var eligible=heard.Select((line,index)=>(line,index)).Where(x=>x.line.WasHeardBy(actor)).ToArray();
        TypedSpeechLine Copy(ConversationLine line,int index)=>new(line.Id,line.SpeakerId,line.RecipientId,
            name(line.SpeakerId)??"",line.Text,index,line.Delivery,line.HeardBy!=null);
        TypedSpeechLine? Find(Func<ConversationLine,bool> predicate)
        {
            for(int i=eligible.Length-1;i>=0;i--)
                if(predicate(eligible[i].line))return Copy(eligible[i].line,eligible[i].index);
            return null;
        }
        var latestRecord=latest==null?null:Find(l=>ReferenceEquals(l,latest)&&l.SpeakerId!=actor&&(l.RecipientId==null||l.RecipientId==actor));
        var question=state is{QuestionId:not null,QuestionerId:not null,ResponseAttempted:false}&&state.ActorId==actor
            ?Find(l=>l.Id==state.QuestionId&&l.SpeakerId==state.QuestionerId&&(l.RecipientId==null||l.RecipientId==actor)):null;
        return new(eligible.TakeLast(Math.Clamp(windowSize,0,6)).Select(x=>Copy(x.line,x.index)).ToArray(),
            latestRecord,question,Find(l=>l.SpeakerId==actor),journal);
    }

    // Preview's accepted turns already have a transient GUID in the current
    // implementation. Older/fixture null IDs use the same local ordinal scheme.
    internal static TypedSpeechPacket ProjectPreview(Guid actor,IReadOnlyList<ConversationLine> accepted,
        ConversationTurnState state,Func<Guid,string?> name,int windowSize)
    {
        var latest=accepted.LastOrDefault(l=>l.WasHeardBy(actor)&&l.SpeakerId!=actor&&(l.RecipientId==null||l.RecipientId==actor));
        return Project(actor,accepted,latest,state,name,windowSize);
    }
}
