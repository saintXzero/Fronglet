using System.Net.Http;
using System.Text;
using Fronglet.Inference.Backends;

namespace Fronglet.Inference;

public sealed partial class LocalInferenceProvider
{
    private readonly LlamaCppFleet? _directFleet;
    private static bool Ready(LlamaCppReceipt? r,ModelProfile p)=>r is {Phase:"ready",Mode:"owned" or "borrowed"}&&
        r.ModelId==p.ApiModelId&&r.Context==p.ContextLength&&r.Slots==p.RequestedBackendParallel;
    private LlamaCppReceipt? CurrentDirect(ModelProfile p)=>_directFleet?.Receipts.FirstOrDefault(r=>r.Port==new Uri(p.Endpoint).Port);
    private void CheckDirectBeforeAttempt(ModelProfile p,string stage)
    {
        if(_directFleet!=null&&!Ready(CurrentDirect(p),p))
            throw new ModelResponseException("BindingUnavailable",stage,"The direct fleet is no longer ready. Finish cleanup and explicitly retry the selected setup.");
    }


    /// <summary>Use the exact active fleet's gateway, not an ordinary network client or machine-wide legacy registry.
    /// Slots and context here were observed during startup; neither implies measured prediction concurrency.</summary>
    public LocalInferenceProvider(LlamaCppFleet fleet):this(fleet,null){}
    internal LocalInferenceProvider(LlamaCppFleet fleet,Dictionary<string,ModelAdmissionCooldown>? cooldowns):
        this(fleet,fleet.RuntimeProfiles,cooldowns){}
    /// <summary>A bounded measurement may lower only client concurrency, never change the workload by changing settings.</summary>
    internal LocalInferenceProvider(LlamaCppFleet fleet,ModelProfile[] policy,Dictionary<string,ModelAdmissionCooldown>? cooldowns):
        this(DirectPolicy(fleet.RuntimeProfiles,policy),fleet.Client,p=>new(p.Endpoint,p.ApiModelId,p.ApiModelId,false),cooldowns,_=>false)
    {
        _directFleet=fleet;var receipts=fleet.Receipts.ToDictionary(r=>r.Port);
        foreach(var p in _profiles.Values)
        {
            if(!receipts.TryGetValue(new Uri(p.Endpoint).Port,out var r)||!Ready(r,p))
                throw new InvalidOperationException("Direct provider requires this fleet's ready, exact profile binding.");
            _loadedContexts[p.RegistryId]=r.Context!.Value;_loadedParallel[p.RegistryId]=r.Slots!.Value;
        }
    }

    internal static ModelProfile[] DirectPolicy(ModelProfile[] runtime,ModelProfile[] policy)
    {
        if(policy.Length!=runtime.Length||policy.Select(p=>p.RegistryId).Distinct(StringComparer.Ordinal).Count()!=runtime.Length)
            throw new InvalidDataException("A direct trial requires the fleet's complete profile set.");
        return runtime.Select(current=>
        {
            var candidate=policy.SingleOrDefault(p=>p.RegistryId==current.RegistryId);
            if(candidate==null||candidate.ConcurrencyLimit<1||candidate.ConcurrencyLimit>current.ConcurrencyLimit||
                (candidate.BackendParallelPredictions is int requested&&requested!=current.RequestedBackendParallel)||
                (candidate with{ConcurrencyLimit=current.ConcurrencyLimit,BackendParallelPredictions=current.BackendParallelPredictions})!=current)
                throw new InvalidDataException("A direct trial may only lower the selected fleet's client concurrency.");
            return current with{ConcurrencyLimit=candidate.ConcurrencyLimit,BackendParallelPredictions=current.RequestedBackendParallel};
        }).ToArray();
    }

    // Same cap as the direct gateway, now also enforced on unknown-length HTTP streams
    // and on the compatibility route; never buffer an unbounded or stalled error body.
    internal const int CompletionPayloadLimit=2*1024*1024;
    private static async Task<string> ReadCompletionPayloadAsync(HttpContent content,string stage,CancellationToken token)
    {
        if(content.Headers.ContentLength>CompletionPayloadLimit)throw Oversize();
        using var source=await content.ReadAsStreamAsync(token);
        using var copy=new MemoryStream();var buffer=new byte[8192];
        while(true)
        {
            int read=await source.ReadAsync(buffer,token);
            if(read==0)break;
            if(copy.Length+read>CompletionPayloadLimit)throw Oversize();
            copy.Write(buffer,0,read);
        }
        // OpenAI-compatible JSON is UTF-8. Ignore an optional UTF-8 BOM.
        var data=copy.GetBuffer();int length=checked((int)copy.Length);
        int start=length>=3&&data[0]==0xef&&data[1]==0xbb&&data[2]==0xbf?3:0;
        return Encoding.UTF8.GetString(data,start,length-start);
        ModelResponseException Oversize()=>new("ResponseTooLarge",stage,"Completion envelope exceeds the 2 MiB limit. No repair generation was dispatched.");
    }
}
