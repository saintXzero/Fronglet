using System.Text;
using System.Text.RegularExpressions;
namespace Fronglet.Simulation;

public sealed record VocalWord(int Id,string Text,uint Seed)
{
    public string SoundKey=>$"word-{Id:D6}-{Seed:x8}";
}
public sealed record VocalToken(int Id,string Text,uint Seed,char Boundary=' ');
public sealed record VocalLanguageSnapshot(int Version,int NextId,List<VocalWord> Words);

/// <summary>A world's persistent word-to-sound dictionary. Sentence position never changes a word's sound seed.</summary>
public sealed class VocalLanguage(int worldSeed)
{
    private static readonly Regex WordsPattern=new(@"[\p{L}\p{N}]+(?:['’\-][\p{L}\p{N}]+)*",RegexOptions.CultureInvariant);
    private readonly Dictionary<string,VocalWord> _words=new(StringComparer.Ordinal);
    private readonly HashSet<uint> _seeds=[];
    public int Count=>_words.Count;
    public int NextId=>_words.Count+1;
    public IReadOnlyList<VocalToken> Encode(string? sentence)
    {
        if(string.IsNullOrWhiteSpace(sentence))return [];
        if(sentence.Length>1000)throw new ArgumentException("An utterance may contain at most 1000 characters.",nameof(sentence));
        string normalized=sentence.Normalize(NormalizationForm.FormKC);var matches=WordsPattern.Matches(normalized);var result=new List<VocalToken>(matches.Count);
        foreach(Match match in matches)
        {
            string text=Canonical(match.Value);
            if(!_words.TryGetValue(text,out var word))
            {
                int id=NextId;uint seed=SeedFor(worldSeed,id,text);while(seed==0||!_seeds.Add(seed))seed=unchecked(seed*1664525+1013904223);
                word=new(id,text,seed);_words.Add(text,word);
            }
            char boundary=' ';int end=match.Index+match.Length;
            while(end<normalized.Length&&!char.IsLetterOrDigit(normalized[end])){char c=normalized[end++];if(c is '?' or '!'){boundary=c;break;}if(c=='.')boundary='.';else if(c is ',' or ';' or ':')boundary=',';}
            result.Add(new(word.Id,word.Text,word.Seed,boundary));
        }
        return result;
    }
    public VocalLanguageSnapshot Capture()=>new(1,NextId,_words.Values.OrderBy(w=>w.Id).ToList());
    public void Restore(VocalLanguageSnapshot? snapshot)
    {
        Validate(snapshot);_words.Clear();_seeds.Clear();if(snapshot==null)return;
        foreach(var word in snapshot.Words){_words.Add(word.Text,word);_seeds.Add(word.Seed);}
    }
    public static void Validate(VocalLanguageSnapshot? snapshot)
    {
        if(snapshot==null)return;
        if(snapshot.Version!=1||snapshot.Words==null||snapshot.Words.Count>200000||snapshot.NextId!=snapshot.Words.Count+1||snapshot.Words.Any(w=>w==null||w.Id<1||w.Seed==0||string.IsNullOrWhiteSpace(w.Text)||w.Text.Length>1000||Canonical(w.Text)!=w.Text||WordsPattern.Match(w.Text).Value!=w.Text)||snapshot.Words.Select(w=>w.Id).Distinct().Count()!=snapshot.Words.Count||snapshot.Words.Select(w=>w.Text).Distinct(StringComparer.Ordinal).Count()!=snapshot.Words.Count||snapshot.Words.Select(w=>w.Seed).Distinct().Count()!=snapshot.Words.Count||snapshot.Words.Select(w=>w.Id).Order().Where((id,index)=>id!=index+1).Any())
            throw new InvalidDataException("Invalid saved Frong vocabulary.");
    }
    private static string Canonical(string word)=>word.Normalize(NormalizationForm.FormKC).Replace('’','\'').ToLowerInvariant();
    private static uint SeedFor(int worldSeed,int id,string word)
    {
        uint h=2166136261;foreach(byte value in Encoding.UTF8.GetBytes(FormattableString.Invariant($"frong-vocabulary-v1:{worldSeed}:{id}:{word}")))h=unchecked((h^value)*16777619);return h;
    }
}

public sealed partial class SimulationWorld
{
    private VocalLanguage? _vocalLanguage;
    public VocalLanguage Language=>_vocalLanguage??=new(Settings.Seed);
    public IReadOnlyList<VocalToken> EncodeSpeech(string? sentence)
    {int before=Language.Count;var words=Language.Encode(sentence);if(Language.Count!=before)SaveRevision++;return words;}
}
