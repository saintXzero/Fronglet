using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Fronglet.Simulation;

namespace Fronglet.Inference;

// One view per request. Current recipient ordering is supplied unchanged by
// RequestSpeechAsync; aliases are presentation labels, never new identities.
internal sealed class TypedSpeechView
{
    private readonly Dictionary<Guid,(string Name,string Code)> _labels=new();
    internal TypedSpeechPacket Packet {get;}
    internal string Heard=>Packet.LatestOther?.Text??"";
    internal bool AlreadySpoke=>Packet.Window.Any(l=>l.SpeakerId==Actor);
    internal Guid Actor {get;}
    internal bool TaskCard {get;}
    internal bool Witness {get;}
    internal string? WitnessPlanGoal {get;set;} // optional existing planner goal, never memory or proof
    internal GroundedTurn? Grounded {get;}
    private readonly bool _disambiguate;
    private static readonly JsonSerializerOptions QuoteOptions=new(){Encoder=JavaScriptEncoder.UnsafeRelaxedJsonEscaping};
    internal AttributedTurnFact[] Facts {get;}
    internal TypedSpeechView(DecisionContext c,PerceivedFrong[] people,bool taskCard=false,bool grounded=false,bool witness=false)
    {
        Packet=c.SpeechPacket!;Actor=c.CreatureId;TaskCard=taskCard;Witness=witness;
        Grounded=grounded?GroundedTurn.From(c):null;
        _labels.Add(Actor,(c.Name,"self"));
        foreach(var (peer,index) in people.Select((p,i)=>(p,i)))_labels.TryAdd(peer.Id,(peer.Name,"p"+index));
        void Past(Guid id,string name)
        {if(!_labels.ContainsKey(id))_labels.Add(id,(name,"past"+_labels.Count));}
        var observed=Packet.Window.Concat(new[]{Packet.LatestOther,Packet.OpenQuestion,Packet.LastOwn}.OfType<TypedSpeechLine>()).ToArray();
        foreach(var line in observed)Past(line.SpeakerId,line.SpeakerName);
        foreach(var line in observed)if(line.RecipientId is {} recipient)Past(recipient,"");
        // Same cap and kind/length eligibility. A selected quotation appears
        // once: current addressed speech/question wins; otherwise the attributed
        // fact wins over the same history record (which may be budget-evicted).
        Facts=grounded||witness?[]:(c.TurnState?.Facts??[]).Where(f=>f.MessageId!=Guid.Empty&&f.Text.Length<=180&&f.Kind!="feelings"&&
            !new[]{Packet.LatestOther,Packet.OpenQuestion}.OfType<TypedSpeechLine>().Any(l=>l.MessageId==f.MessageId&&l.SpeakerId==f.SpeakerId)).Take(1).ToArray();
        foreach(var fact in Facts)Past(fact.SpeakerId,"");
        if(Grounded?.QuoteOwner is {} quoteOwner)Past(quoteOwner,"");
        _disambiguate=_labels.Values.Where(l=>l.Name.Length>0).GroupBy(l=>l.Name,StringComparer.OrdinalIgnoreCase).Any(g=>g.Count()>1);
    }
    // A display name is data, not a record delimiter or a recipient code.
    // Preserve ordinary labels; frame ambiguous names with the same JSON
    // quoting used for speech and the existing per-request identity code.
    private static bool NeedsFraming(string name)
    {
        if(name.Any(c=>char.IsControl(c)||":|\"\\(),=".Contains(c)||char.GetUnicodeCategory(c) is
            System.Globalization.UnicodeCategory.Format or System.Globalization.UnicodeCategory.LineSeparator or System.Globalization.UnicodeCategory.ParagraphSeparator))return true;
        bool CodeLike(string prefix)=>name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)&&name.Length>prefix.Length&&name[prefix.Length..].All(char.IsDigit);
        return name.Equals("self",StringComparison.OrdinalIgnoreCase)||name.Equals("all",StringComparison.OrdinalIgnoreCase)||CodeLike("p")||CodeLike("past");
    }
    internal string Alias(Guid id)
    {
        var label=_labels[id];
        if(label.Name.Length==0)return "Earlier speaker ("+label.Code+")";
        if(NeedsFraming(label.Name))return Quote(label.Name)+" ("+label.Code+")";
        return _disambiguate?label.Name+" ("+label.Code+")":label.Name;
    }
    internal string? KnownAlias(Guid? id)=>id is {} g&&_labels.ContainsKey(g)?Alias(g):null;
    internal string Code(Guid? id)=>id is {} value?_labels[value].Code:"all";
    internal string Address(TypedSpeechLine line)=>line.RecipientId==null?" to everyone":line.RecipientId==Actor?" to you":" to "+Alias(line.RecipientId.Value);
    internal static string Quote(string text)=>JsonSerializer.Serialize(text,QuoteOptions);
    internal List<TypedSpeechLine> History()
    {
        var history=new List<TypedSpeechLine>();
        bool IsCurrent(TypedSpeechLine line)=>Packet.LatestOther?.SameRecord(line)==true||Packet.OpenQuestion?.SameRecord(line)==true||Facts.Any(f=>f.MessageId==line.MessageId&&f.SpeakerId==line.SpeakerId);
        // Deduplicate exact delivery identities before retaining the last four;
        // never compare equal text or display names. Keep newest occurrence.
        var unique=new List<TypedSpeechLine>();
        foreach(var line in Packet.Window.Reverse())if(!unique.Any(old=>old.SameRecord(line)))unique.Insert(0,line);
        foreach(var line in unique.TakeLast(4))if(!IsCurrent(line))history.Add(line);
        if(!history.Any(l=>l.SpeakerId==Actor)&&Packet.LastOwn is {} own&&!IsCurrent(own)&&!history.Any(l=>l.SameRecord(own)))history.Insert(0,own);
        return history;
    }
}

public sealed partial class LocalInferenceProvider
{
    // Deliberately internal, opt-in and not persisted. Historical builder flags
    // take precedence and null packet retains explicit string-fixture behavior.
    public bool WitnessSpeechCandidate {get;init;}
    internal bool TypedSpeechForEvaluation {get;init;}
    internal bool GroundedSpeechForEvaluation {get;init;}
    internal bool TaskCardSpeechForEvaluation {get;init;}
    private bool UseWitness(DecisionContext c)=>WitnessSpeechCandidate&&!TypedSpeechForEvaluation&&!TaskCardSpeechForEvaluation&&!GroundedSpeechForEvaluation&&
        !LegacyPromptsForEvaluation&&!V035SpeechForEvaluation&&!V034SpeechForEvaluation&&!PreviousSpeechForEvaluation&&c.SpeechPacket!=null;
    private TypedSpeechView? SelectTypedSpeech(DecisionContext c,PerceivedFrong[] people)=>
        (TypedSpeechForEvaluation||TaskCardSpeechForEvaluation||GroundedSpeechForEvaluation||WitnessSpeechCandidate)&&!LegacyPromptsForEvaluation&&!V035SpeechForEvaluation&&!V034SpeechForEvaluation&&!PreviousSpeechForEvaluation&&c.SpeechPacket!=null
            ?new(c,people,TaskCardSpeechForEvaluation,GroundedSpeechForEvaluation&&!TypedSpeechForEvaluation&&!TaskCardSpeechForEvaluation,UseWitness(c)):null;

    private static object[] TypedSpeechMessages(DecisionContext c,ModelProfile profile,string instruction,string prompt,string repair,TypedSpeechView typed)
    {
        if(typed.Witness)return WitnessTurn.Messages(c,profile,instruction,repair,typed);
        if(typed.Grounded is {} turn)return turn.Messages(c,profile,instruction,prompt,repair,typed);
        if(typed.TaskCard)return TaskCardSpeechCandidate.TaskCardMessages(c,profile,instruction,prompt,repair,typed);
        var messages=new List<object>{new{role="system",content=instruction+"\n"+prompt}};
        var latest=typed.Packet.LatestOther;var question=typed.Packet.OpenQuestion;
        string earlier=question!=null&&(latest==null||!question.SameRecord(latest))?"\nEarlier question from "+typed.Alias(question.SpeakerId)+": "+TypedSpeechView.Quote(question.Text):"";
        string current=(latest!=null?typed.Alias(latest.SpeakerId)+" just said"+typed.Address(latest)+" "+TypedSpeechView.Quote(latest.Text):"Begin the conversation.")+earlier+"\nReply as "+typed.Alias(c.CreatureId)+" now."+NextTurnTask(c,typed.Heard)+repair;
        // Count actual rendered text, including an independently retained open
        // question. Keep the existing 512-byte history ceiling and suffix
        // eviction; the existing outer request budget is still authoritative.
        int available=profile.ContextLength-Math.Min(profile.MaxOutputTokens,SpeechLimits.OutputTokens)-(profile.EnableThinking?profile.ReasoningTokenBudget:0)-ModelRequestPolicy.EstimatePromptTokens(instruction+prompt+current)-64;
        int characters=Math.Clamp(available*2,0,512),used=0;
        var retained=new List<(string Role,string Content)>();
        foreach(var line in typed.History().AsEnumerable().Reverse())
        {
            string role=line.SpeakerId==c.CreatureId?"assistant":"user";
            string content=role=="assistant"?JsonSerializer.Serialize(new{speech=line.Text,leave=false,to=typed.Code(line.RecipientId)}):typed.Alias(line.SpeakerId)+" said"+typed.Address(line)+" "+TypedSpeechView.Quote(line.Text);
            int cost=Encoding.UTF8.GetByteCount(content)+40;if(used+cost>characters)break;
            retained.Insert(0,(role,content));used+=cost;
        }
        foreach(var line in retained)messages.Add(new{role=line.Role,content=line.Content});
        messages.Add(new{role="user",content=current});return messages.ToArray();
    }
}
