using System.Diagnostics;
using System.Net.Http;
using System.Globalization;
using System.Text.Json;
using System.Text;
using System.Text.RegularExpressions;

namespace Fronglet.Inference;

/// <summary>Optional Bionic CLI loading, after the caller validates its API and exact model IDs.</summary>
public static class LocalModelSetup
{
    private static readonly SemaphoreSlim SetupGate=new(1,1);
    private static readonly HttpClient InventoryHttp=new(){Timeout=Timeout.InfiniteTimeSpan};
    private static readonly Lazy<ModelLeaseManager> Leases=new(()=>new(new CliModelControl(),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Fronglet","model-leases")));
    public static IReadOnlyList<string> OwnedModelIds=>Leases.IsValueCreated?Leases.Value.OwnedModelIds:[];
    public static IReadOnlyList<string> RecoveryWarnings=>Leases.IsValueCreated?Leases.Value.RecoveryWarnings:[];
    public static bool HasPendingCleanup=>Leases.IsValueCreated&&Leases.Value.HasPendingCleanup;
    internal static RuntimeModelBinding BindingFor(ModelProfile p)=>UsesManagedEndpoint(p.Endpoint)&&Leases.IsValueCreated?Leases.Value.BindingFor(p):new(p.Endpoint,p.ApiModelId,p.ApiModelId,false);
    internal static bool UsesManagedEndpoint(string endpoint)=>string.Equals(endpoint.TrimEnd('/'),"http://127.0.0.1:1244/v1",StringComparison.Ordinal);

    /// <summary>Leaves already loaded models and every other endpoint unchanged. Managed loads require verifiable native inventory.</summary>
    public static async Task<IReadOnlyList<string>> EnsureLoadedAsync(ModelProfile[] profiles,CancellationToken cancellationToken,IProgress<ModelLoadProgress>? progress=null)
        =>await EnsureCoreAsync(profiles,cancellationToken,progress,false);
    internal static Task<IReadOnlyList<string>> EnsureIsolatedLoadedAsync(ModelProfile[] profiles,CancellationToken token)=>EnsureCoreAsync(profiles,token,null,true);
    private static async Task<IReadOnlyList<string>> EnsureCoreAsync(ModelProfile[] profiles,CancellationToken cancellationToken,IProgress<ModelLoadProgress>? progress,bool isolated)
    {
        cancellationToken.ThrowIfCancellationRequested();
        foreach(var profile in profiles)profile.Validate();
        var local=profiles.Where(p=>UsesManagedEndpoint(p.Endpoint)).ToArray();
        if(local.Length==0){progress?.Report(new("Server","","The configured API server controls model loading."));return Array.Empty<string>();}
        await SetupGate.WaitAsync(cancellationToken);
        try{return await Leases.Value.EnsureLoadedAsync(local,cancellationToken,progress,isolated);}finally{SetupGate.Release();}
    }
    /// <summary>Call after cognition stops. Only instances created by this game process are released; pre-existing user models are preserved.</summary>
    public static async Task<IReadOnlyList<string>> ReleaseOwnedAsync(CancellationToken cancellationToken=default)
    {await SetupGate.WaitAsync(cancellationToken);try{return Leases.IsValueCreated?await Leases.Value.ReleaseOwnedAsync(cancellationToken):Array.Empty<string>();}finally{SetupGate.Release();}}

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
    internal static IReadOnlyList<ModelInstanceEvidence> ParseInventory(string json)
    {
        using var document=JsonDocument.Parse(json);var result=new List<ModelInstanceEvidence>();
        foreach(var model in document.RootElement.GetProperty("models").EnumerateArray())
        {
            if(!model.TryGetProperty("loaded_instances",out var instances))continue;
            foreach(var instance in instances.EnumerateArray())
            {
                string key=model.GetProperty("key").GetString()??throw new InvalidDataException("Missing model resource key.");
                string id=instance.GetProperty("id").GetString()??throw new InvalidDataException("Missing loaded instance ID.");
                if(string.IsNullOrWhiteSpace(id)||string.IsNullOrWhiteSpace(key)||result.Any(i=>i.InstanceId==id))throw new InvalidDataException("Ambiguous loaded inventory.");
                int? Field(string name)=>instance.TryGetProperty("config",out var config)&&config.ValueKind==JsonValueKind.Object&&config.TryGetProperty(name,out var value)&&value.ValueKind==JsonValueKind.Number&&value.TryGetInt32(out int n)?n:null;
                result.Add(new(id,key,Field("context_length"),Field("parallel")));
            }
        }
        return result;
    }
    internal static async Task<IReadOnlyList<ModelInstanceEvidence>> ReadInventoryAsync(string endpoint,HttpClient http,CancellationToken token)
    {
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);deadline.CancelAfter(TimeSpan.FromSeconds(5));
        var uri=new UriBuilder(endpoint){Path="/api/v1/models",Query="",Fragment=""}.Uri;
        using var response=await http.GetAsync(uri,deadline.Token);response.EnsureSuccessStatusCode();
        return ParseInventory(await response.Content.ReadAsStringAsync(deadline.Token));
    }
    internal static async Task<ModelInstanceEvidence> VerifyBindingAsync(RuntimeModelBinding binding,HttpClient http,CancellationToken token)
    {
        try
        {
            var inventory=await ReadInventoryAsync(binding.Endpoint,http,token);
            return inventory.SingleOrDefault(i=>i.InstanceId==binding.InstanceId&&i.ModelKey==binding.ModelKey)??throw new ModelResponseException("MissingInstance","admission","Bound model instance is missing or has a different resource identity; no request dispatched.");
        }
        catch(Exception e)when(e is HttpRequestException or JsonException or KeyNotFoundException or InvalidDataException or InvalidOperationException or OperationCanceledException)
        {token.ThrowIfCancellationRequested();throw new ModelResponseException("MissingInstance","admission","Native instance inventory could not verify the binding; no request dispatched.");}
    }
    private sealed class CliModelControl : IModelControl
    {
        private string Cli=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".lmstudio","bin","lms.exe");
        public async Task<IReadOnlyList<ModelInstanceEvidence>> InventoryAsync(CancellationToken token)
        {
            var native=await ReadInventoryAsync("http://127.0.0.1:1244/v1",InventoryHttp,token);
            if(OperatingSystem.IsWindows()&&File.Exists(Cli))
            {
                var cli=ParseLoadedIdentifiers(await RunCliAsync(Cli,["ps","--json"],TimeSpan.FromSeconds(10),token));
                // CLI may list non-text models too; every native LLM instance must be visible to the CLI.
                if(!native.All(i=>cli.Contains(i.InstanceId)))throw new InvalidDataException("CLI and native inventory differ; refusing to establish ownership.");
            }
            return native;
        }
        public async Task LoadAsync(ModelProfile profile,string identifier,CancellationToken token,IProgress<string>? output=null)
        {
            if(!OperatingSystem.IsWindows()||!File.Exists(Cli))throw new InvalidOperationException("Managed model is not loaded and the supported Windows CLI is unavailable. Load the exact model explicitly first.");
            using(var deadline=CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                deadline.CancelAfter(TimeSpan.FromSeconds(5));using var response=await InventoryHttp.GetAsync("http://127.0.0.1:1244/api/v1/models",deadline.Token);response.EnsureSuccessStatusCode();
                using var document=JsonDocument.Parse(await response.Content.ReadAsStringAsync(deadline.Token));
                if(!document.RootElement.GetProperty("models").EnumerateArray().Any(m=>m.TryGetProperty("key",out var k)&&k.GetString()==profile.ApiModelId))throw new InvalidOperationException("The exact downloadable model resource key is not reported by native inventory.");
            }
            await RunCliAsync(Cli,["load",profile.ApiModelId,"--identifier",identifier,"--context-length",profile.ContextLength.ToString(CultureInfo.InvariantCulture),"--parallel",profile.RequestedBackendParallel.ToString(CultureInfo.InvariantCulture),"--ttl","600","--yes"],TimeSpan.FromMinutes(3),token,output);
        }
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
