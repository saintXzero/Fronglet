using System.Text.RegularExpressions;

namespace Fronglet.Simulation;

// A place can be explored without being given a canonical name, location or purpose.
internal static class FrongKnowledge
{
    internal const string GeneralTopic="general";
    internal const string HatchMemory="I remember hatching.";
    internal const string LegacyHatchMemory="I hatched from an egg into this clearing.";
    internal const string Prompt="You know you are a Frong, not where you are or why you are here. Use what you notice or remember; a name you hear isn't a fact. If unsure, say so.";
    internal static string TopicForPrompt(string topic)=>topic=="the clearing"?GeneralTopic:topic;
    // Render only the exact engine-authored legacy hatch note more neutrally.
    // Do not filter quoted speech, player text or the durable snapshot.
    internal static string MemoryText(MemoryEvent memory)=>
        memory.OtherId==Guid.Empty&&memory.Text==LegacyHatchMemory?HatchMemory:memory.Text;

    private static readonly Regex ObsoletePlaceName=new(@"\bthe[ \t]+clearing\b(?![ \t]+of\b)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static bool IntroducesLegacyName(string reply,string heard,string? openQuestion)=>
        ObsoletePlaceName.IsMatch(reply)&&!ObsoletePlaceName.IsMatch(heard)&&!ObsoletePlaceName.IsMatch(openQuestion??"");
}
