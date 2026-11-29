using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text;
using System.Text.RegularExpressions;

namespace Fronglet.Inference;

/// <summary>Optional Bionic CLI loading, after the caller validates its API and exact model IDs.</summary>
public static class LocalModelSetup
{
    private static readonly SemaphoreSlim SetupGate=new(1,1);
    private static readonly ModelLeaseManager Leases=new(new CliModelControl());
    public static IReadOnlyList<string> OwnedModelIds=>Leases.OwnedModelIds;
    internal static bool UsesManagedEndpoint(string endpoint)=>string.Equals(endpoint.TrimEnd('/'),"http://127.0.0.1:1244/v1",StringComparison.Ordinal);

    /// <summary>Leaves already loaded models and every other endpoint unchanged. A missing CLI permits server JIT loading.</summary>
    public static async Task<IReadOnlyList<string>> EnsureLoadedAsync(ModelProfile[] profiles,CancellationToken cancellationToken,IProgress<ModelLoadProgress>? progress=null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        foreach(var profile in profiles)profile.Validate();
        var local=profiles.Where(p=>UsesManagedEndpoint(p.Endpoint)).DistinctBy(p=>p.ApiModelId,StringComparer.Ordinal).ToArray();
        string cli=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".lmstudio","bin","lms.exe");
        if(local.Length==0 || !OperatingSystem.IsWindows() || !File.Exists(cli)){progress?.Report(new("Server","","The configured API server controls model loading."));return Array.Empty<string>();}
        await SetupGate.WaitAsync(cancellationToken);
        try{return await Leases.EnsureLoadedAsync(local,cancellationToken,progress);}finally{SetupGate.Release();}
    }
    /// <summary>Call after cognition stops. Only instances created by this game process are released; pre-existing user models are preserved.</summary>
    public static async Task<IReadOnlyList<string>> ReleaseOwnedAsync(CancellationToken cancellationToken=default)
    {await SetupGate.WaitAsync(cancellationToken);try{return await Leases.ReleaseOwnedAsync(cancellationToken);}finally{SetupGate.Release();}}

    internal static HashSet<string> ParseLoadedIdentifiers(string json)
    {
        using var document=JsonDocument.Parse(json);
        if(document.RootElement.ValueKind!=JsonValueKind.Array)throw new InvalidDataException("Bionic returned an invalid loaded-model list.");
        var identifiers=new HashSet<string>(StringComparer.Ordinal);
        foreach(var model in document.RootElement.EnumerateArray())
        {
            if(model.ValueKind!=JsonValueKind.Object || !model.TryGetProperty("identifier",out var id) || id.ValueKind!=JsonValueKind.String || string.IsNullOrWhiteSpace(id.GetString()))throw new InvalidDataException("Bionic returned a loaded model without an identifier.");
            identifiers.Add(id.GetString()!);
        }
        return identifiers;
    }

    private static async Task<string> RunCliAsync(string cli,string[] arguments,TimeSpan maximumTime,CancellationToken cancellationToken,IProgress<string>? progress=null)
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);timeout.CancelAfter(maximumTime);
        var start=new ProcessStartInfo(cli){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var argument in arguments)start.ArgumentList.Add(argument);
        using var process=new Process{StartInfo=start};
        if(!process.Start())throw new InvalidOperationException("Could not start the Bionic model loader.");
        try
        {
            async Task<string> ReadOutput(StreamReader reader)
            {
                var all=new StringBuilder();var line=new StringBuilder();var buffer=new char[256];int count;
                while((count=await reader.ReadAsync(buffer.AsMemory(),timeout.Token))>0)
                {
                    all.Append(buffer,0,count);
                    for(int i=0;i<count;i++){char c=buffer[i];if(c is '\r' or '\n'){if(line.Length>0){progress?.Report(line.ToString());line.Clear();}}else if(line.Length<800)line.Append(c);}
                }
                if(line.Length>0)progress?.Report(line.ToString());return all.ToString();
            }
            var output=ReadOutput(process.StandardOutput);
            var errors=ReadOutput(process.StandardError);
            await process.WaitForExitAsync(timeout.Token);
            string stdout=await output;string stderr=await errors;
            if(process.ExitCode!=0)throw new InvalidOperationException("Bionic model setup failed: "+(stderr.Length>800?stderr[..800]:stderr));
            return stdout;
        }
        catch
        {
            // Only terminate the CLI process created by this invocation, never the Bionic host or model servers.
            try{if(!process.HasExited)process.Kill(entireProcessTree:false);}catch(InvalidOperationException){}
            throw;
        }
    }
    private sealed class CliModelControl : IModelControl
    {
        private string Cli=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".lmstudio","bin","lms.exe");
        public async Task<HashSet<string>> LoadedAsync(CancellationToken token)=>ParseLoadedIdentifiers(await RunCliAsync(Cli,["ps","--json"],TimeSpan.FromSeconds(10),token));
        public async Task LoadAsync(ModelProfile profile,CancellationToken token,IProgress<string>? output=null)=>await RunCliAsync(Cli,["load",profile.ApiModelId,"--identifier",profile.ApiModelId,"--context-length",profile.ContextLength.ToString(CultureInfo.InvariantCulture),"--parallel",profile.ConcurrencyLimit.ToString(CultureInfo.InvariantCulture),"--ttl","600","--yes"],TimeSpan.FromMinutes(3),token,output);
        public async Task UnloadAsync(string identifier,CancellationToken token)=>await RunCliAsync(Cli,["unload",identifier],TimeSpan.FromSeconds(15),token);
    }
}

public sealed record ModelLoadProgress(string Stage,string ModelId,string Message,float? Fraction=null)
{
    internal static ModelLoadProgress FromOutput(string model,string line)
    {
        string clean=Regex.Replace(line,@"\x1B\[[0-?]*[ -/]*[@-~]","").Trim();if(clean.Length>250)clean=clean[..250];
        var match=Regex.Match(clean,@"(?<![\d.])(\d{1,3}(?:\.\d+)?)\s*%");float? fraction=null;
        if(match.Success&&float.TryParse(match.Groups[1].Value,NumberStyles.Float,CultureInfo.InvariantCulture,out float percentage)&&percentage is >=0 and <=100)fraction=percentage/100;
        return new("Loading",model,clean,fraction);
    }
}
internal sealed class InlineProgress<T>(Action<T> report):IProgress<T>{public void Report(T value)=>report(value);}
