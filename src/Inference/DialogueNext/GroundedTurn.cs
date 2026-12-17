using System.Text;
using System.Text.RegularExpressions;
using Fronglet.Simulation;

namespace Fronglet.Inference;

// Read-only per-request lens, not a save structure, belief update, extra model call, or semantic judge.
// A speaker's attributed line can support a self-report, never an assertion that an event happened.
internal sealed record GroundedTurn(Guid? QuestionId,Guid? Questioner,Guid? Subject,string Domain,
    Guid? QuoteId,Guid? QuoteOwner,string? Quote,string Move)
{
    internal const string Variant="grounded-v1";
    private const RegexOptions Opt=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.NonBacktracking;
    private static Regex R(string pattern)=>new(pattern, Opt);
    private static readonly Regex Food=R(@"\b(?:food|meal|snack|fruit|fish|seafood|apples?|mushrooms?|berr(?:y|ies)|seeds?)\b");
    private static readonly Regex Activity=R(@"\b(?:activit(?:y|ies)|hobb(?:y|ies)|fishing|walking|reading|swimming|gardening|hiking|foraging|singing)\b");
    private static readonly Regex Pref=R(@"\b(?:prefer|enjoy|dislike|hate|like|love|favou?rite)\b");
    private static readonly Regex Mine=R(@"\bmy\s+(?:current\s+|new\s+)?(?:favou?rite|preferences?|food|hobby|activity)\b|\bwhat\s+(?:food\s+|activity\s+)?I\s+(?:like|prefer|enjoy)\b");
    private static readonly Regex Yours=R(@"\byour\s+(?:current\s+|new\s+)?(?:favou?rite|preferences?|food|hobby|activity)\b|\byou\s+(?:(?:still|now|usually|most|really)\s+)*(?:like|prefer|enjoy|love|dislike|hate)\b");
    private static readonly Regex Third=R(@"\b(?:their|his|her|our|we|they|he|she)\b|['’]s\s+(?:favou?rite|preferences?|food|hobby|activity)\b");
    private static readonly Regex Uncertain=R(@"\b(?:if|would|might|maybe|suppose|perhaps|said|told|asked|apparently|pretend|wish|wonder)\b");
    private static readonly Regex OwnPref=R(@"(?:^|[.!;]\s*)\s*(?:i\s+(?:(?:now|really|still|usually|also|actually|no longer|don't|do not)\s+)*(?:prefer|like|love|enjoy|dislike|hate)\b|my\s+favou?rite\b)");
    private static readonly Regex PastEvent=R(@"\b(?:remember when|actually (?:observed|built)|we built|did we|have you (?:ever )?(?:seen|met|built))\b");
    private static readonly Regex Assessment=R(@"\b(?:safe|dangerous|scary|secure|shelter(?:s|ed)?|worr(?:y|ied))\b");
    private static string DomainOf(string text)
    {
        bool food=Food.IsMatch(text),activity=Activity.IsMatch(text);
        return (food,activity) switch{(true,false)=>"food",(false,true)=>"activity",_=>"unspecified"};
    }
    private static bool IsExpression(string text,string domain)
    {
        if(text.Length is 0 or >180||text.Contains('?')||text.IndexOfAny(['"', '“','”'])>=0||Uncertain.IsMatch(text))return false;
        // Match subject and domain within a self-expression clause, not across unrelated sentences.
        return Regex.Split(text,"[.!;,]").Any(cl=>OwnPref.IsMatch(cl)&&DomainOf(cl)==domain&&!Third.IsMatch(cl));
    }
    internal static GroundedTurn From(DecisionContext c)
    {
        var p=c.SpeechPacket??throw new ArgumentException("Heard packet required.",nameof(c));
        var q=p.OpenQuestion;string text=q?.Text??"";
        var clauses=Regex.Split(text,"[.!;]").Where(s=>s.Contains('?')).ToArray();var ask=clauses.Length==1?clauses[0].Trim():"";
        // Never reconstruct a question from unrelated/latest speech. Use real pending directed/broadcast questions only.
        string domain=DomainOf(ask);Guid? subject=null;
        if(q!=null&&domain!="unspecified"&&Pref.IsMatch(ask)&&!Third.IsMatch(ask)&&ask.Count(ch=>ch=='?')==1)
        {
            bool mine=Mine.IsMatch(ask),yours=Yours.IsMatch(ask);
            if(mine!=yours)subject=mine?q.SpeakerId:c.CreatureId;
        }
        var lines=p.Window.Concat(new[]{p.LastOwn}.OfType<TypedSpeechLine>()).OrderByDescending(l=>l.Ordinal);
        var quote=subject.HasValue?lines.FirstOrDefault(l=>l.SpeakerId==subject&&l.MessageId.HasValue&&l.MessageId!=q?.MessageId&&IsExpression(l.Text,domain)):null;
        var note=subject.HasValue?c.TurnState?.Facts.FirstOrDefault(f=>f.SpeakerId==subject&&f.MessageId!=Guid.Empty&&f.MessageId!=q?.MessageId&&f.Kind=="preferences"&&IsExpression(f.Text,domain)):null;
        // If a valid candidate note is outside the window, its chronology relative to a different
        // in-window quote is unavailable. Keep uncertainty rather than overwriting a possible change.
        bool unordered=quote!=null&&note!=null&&quote.Text!=note.Text&&!lines.Any(l=>l.SpeakerId==subject&&l.MessageId==note.MessageId);
        if(unordered){quote=null;note=null;}
        var current=p.LatestOther;
        bool recurring=current!=null&&Assessment.IsMatch(current.Text)&&p.Window.Any(l=>l.SpeakerId==c.CreatureId&&l.Ordinal<current.Ordinal&&Assessment.IsMatch(l.Text));
        string move=q!=null?(subject.HasValue?"attribute":PastEvent.IsMatch(ask)?"verify":"answer"):
            c.TurnState?.TopicStatus=="fatigued"||recurring?"change-or-close":current!=null?"take-up":"open";
        return new(q?.MessageId,q?.SpeakerId,subject,domain,quote?.MessageId??note?.MessageId,quote?.SpeakerId??note?.SpeakerId,quote?.Text??note?.Text,move);
    }

    internal object[] Messages(DecisionContext c,ModelProfile profile,string instruction,string prompt,string repair,TypedSpeechView v)
    {
        var p=v.Packet;var current=p.OpenQuestion??p.LatestOther;var b=new StringBuilder();
        if(Quote!=null&&QuoteOwner is {} owner)b.AppendLine((owner==c.CreatureId?"You previously said ":v.Alias(owner)+" previously said ")+TypedSpeechView.Quote(Quote)+".");
        if(current!=null)b.AppendLine(v.Alias(current.SpeakerId)+(p.OpenQuestion!=null?" asks":" says")+v.Address(current)+": "+TypedSpeechView.Quote(current.Text));
        b.Append(Move switch{
            "attribute" when Subject==c.CreatureId=>"Give your own "+Domain+" preference. You may have changed your mind.",
            "attribute" when Quote!=null=>"Tell them what you heard about their "+Domain+" preference, not what you witnessed.",
            "attribute"=>"They ask about their "+Domain+" preference. If you haven't heard it, say so.",
            "verify"=>"Only an observation or completed action supports a past event. You can say you don't know.",
            "answer"=>"Address that question without guessing someone else's experience.",
            "change-or-close"=>c.CanLeaveConversation?"The theme has come up again. Offer a different angle, disagree, or wrap up.":"The theme has come up again. Offer a different angle or a brief disagreement.",
            "take-up"=>"Pick up one specific thing they just said. A question, a different view, or a brief reply is enough.",
            _=>"Start with something you care about now."});
        b.Append(repair);
        // Keep only whole attributed records within the same optional 512-byte history ceiling as typed.
        // On a preference question omit unrelated other-person preferences entirely instead of repeating
        // both candidate answers. Preserve the actual question and named claim; neither is game truth.
        int available=profile.ContextLength-Math.Min(profile.MaxOutputTokens,SpeechLimits.OutputTokens)-
            (profile.EnableThinking?profile.ReasoningTokenBudget:0)-ModelRequestPolicy.EstimatePromptTokens(instruction+prompt+b)-64;
        int budget=Math.Clamp(2*available,0,512);var history=new List<string>();
        foreach(var l in p.Window.Reverse())
        {
            if(history.Count>=2)break;
            if(current?.SameRecord(l)==true||p.OpenQuestion?.SameRecord(l)==true||
                (QuoteId.HasValue&&l.MessageId==QuoteId&&l.SpeakerId==QuoteOwner))continue;
            if(Move=="attribute"&&Pref.IsMatch(l.Text))continue;
            var line=(l.SpeakerId==c.CreatureId?"You":v.Alias(l.SpeakerId))+" said"+v.Address(l)+": "+TypedSpeechView.Quote(l.Text);
            int bytes=Encoding.UTF8.GetByteCount(line)+1;if(bytes>budget)break;
            history.Insert(0,line);budget-=bytes;
        }
        string user=(history.Count==0?"":string.Join('\n',history)+"\n")+b;
        return [new{role="system",content=instruction+"\n"+prompt},new{role="user",content=user}];
    }
}
