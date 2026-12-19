using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace Fronglet.Inference.Backends;

/// <summary>Trusted explicit local setup, never executable configuration read from a world save.</summary>
public sealed record LlamaCppLaunchSpec
{
    public string RegistryId { get; init; } = "";
    public string ApiModelId { get; init; } = ""; // pin the selected logical model across world/profile changes
    public string Mode { get; init; } = ""; // owned | borrowed; no probing for substitutes
    public string ServerPath { get; init; } = "";
    public string ServerSha256 { get; init; } = "";
    public string ModelPath { get; init; } = "";
    public string ModelSha256 { get; init; } = "";
    public string TemplateSha256 { get; init; } = "";
    public int Port { get; init; } // no arbitrary URLs
    public int ReadySeconds { get; init; } = 120;
    public int QueueSeconds { get; init; } = 10;
}
public sealed record LlamaCppReceipt(int Port,string Mode,string Phase,string ModelId,string ModelSha256,
    string TemplateSha256,string? Build,int? Slots,int? Context,int Active,long Dispatched,long QueueRejected,long CancelledAfterDispatch);
public sealed record LlamaCppRelease(int Port,string Mode,string Outcome,bool RemoteQuiescenceProven)
{
    // Additive: old positional constructors/deconstructors and outcome labels remain valid.
    public bool LocalRequestsDrained {get;init;}
    public bool OwnedExitConfirmed {get;init;}
    public bool HadUncertainDispatch {get;init;}
    public bool BorrowedReuseBlocked {get;init;}
}

/// <summary>Startup failed and some owned resources could not be retired. Keep this exact fleet and
/// its workload lease until a later ReleaseAsync succeeds. Never find or kill anything by PID/port.</summary>
public sealed class LlamaCppStartupCleanupException : AggregateException
{
    public LlamaCppFleet Fleet {get;}
    internal LlamaCppStartupCleanupException(LlamaCppFleet fleet,Exception startup,Exception cleanup)
        :base("Direct setup failed and rollback was incomplete. Retain the workload lease and retry original-handle cleanup.",startup,cleanup)=>Fleet=fleet;
}

/// <summary>One non-router daemon per unique explicitly selected weight; no PID adoption, downloads or save edits.</summary>
public sealed class LlamaCppFleet : IAsyncDisposable
{
    private readonly Dictionary<int,LlamaCppBinding> bindings = new();
    private readonly SemaphoreSlim releaseGate = new(1,1);
    private readonly ModelProfile[] profiles;
    public ModelProfile[] RuntimeProfiles => profiles.ToArray();
    public HttpClient Client { get; }
    public IReadOnlyList<LlamaCppReceipt> Receipts => bindings.Values.Select(b=>b.Receipt()).ToArray();

    private LlamaCppFleet(ModelProfile[] runtime)
    {
        profiles=runtime;
        Client=new HttpClient(new Gateway(bindings)){Timeout=Timeout.InfiniteTimeSpan,MaxResponseContentBufferSize=2*1024*1024};
    }
    public static async Task<LlamaCppFleet> OpenAsync(IReadOnlyList<ModelProfile> worldProfiles,LlamaCppLaunchSpec[] specs,CancellationToken token,IProgress<ModelLoadProgress>? progress=null)
    {
        var plans=Plan(worldProfiles,specs);
        // Freeze endpoint-dependent 'auto' behavior before changing the runtime endpoint. Never persist these clones.
        var fleet=new LlamaCppFleet(plans.Select(x=>x.P with {Endpoint=$"http://127.0.0.1:{x.S.Port}/v1",ResponseMode=ModelRequestPolicy.ResponseModeFor(x.P)}).ToArray());
        try
        {
            foreach(var group in plans.GroupBy(x=>x.S.Port))
            {
                token.ThrowIfCancellationRequested();
                var (profile,spec)=group.First();
                var binding=new LlamaCppBinding(profile,spec);
                fleet.bindings.Add(spec.Port,binding); // record before starting, including partial load
                await binding.OpenAsync(token,progress).ConfigureAwait(false);
                foreach(var member in group)binding.RequireCompatibleThinking(member.P);
            }
            // A cancellation from the last readiness observer must roll back, not publish a live fleet.
            token.ThrowIfCancellationRequested();
            return fleet;
        }
        catch(Exception startup)
        {
            try{await fleet.DisposeAsync().ConfigureAwait(false);}
            catch(Exception cleanup){throw new LlamaCppStartupCleanupException(fleet,startup,cleanup);}
            throw;
        }
    }
    public async Task<IReadOnlyList<LlamaCppRelease>> ReleaseAsync(CancellationToken token=default)
    {
        // Sealing is irreversible and precedes a cancellable wait. Even an interrupted caller
        // cannot leave this fleet dispatching while the host retries cleanup with the same handle.
        foreach(var b in bindings.Values)b.Seal();
        await releaseGate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            var outcomes=new List<LlamaCppRelease>(); var failures=new List<Exception>();
            foreach(var b in bindings.Values.Reverse())
                try{outcomes.Add(await b.ReleaseAsync(token).ConfigureAwait(false));}
                catch(Exception e){failures.Add(e);}
            if(failures.Count>0)throw new AggregateException("Direct cleanup incomplete; retry ReleaseAsync. Never adopt or kill by PID/name/port.",failures);
            return outcomes;
        }
        finally{releaseGate.Release();}
    }
    public async ValueTask DisposeAsync()
    {
        await ReleaseAsync(CancellationToken.None).ConfigureAwait(false);
        Client.Dispose();
    }
    internal static (ModelProfile P,LlamaCppLaunchSpec S)[] Plan(IReadOnlyList<ModelProfile> worldProfiles,LlamaCppLaunchSpec[] specs)
    {
        ArgumentNullException.ThrowIfNull(worldProfiles); ArgumentNullException.ThrowIfNull(specs);
        if(worldProfiles.Count!=2||specs.Length!=2)throw new InvalidDataException("Select exactly one explicit direct configuration for each Ground/Sun profile.");
        var plans=worldProfiles.Select(p=>{
            p.Validate();
            var spec=specs.SingleOrDefault(s=>s.RegistryId==p.RegistryId)??throw new InvalidDataException("No direct setup for "+p.RegistryId);
            ValidateSpec(p,spec);
            return (P:p,S:spec);
        }).ToArray();
        if(plans.Select(x=>x.P.RegistryId).Distinct().Count()!=2)throw new InvalidDataException("Repeated registry profile.");
        foreach(var peers in plans.GroupBy(x=>x.S.ModelSha256.ToUpperInvariant()))
            if(peers.Select(x=>x.S.Port).Distinct().Count()!=1)throw new InvalidDataException("Explicit identical weights must share one port; do not load a duplicate.");
        foreach(var g in plans.GroupBy(x=>x.S.Port))
        {
            var a=g.First();
            foreach(var b in g.Skip(1))
                if(a.S with {RegistryId=b.S.RegistryId}!=b.S || a.P.ApiModelId!=b.P.ApiModelId || a.P.ContextLength!=b.P.ContextLength || a.P.RequestedBackendParallel!=b.P.RequestedBackendParallel || a.P.RequestTimeoutSeconds!=b.P.RequestTimeoutSeconds)
                    throw new InvalidDataException("Conflicting shared binding. Use the same model identity, context, slots, timeout and launch settings.");
        }
        return plans;
    }
    internal static void ValidateSpec(ModelProfile p,LlamaCppLaunchSpec s)
    {
        static bool Digest(string x)=>x is {Length:64} && x.All(Uri.IsHexDigit);
        if(!string.Equals(s.ApiModelId,p.ApiModelId,StringComparison.Ordinal))
            throw new InvalidDataException("Direct setup does not match this world's selected model. Review the trusted mapping; no substitution was made.");
        if(s.Mode is not ("owned" or "borrowed")||s.Port is <1024 or >65535||s.Port==1244||s.ReadySeconds is <1 or >300||s.QueueSeconds is <1 or >120)
            throw new InvalidDataException("Invalid explicit mode, loopback port or bounded deadline.");
        if(!Path.IsPathFullyQualified(s.ModelPath)||!s.ModelPath.EndsWith(".gguf",StringComparison.OrdinalIgnoreCase)||!Digest(s.ModelSha256)||!Digest(s.TemplateSha256))
            throw new InvalidDataException("A local single-file GGUF and explicit model/template SHA-256 values are required.");
        if(System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(s.ModelPath),@"-\d{5}-of-\d{5}\.gguf$",System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            throw new InvalidDataException("Multi-shard GGUF sets are not supported by this one-hash candidate.");
        if(s.Mode=="owned"&&(!Path.IsPathFullyQualified(s.ServerPath)||!Digest(s.ServerSha256)||
            !Path.GetFileNameWithoutExtension(s.ServerPath).Equals("llama-server",StringComparison.OrdinalIgnoreCase)||
            !String.Equals(Path.GetExtension(s.ServerPath),OperatingSystem.IsWindows()?".exe":"",StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Select an installed llama-server executable by absolute path and verified SHA-256.");
        if(p.ConcurrencyLimit>p.RequestedBackendParallel)throw new InvalidDataException("Direct candidate needs client concurrency <= verified slots. Review explicitly, never rewrite the saved profile.");
        if(p.ApiModelId.Length>200||p.ApiModelId.Any(c=>char.IsControl(c)||c==','))throw new InvalidDataException("Invalid direct model alias.");
    }
    private sealed class Gateway(Dictionary<int,LlamaCppBinding> map) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken ct)
        {
            var uri=req.RequestUri;
            if(uri is null||uri.Scheme!="http"||uri.Host!="127.0.0.1"||uri.UserInfo!=""||uri.Query!=""||uri.Fragment!=""||!map.TryGetValue(uri.Port,out var binding))
                throw new InvalidOperationException("Request is outside this direct fleet.");
            return binding.SendAsync(req,ct);
        }
    }
}
