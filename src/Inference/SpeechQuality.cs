using System.Text.RegularExpressions;

namespace Fronglet.Inference;

public sealed partial class LocalInferenceProvider
{
    private static readonly Regex DossierSpeech=new(@"\bperceived identity\b|\b(?:affinity|trust|sociability|curiosity|empathy|greed|mood|fear|sadness|hunger|energy)\s*(?:[:=]\s*)?\d+\s*(?:/\s*100|%|(?=;|$))|(?:^|[.!?;]\s*)\s*(?:latest heard speech|recent audible turns|my recent sentences(?: to avoid| \(do not repeat\))?|personal relationship and retrieved evidence|own feeling|personal appraisal|focus|(?:your )?traits|recipients|earlier evidence(?: \(not new speech\))?|optional approach|your appraisal|intention for this exchange|relevant memory|m\d+|known evidence|heard from|other speaker|system|assistant|user)\s*:|(?:^|[.!?;]\s*)\s*about [^:]{1,60}\(perceived identity\)\s*:",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private static void ValidateSpeechQuality(string speech,DecisionContext context,IEnumerable<PerceivedFrong> people)
    {
        // Concrete prompt/template artefacts only. Ordinary words such as trust,
        // names and memory remain valid. No claim of semantic hallucination detection.
        if(DossierSpeech.IsMatch(speech)||speech.Contains("<think>",StringComparison.OrdinalIgnoreCase)||speech.Contains("</think>",StringComparison.OrdinalIgnoreCase)||speech.Contains("<|",StringComparison.Ordinal)||speech.Contains("|>",StringComparison.Ordinal)||speech.StartsWith("{",StringComparison.Ordinal)||speech.StartsWith("```",StringComparison.Ordinal)||speech.Contains('\n')||speech.Contains('\r'))
            throw new ModelResponseException("InvalidSpeech","speech","Visible speech contains prompt scaffolding or template delimiters.");
        foreach(string name in people.Select(p=>p.Name).Append(context.Name).Where(n=>!string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            // Names in ordinary speech are fine; a transcript speaker label is not.
            if(Regex.IsMatch(speech,@"(?:^|[.!?;]\s*)\s*"+Regex.Escape(name)+@"\s*:",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))
                throw new ModelResponseException("InvalidSpeech","speech","Visible speech contains a transcript speaker label.");
        }
    }
}
