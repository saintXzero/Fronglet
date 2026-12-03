using System.Net;
using System.Text;
using System.Text.Json;

// Diagnostic flags are deliberately narrow. They do not measure empathy,
// factual correctness, or establish that a conversation is natural.
internal static class ConversationLabReport
{
    public static void ExportProfiles(string database,string directory)
    {
        if(Directory.Exists(directory))throw new IOException("Choose a new private profile-copy directory.");
        var snapshot=Fronglet.Persistence.SqliteWorldStore.Load(Path.GetFullPath(database));
        var profiles=snapshot.ModelProfiles??throw new InvalidDataException("This legacy world has no model profiles. Select a configuration directory explicitly.");
        Fronglet.Inference.ModelConfigurationStore.Save(directory,profiles);
        Console.WriteLine("Read-only world profile copy: "+Path.GetFullPath(directory));
    }
    public static void Write(string path)
    {
        var rows=File.ReadLines(path).Select(line=>JsonDocument.Parse(line).RootElement.Clone()).ToArray();
        static string S(JsonElement row,string key)=>row.TryGetProperty(key,out var value)?value.ToString():"";
        static string Normalize(string value)=>string.Join(" ",value.ToLowerInvariant().Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries)).Trim('.',',','!','?');
        var names=new Dictionary<string,string>();
        string baseline=rows.Any(r=>S(r,"mode")=="v0.03.4-baseline")?"v0.03.4":"v0.03.1";
        var text=new StringBuilder("# Conversation laboratory\n\nReal requests through production inference, admission, validation and playback. Fixture openers are scripted; all numbered responses below are model outputs. Baseline is the "+baseline+" speech builder; candidate is current code. Free runs diverge after their first reply and are behavioral samples, not paired token benchmarks.\n\n");
        var counts=new Dictionary<string,(int Accepted,int Failed,int Echo,int Repeated)>();
        var lastOther=new Dictionary<string,string>();var seen=new Dictionary<string,HashSet<string>>();
        foreach(var row in rows)
        {
            string kind=S(row,"kind"),mode=S(row,"mode"),scenario=S(row,"scenario"),key=mode+" / "+scenario;
            if(kind=="turn_context")names[S(row,"RequestId")]=S(row,"Name");
            if(kind=="turn_result")
            {
                string speech=S(row,"Message"),name=names.GetValueOrDefault(S(row,"RequestId"),"Unknown"),normalized=Normalize(speech);
                bool accepted=row.GetProperty("accepted").GetBoolean(),echo=accepted&&normalized.Length>20&&lastOther.GetValueOrDefault(key)==normalized;
                string ownKey=key+" / "+name;if(!seen.TryGetValue(ownKey,out var own))seen[ownKey]=own=[];
                bool repeated=accepted&&normalized.Length>20&&own.Contains(normalized);var c=counts.GetValueOrDefault(mode);
                counts[mode]=(c.Accepted+(accepted?1:0),c.Failed+(accepted?0:1),c.Echo+(echo?1:0),c.Repeated+(repeated?1:0));
                if(accepted){own.Add(normalized);lastOther[key]=normalized;}
                text.AppendLine($"**{key}, turn {S(row,"turn")} — {name}** ({(accepted?"accepted":"rejected")}, {S(row,"wallMilliseconds")} ms)");
                text.AppendLine(speech.Length>0?speech:"[no visible speech]");
                if(echo||repeated)text.AppendLine("Flag: "+(echo?"exact cross-speaker echo ":"")+(repeated?"repeated own sentence":""));
                if(S(row,"Error").Length>0)
                {
                    text.AppendLine("Error: "+S(row,"Error")+" "+S(row,"ErrorDetail"));
                    var attempt=rows.LastOrDefault(r=>S(r,"kind")=="http_attempt"&&S(r.GetProperty("attempt"),"RequestId")==S(row,"RequestId"));
                    if(attempt.ValueKind!=JsonValueKind.Undefined)text.AppendLine("Rejected visible JSON: "+S(attempt.GetProperty("attempt"),"RejectedVisibleJson"));
                }
                text.AppendLine();
            }
        }
        text.AppendLine("## Measured counts\n\nAccepted means simulation accepted the response; rejected attempts remain in the JSONL, including raw visible JSON. Echo/repetition counts only flag normalized exact matches longer than 20 characters; inspect transcripts for semantic repetition and question evasion.");
        foreach(var (mode,c) in counts)text.AppendLine($"- {mode}: {c.Accepted} accepted, {c.Failed} rejected/error, {c.Echo} exact partner echoes, {c.Repeated} repeated own sentences.");
        foreach(var group in rows.Where(r=>S(r,"kind")=="http_attempt").GroupBy(r=>S(r,"mode")))
        {
            long totalInput=0,totalOutput=0;int unknown=0;
            foreach(var r in group){var a=r.GetProperty("attempt");if(a.TryGetProperty("InputTokens",out var i)&&i.TryGetInt64(out long n))totalInput+=n;else unknown++;if(a.TryGetProperty("OutputTokens",out var o)&&o.TryGetInt64(out long m))totalOutput+=m;}
            text.AppendLine($"- {group.Key}: {group.Count()} HTTP attempts; reported prompt {totalInput}, output {totalOutput} tokens; {unknown} attempts with unknown prompt usage. Counts include retries and planning.");
        }
        text.AppendLine("\nReview: Does each answer address the actual question? Whose preference is it? Does a follow-up build on new information? Are feelings acknowledged specifically? Are prior topics repeated? These require transcript review, not just counters. See JSONL for exact profiles, Thinking, backend identity, scripted fixture history and cleanup evidence.");
        File.WriteAllText(Path.ChangeExtension(path,"md"),text.ToString());
        File.WriteAllText(Path.ChangeExtension(path,"html"),"<!doctype html><meta charset=utf-8><title>Fronglet conversation laboratory</title><style>body{background:#12372f;color:#f2e6b9;font:16px/1.6 system-ui;max-width:1000px;margin:40px auto;padding:24px}pre{white-space:pre-wrap;overflow-wrap:anywhere;font:inherit}</style><pre>"+WebUtility.HtmlEncode(text.ToString())+"</pre>");
    }
}
