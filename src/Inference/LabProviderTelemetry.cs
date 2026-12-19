namespace Fronglet.Inference;

public sealed record RuntimeBindingObservation(string RegistryId,string ResourceKey,string InstanceId,string Ownership,int? ContextLength,int? BackendSlots,string Transport);
public sealed partial class LocalInferenceProvider
{
    private readonly Func<string,bool> _owns;
    public bool RequireFullAllowance {get;init;}
    private readonly object _labHttpLock=new();
    private readonly Dictionary<string,int> _labHttpActive=[],_labHttpPeak=[];
    private int _labPeak;
    private void BeginLabHttp(string profile)
    {lock(_labHttpLock){int n=_labHttpActive[profile]=_labHttpActive.GetValueOrDefault(profile)+1;_labHttpPeak[profile]=Math.Max(_labHttpPeak.GetValueOrDefault(profile),n);_labPeak=Math.Max(_labPeak,_labHttpActive.Values.Sum());}}
    private void EndLabHttp(string profile){lock(_labHttpLock)_labHttpActive[profile]--;}
    public int PeakClientHttp{get{lock(_labHttpLock)return _labPeak;}}
    public int PeakClientHttpFor(string profile){lock(_labHttpLock)return _labHttpPeak.GetValueOrDefault(profile);}
    public RuntimeBindingObservation[] ObserveBindings()=>_profiles.Values.OrderBy(p=>p.RegistryId).Select(p=>
    {
        var b=_bindings[p.RegistryId];var direct=CurrentDirect(p);
        if(direct!=null&&!Ready(direct,p))return new RuntimeBindingObservation(p.RegistryId,b.ModelKey,b.InstanceId,"direct / not ready",null,null,ModelRequestPolicy.ResponseModeFor(p));
        return new RuntimeBindingObservation(p.RegistryId,b.ModelKey,b.InstanceId,direct!=null?direct.Mode:b.Managed?(_owns(b.InstanceId)?"owned":"borrowed"):"server-managed / unverified ownership",_loadedContexts.TryGetValue(p.RegistryId,out int c)?c:null,_loadedParallel.TryGetValue(p.RegistryId,out int n)?n:null,ModelRequestPolicy.ResponseModeFor(p));
    }).ToArray();
}
