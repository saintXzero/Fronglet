using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace Fronglet.Inference;

/// <summary>Optional Bionic CLI loading, after the caller validates its API and exact model IDs.</summary>
public static class LocalModelSetup
{
    private static readonly SemaphoreSlim SetupGate=new(1,1);
    internal static bool UsesManagedEndpoint(string endpoint)=>string.Equals(endpoint.TrimEnd('/'),"http://127.0.0.1:1244/v1",StringComparison.Ordinal);

    /// <summary>Leaves already loaded models and every other endpoint unchanged. A missing CLI permits server JIT loading.</summary>
    public static async Task<IReadOnlyList<string>> EnsureLoadedAsync(ModelProfile[] profiles,CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        foreach(var profile in profiles)profile.Validate();
        var local=profiles.Where(p=>UsesManagedEndpoint(p.Endpoint)).DistinctBy(p=>p.ApiModelId,StringComparer.Ordinal).ToArray();
        string cli=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".lmstudio","bin","lms.exe");
        if(local.Length==0 || !OperatingSystem.IsWindows() || !File.Exists(cli))return Array.Empty<string>();
        await SetupGate.WaitAsync(cancellationToken);
        try
        {
            var loaded=ParseLoadedIdentifiers(await RunCliAsync(cli,["ps","--json"],TimeSpan.FromSeconds(15),cancellationToken));
            var added=new List<string>();
            foreach(var profile in local)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if(loaded.Contains(profile.ApiModelId))continue;
                await RunCliAsync(cli,["load",profile.ApiModelId,"--identifier",profile.ApiModelId,"--context-length",profile.ContextLength.ToString(CultureInfo.InvariantCulture),"--parallel",profile.ConcurrencyLimit.ToString(CultureInfo.InvariantCulture),"--yes"],TimeSpan.FromMinutes(3),cancellationToken);
                loaded=ParseLoadedIdentifiers(await RunCliAsync(cli,["ps","--json"],TimeSpan.FromSeconds(15),cancellationToken));
                if(!loaded.Contains(profile.ApiModelId))throw new InvalidOperationException("Bionic did not report the requested loaded identifier: "+profile.ApiModelId);
                added.Add(profile.ApiModelId);
            }
            return added;
        }
        finally{SetupGate.Release();}
    }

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

    private static async Task<string> RunCliAsync(string cli,string[] arguments,TimeSpan maximumTime,CancellationToken cancellationToken)
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);timeout.CancelAfter(maximumTime);
        var start=new ProcessStartInfo(cli){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var argument in arguments)start.ArgumentList.Add(argument);
        using var process=new Process{StartInfo=start};
        if(!process.Start())throw new InvalidOperationException("Could not start the Bionic model loader.");
        try
        {
            var output=process.StandardOutput.ReadToEndAsync(timeout.Token);
            var errors=process.StandardError.ReadToEndAsync(timeout.Token);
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
}
