using System.Text.RegularExpressions;
using Fronglet.Simulation;

namespace Fronglet.Inference;

public sealed partial class LocalInferenceProvider
{
    private static readonly Regex DossierSpeech=new(@"\bperceived identity\b|\b(?:affinity|trust|sociability|curiosity|empathy|greed|mood|fear|sadness|hunger|energy)\s*(?:[:=]\s*)?\d+\s*(?:/\s*100|%|(?=;|$))|(?:^|[.!?;]\s*)\s*(?:latest heard speech|recent audible turns|my recent sentences(?: to avoid| \(do not repeat\))?|personal relationship and retrieved evidence|own feeling|personal appraisal|focus|(?:your )?traits|recipients|earlier evidence(?: \(not new speech\))?|optional approach|your appraisal|intention for this exchange|relevant memory|m\d+|known evidence|heard from|other speaker|system|assistant|user)\s*:|(?:^|[.!?;]\s*)\s*about [^:]{1,60}\(perceived identity\)\s*:",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private void ValidateSpeechQuality(string speech,DecisionContext context,IEnumerable<PerceivedFrong> people)
    {
        bool witness=UseWitness(context);
        if(witness&&Regex.IsMatch(speech,@"^\s*(?:(?:as an? (?:ai|language model)\b)|(?:i (?:am|was)|i['’]m) an? (?:ai|language model)\b|(?:you directly noticed|only a report(?: from [^:]{1,60})?|pledge outcome|your earlier preference|your plan[’']s recorded outcome(?: \(possibly unsuccessful\))?|your last contribution on this topic|personally noticed)\s*:)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.NonBacktracking))
            throw new ModelResponseException("InvalidSpeech","speech","Spoken reply contains an assistant disclaimer or private evidence label.");
        var (_,heard)=LatestSpeech(context);
        if(!LegacyPromptsForEvaluation&&!V035SpeechForEvaluation&&!V034SpeechForEvaluation&&!PreviousSpeechForEvaluation&&
            FrongKnowledge.IntroducesLegacyName(speech,heard,context.TurnState is {QuestionerId:not null,ResponseAttempted:false} q&&q.QuestionerId!=context.CreatureId?q.QuestionText:null))
            throw new ModelResponseException("InvalidSpeech","speech","Do not invent a name for this place. Say what you notice or are unsure about.",repairable:true);
        if(Regex.IsMatch(speech,@"\b(?:I can fly|I flew|my wings|my shell)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))
            throw new ModelResponseException("InvalidSpeech","speech","The response claims a physical ability this creature does not have.",repairable:true);
        var otherNames=people.Where(p=>p.Id!=context.CreatureId).Select(p=>p.Name).ToArray();
        foreach(string name in otherNames.Where(n=>!witness||!n.Equals(context.Name,StringComparison.OrdinalIgnoreCase)))
            if(Regex.IsMatch(speech,@"\b(?:my name is|I am|I'm|I’m)\s+"+Regex.Escape(name)+@"(?=$|[\s.,!?])",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))
                throw new ModelResponseException("InvalidSpeech","speech","The reply adopts another participant's name. Answer as "+context.Name+".",repairable:true);
        bool copiedRecent=(context.ConversationMessage??"").Split(" | ",StringSplitOptions.RemoveEmptyEntries).Any(line=>otherNames.Any(name=>line.StartsWith(name+": ",StringComparison.Ordinal)&&(SimulationWorld.IsSpeechEcho(speech,line[(name.Length+2)..])||CopiesLongPassage(speech,line[(name.Length+2)..]))));
        if(SimulationWorld.IsSpeechEcho(speech,heard)||copiedRecent||CopiesLongPassage(speech,heard))
            throw new ModelResponseException("InvalidSpeech","speech","The response copies the other speaker's sentence.",repairable:true);
        // Concrete prompt/template artefacts only. Ordinary words such as trust,
        // names and memory remain valid. No claim of semantic hallucination detection.
        if(DossierSpeech.IsMatch(speech)||speech.Contains("\"}",StringComparison.Ordinal)||speech.Contains("<think>",StringComparison.OrdinalIgnoreCase)||speech.Contains("</think>",StringComparison.OrdinalIgnoreCase)||speech.Contains("<|",StringComparison.Ordinal)||speech.Contains("|>",StringComparison.Ordinal)||speech.StartsWith("{",StringComparison.Ordinal)||speech.StartsWith("```",StringComparison.Ordinal)||(!context.PreviewMode&&(speech.Contains('\n')||speech.Contains('\r'))))
            throw new ModelResponseException("InvalidSpeech","speech","Visible speech contains prompt scaffolding or template delimiters.");
        foreach(string name in people.Select(p=>p.Name).Append(context.Name).Where(n=>!string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            // Names in ordinary speech are fine; a transcript speaker label is not.
            if(Regex.IsMatch(speech,@"(?:^|[.!?;]\s*)\s*"+Regex.Escape(name)+@"\s*:",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))
                throw new ModelResponseException("InvalidSpeech","speech","Visible speech contains a transcript speaker label.");
        }
    }
    internal static bool CopiesLongPassage(string reply,string prior)
    {
        string[] Words(string value)=>Regex.Matches(value.ToLowerInvariant(),@"[\p{L}\p{N}]+(?:['’-][\p{L}\p{N}]+)*").Select(m=>m.Value).ToArray();
        var a=Words(reply);var b=Words(prior);if(a.Length<8||b.Length<8)return false;
        var lengths=new int[b.Length+1];int longest=0,end=0;
        for(int i=0;i<a.Length;i++)for(int j=b.Length-1;j>=0;j--)
        {lengths[j+1]=a[i]==b[j]?lengths[j]+1:0;if(lengths[j+1]>longest){longest=lengths[j+1];end=i+1;}}
        return longest>=8&&longest>=a.Length*.6&&string.Join(" ",a.Skip(end-longest).Take(longest)).Length>=48;
    }
}
