using Fronglet.Inference;
using System.Text.RegularExpressions;

namespace Fronglet.Simulation;

// A note is a quotation of what a partner said, not a verified world fact or a
// write to their emotional state. The original delivered message ID is its source.
public sealed record PartnerNote(Guid MessageId,double Time,string Kind,string Text);
public sealed record AcquaintanceState(Guid PartnerId,int Encounters,Guid LastSessionId,double LastEncounter,List<PartnerNote> Notes,PartnerNote? OpenQuestion=null);
public sealed record SocialTurnIntent(string Goal,string LatestOtherSpeech,string Traits,string Emotion,string RelevantObservation,string Needs,string Relationship="");

public sealed partial class Frong
{
    internal Dictionary<Guid,AcquaintanceState> Acquaintances {get;}=[];
    public AcquaintanceState? KnownPartner(Guid partnerId)=>Acquaintances.TryGetValue(partnerId,out var p)?p with{Notes=p.Notes.ToList()}:null;
}

public sealed partial class SimulationWorld
{
    internal const int AcquaintanceLimit=64,PartnerNoteLimit=8;
    private static readonly Regex FirstPerson=new(@"\b(?:i|i'm|i’ve|i've|my|me)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private static readonly Regex Intro=new(@"\b(?:my name is|call me|i am called|i'm called)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private static readonly Regex Feeling=new(@"\b(?:feel|feels|feeling|sad|lonely|happy|afraid|worried|angry|scared|excited|upset|miss|proud|hurt|anxious|joy)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private static readonly Regex Preference=new(@"\b(?:enjoy|prefer|favorite|favourite|like|love|dislike|hate)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private static readonly Regex Plans=new(@"\b(?:plan|want to|hope to|wish to|tomorrow|will try|would rather|intend|promise)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private static readonly Regex Experience=new(@"\b(?:saw|found|heard|visited|made|helped|played|explored|learned|remember|tried)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private static readonly Regex Farewell=new(@"\b(?:goodbye|see you later|talk later|must go|have to go|farewell)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private static readonly Regex QuestionStart=new(@"^(?:why|what|how|where|when|who|which|do|did|does|are|is|was|were|can|could|would|will|have|has|may)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static bool IsQuestion(string text)=>text.Contains('?')||QuestionStart.IsMatch(text.TrimStart());
    internal static string? PersonalNoteKind(string text)
    {
        // Conservative extraction: never turn questions, imperatives or third-person
        // reports into knowledge about a partner. A self-report remains a quotation.
        // Preserve the statement in an answer-plus-follow-up utterance. A
        // question alone remains a question and cannot establish a preference.
        if(IsQuestion(text))
        {
            int boundary=text.IndexOfAny(['.','!',';']);
            if(boundary<0||boundary>text.IndexOf('?')&&text.Contains('?'))return null;
            text=text[..boundary];if(IsQuestion(text))return null;
        }
        if(!FirstPerson.IsMatch(text))return null;
        if(Intro.IsMatch(text))return "introduction";
        if(Feeling.IsMatch(text))return "feelings";
        if(Preference.IsMatch(text))return "preferences";
        if(Plans.IsMatch(text))return "plans";
        if(Experience.IsMatch(text))return "experience";
        return null;
    }
    internal static string SocialTopic(string text)
    {
        var terms=MemoryTerms(text);bool Has(params string[] words)=>words.Any(terms.Contains);
        if(Intro.IsMatch(text)||Has("name","introduce"))return "introduction";
        if(Feeling.IsMatch(text))return "feelings";
        if(Preference.IsMatch(text))return "preferences";
        if(Plans.IsMatch(text)||Has("plan","plans","learn"))return "plans";
        if(Has("dead","died","death","lost","killed"))return "a lost companion";
        if(Has("danger","fire","safe","safety","protect","avoid"))return "safety";
        if(Has("food","fish","berries","eat","hungry","hunger"))return "food";
        if(Has("fishing"))return "fishing";
        if(Has("play","game","games","fun","playing"))return "play";
        if(Has("build","building","house","shelter","wood","timber"))return "construction";
        if(Has("trade","share","gift","barter"))return "cooperation";
        if(Has("friendship","friends","trust","together"))return "relationships";
        if(Has("explore","walk","pond","river","forest","adventure"))return "exploration";
        return "the clearing"; // preserve the legacy presentation label for unclassified speech
    }
    private void LearnPartnerSpeech(Frong listener,Frong speaker,ConversationState session,ConversationLine line)
    {
        if(listener.Id==speaker.Id||line.Id is not {} id||!line.WasHeardBy(listener.Id))return;
        if(!listener.Acquaintances.TryGetValue(speaker.Id,out var prior))
        {
            if(listener.Acquaintances.Count>=AcquaintanceLimit)
                listener.Acquaintances.Remove(listener.Acquaintances.Values.OrderBy(p=>p.LastEncounter).ThenBy(p=>p.PartnerId).First().PartnerId);
            prior=new(speaker.Id,0,Guid.Empty,Time,[]);
        }
        var notes=prior.Notes.ToList();var question=prior.OpenQuestion;
        if(PersonalNoteKind(line.Text) is {} kind&&!notes.Any(n=>n.MessageId==id||n.Kind==kind&&SimilarSpeech(n.Text,line.Text)))
        {
            notes.Add(new(id,Time,kind,line.Text));
            // Protect the most recent explicit introduction against ordinary note churn.
            if(notes.Count>PartnerNoteLimit){int remove=notes.FindIndex(n=>n.Kind!="introduction");notes.RemoveAt(remove<0?0:remove);}
        }
        if(IsQuestion(line.Text)&&(line.RecipientId==null||line.RecipientId==listener.Id))question=new(id,Time,"question",line.Text);
        listener.Acquaintances[speaker.Id]=prior with{Encounters=prior.LastSessionId==session.Id?prior.Encounters:Math.Min(1_000_000,prior.Encounters+1),LastSessionId=session.Id,LastEncounter=Time,Notes=notes,OpenQuestion=question};
    }
    internal static bool HasResponseAttempt(string text)
    {
        if(!IsQuestion(text))return !string.IsNullOrWhiteSpace(text);
        // Conservative clause boundary: a statement before the first question,
        // not a question with a later answer or a comma-separated guess.
        int boundary=text.IndexOfAny(['.','!',';']);int question=text.IndexOf('?');
        if(boundary<=0||question>=0&&boundary>question)return false;
        string prefix=text[..boundary].Trim();
        return prefix.Any(char.IsLetterOrDigit)&&!IsQuestion(prefix);
    }
    private void MarkQuestionResponseAttempt(Frong speaker,ConversationState session,ConversationLine line)
    {
        // An answer clause followed by a question is still a response attempt.
        // Do not infer correctness or clear questions addressed to other listeners.
        if(!HasResponseAttempt(line.Text))return;
        var last=session.Lines.TakeWhile(l=>l.Id!=line.Id).LastOrDefault(l=>l.SpeakerId!=speaker.Id&&l.WasHeardBy(speaker.Id)&&(l.RecipientId==null||l.RecipientId==speaker.Id));
        if(last?.Id is not {} questionId||!IsQuestion(last.Text)||!line.WasHeardBy(last.SpeakerId)||line.RecipientId is {} target&&target!=last.SpeakerId)return;
        if(speaker.Acquaintances.TryGetValue(last.SpeakerId,out var known)&&known.OpenQuestion?.MessageId==questionId)
            speaker.Acquaintances[last.SpeakerId]=known with{OpenQuestion=null};
    }
    private void RestoreAcquaintances(Frong self,List<AcquaintanceState>? saved)
    {
        self.Acquaintances.Clear();if(saved==null)return; // old v3 saves invent no new facts
        bool ValidNote(PartnerNote n)=>n!=null&&n.MessageId!=Guid.Empty&&double.IsFinite(n.Time)&&n.Time>=0&&n.Time<=Time+.01&&n.Text is {Length:>0 and <=SpeechLimits.GameplayCharacters};
        if(saved.Count>AcquaintanceLimit||saved.Any(p=>p==null||p.PartnerId==self.Id||!Creatures.Any(f=>f.Id==p.PartnerId)||p.Encounters is <1 or >1_000_000||p.LastSessionId==Guid.Empty||!double.IsFinite(p.LastEncounter)||p.LastEncounter<0||p.LastEncounter>Time+.01||p.Notes==null||p.Notes.Count>PartnerNoteLimit||p.Notes.Any(n=>!ValidNote(n)||n.Time>p.LastEncounter+.01||PersonalNoteKind(n.Text)!=n.Kind)||p.Notes.Select(n=>n.MessageId).Distinct().Count()!=p.Notes.Count||p.OpenQuestion is {} q&&(!ValidNote(q)||q.Kind!="question"||!IsQuestion(q.Text)||q.Time>p.LastEncounter+.01))||saved.Select(p=>p.PartnerId).Distinct().Count()!=saved.Count)throw new InvalidDataException("Invalid personal acquaintance evidence.");
        // A source still present in the archive must agree with the note. Older
        // quotations may outlive that bounded archive; they remain attributed.
        foreach(var p in saved)
        {
            foreach(var n in p.Notes.Concat(p.OpenQuestion is {} q?new[]{q}:Array.Empty<PartnerNote>()))
            {
                if(self.SocialEpisodes.FirstOrDefault(e=>e.Id==n.MessageId) is {} e&&(e.SpeakerId!=p.PartnerId||e.Text!=n.Text||Math.Abs(e.Time-n.Time)>.01))throw new InvalidDataException("Acquaintance source contradicts delivered archive.");
                if(Conversations.SelectMany(c=>c.Lines).FirstOrDefault(l=>l.Id==n.MessageId) is {} line&&(!line.WasHeardBy(self.Id)||line.SpeakerId!=p.PartnerId||line.Text!=n.Text))throw new InvalidDataException("Acquaintance source contradicts active transcript delivery.");
            }
            self.Acquaintances.Add(p.PartnerId,p with{Notes=p.Notes.ToList()});
        }
    }
    internal static bool TopicFatigued(IEnumerable<ConversationLine> lines)
    {
        var delivered=lines.Where(l=>l.Delivery is "legacy" or "delivered").ToArray();
        var recent=delivered.TakeLast(6).ToArray();if(recent.Length<6)return false;
        var dominant=recent.GroupBy(l=>SocialTopic(l.Text)).OrderByDescending(g=>g.Count()).First();
        if(dominant.Count()<5)return false;
        if(dominant.Key=="the clearing"&&!recent.Any(l=>recent.Any(other=>other!=l&&RelatedQuestion(l.Text,other.Text))))return false;
        // A fresh personal detail is progress even when the subject stays the same.
        if(recent.TakeLast(2).Any(l=>PersonalNoteKind(l.Text)!=null&&!delivered.TakeWhile(old=>old!=l).Any(old=>old.SpeakerId==l.SpeakerId&&SimilarSpeech(old.Text,l.Text))))return false;
        var questions=recent.Where(l=>IsQuestion(l.Text)).ToArray();
        // Let genuinely new questions continue, but repeated paraphrases do not
        // indefinitely exempt the topic from fatigue.
        var last=recent[^1];if(IsQuestion(last.Text)&&!questions.Take(questions.Length-1).Any(q=>RelatedQuestion(q.Text,last.Text)))return false;
        return true;
    }
    private static bool RelatedQuestion(string a,string b)
    {
        var first=MemoryTerms(a);var second=MemoryTerms(b);
        return SimilarSpeech(a,b)||first.Count>0&&second.Count>0&&first.Intersect(second).Count()/(double)Math.Min(first.Count,second.Count)>=.6;
    }
    private static bool UrgentSocialNeed(Frong f)=>f.Hunger>75||f.Energy<25||f.Fear>75||f.Bleeding>0||f.Health<40;
    private bool MayLeaveConversation(Frong f,Frong? peer,ConversationState? session,ConversationLine? latest)
    {
        if(session==null||UrgentSocialNeed(f))return true;
        var delivered=session.Lines.Where(l=>l.WasHeardBy(f.Id)).ToArray();
        if(TopicFatigued(delivered)||latest!=null&&Farewell.IsMatch(latest.Text))return true;
        if(latest==null||IsQuestion(latest.Text))return false;
        if(peer!=null&&f.Relationships.GetValueOrDefault(peer.Id,50)<35||f.Personality.Sociability<.25f)return true;
        // A healthy, engaged exchange may continue past ten turns, but gets a
        // natural exit opportunity after a substantive exchange without a question.
        return delivered.Length>=10;
    }
    private SocialTurnIntent BuildSocialIntent(Frong self,Frong? peer,ConversationState? session,ConversationLine? latest)
    {
        var known=peer==null?null:self.Acquaintances.GetValueOrDefault(peer.Id);
        string goal;
        bool fatigued=session!=null&&TopicFatigued(session.Lines.Where(l=>l.WasHeardBy(self.Id)));
        if(latest!=null&&IsQuestion(latest.Text))goal="Answer the latest question first. "+(fatigued?"Then change the repeated subject or close naturally.":"If useful, ask a different, related question.");
        else if(latest!=null&&PersonalNoteKind(latest.Text)=="feelings")goal="Respond to the expressed feeling. Ask what would help or about a reason they have not already given.";
        else if(latest!=null&&PersonalNoteKind(latest.Text) is "preferences" or "plans")goal="Respond to their preference or plan with your own view or a specific related question.";
        else if(fatigued)goal="The subject is tired. Choose a different personal interest, experience or plan, or close naturally.";
        else if(known==null&&!self.SocialEpisodes.Any(e=>peer!=null&&e.OtherId==peer.Id&&e.SpeakerId==peer.Id))goal="Introduce yourself or learn one thing about this creature.";
        else if(known?.OpenQuestion is {} question)goal="A previous heard question may still need a response: "+question.Text;
        else goal="React to what they just said, or ask a new question about it.";
        var traits=new[]{(self.Personality.Curiosity,"curious","reserved"),(self.Personality.Sociability,"sociable","solitary"),(self.Personality.Empathy,"empathetic","detached"),(self.Personality.Trust,"trusting","cautious"),(self.Personality.Ambition,"ambitious","content"),(self.Personality.Greed,"possessive","generous")};
        string descriptive=string.Join(", ",traits.OrderByDescending(t=>Math.Abs(t.Item1-.5f)).Take(2).Select(t=>t.Item1>=.5f?t.Item2:t.Item3));
        string emotion="";
        if(self.Emotions.Dominant is "fear" or "sadness" or "anger" or "joy"||latest!=null&&IsQuestion(latest.Text)&&SocialTopic(latest.Text)=="feelings")
            emotion="You feel "+self.Emotions.Dominant+". Your appraisal: "+LimitText(self.Emotions.Cause,160);
        var queryTerms=MemoryTerms(latest?.Text??"");
        var observation=self.EventJournal.Where(p=>p.Direct&&p.SubjectId!=peer?.Id&&p.Type is not("living" or "conversation")&&Time-p.Time<180&&(latest==null||queryTerms.Overlaps(MemoryTerms(p.Description)))).OrderByDescending(p=>p.Time).FirstOrDefault();
        string needs=UrgentSocialNeed(self)?"I may need "+(self.Hunger>75?"food":self.Energy<25?"rest":self.Fear>75?"safety":"help with injury")+" soon.":"";
        string relationship=peer==null?"":known==null&&!self.SocialEpisodes.Any(e=>e.OtherId==peer.Id&&e.SpeakerId==peer.Id)?"No earlier conversation heard.":known is {Encounters:>1}?"You have heard them before.":"You have heard them speak.";
        if(peer!=null&&self.Relationships.TryGetValue(peer.Id,out var affinity))
        {
            if(affinity>=70)relationship+=" You like their company.";
            else if(affinity<=30)relationship+=" You feel uneasy around them.";
        }
        return new(goal,latest==null?"":(Creatures.Find(f=>f.Id==latest.SpeakerId)?.Name??"Someone")+": "+latest.Text,descriptive,emotion,observation==null?"":"I observed: "+LimitText(observation.Description,160),needs,relationship);
    }
    private static string LimitText(string text,int limit)=>text.Length<=limit?text:text[..limit]+"…";
}
