using System.Text.Json;

namespace Fronglet.Inference;

// Native inventory evidence: a model resource key and exact loaded instance, not a process name.
internal sealed record ModelInstanceEvidence(string InstanceId,string ModelKey,int? ContextLength,int? ParallelPredictions);
internal interface IModelControl
{
    Task<IReadOnlyList<ModelInstanceEvidence>> InventoryAsync(CancellationToken token);
    Task LoadAsync(ModelProfile profile,string identifier,CancellationToken token,IProgress<string>? output=null);
    Task UnloadAsync(string identifier,CancellationToken token);
}
internal sealed record RuntimeModelBinding(string Endpoint,string ModelKey,string InstanceId,bool Managed)
{
    public string ResourceKey=>new Uri(Endpoint.TrimEnd('/')).AbsoluteUri.TrimEnd('/')+"\n"+InstanceId;
}
internal sealed record ModelLeaseEntry(string SessionId,string Endpoint,string ModelKey,string InstanceId,int RequestedContext,int RequestedParallel,DateTimeOffset CreatedUtc,string State,ModelInstanceEvidence? Evidence=null);

/// <summary>Per-session atomic intent/receipt ledger. Native API has no documented stable instance incarnation or host ID.
/// Recovered ledgers are reported but never authorize a cross-session unload.</summary>
internal sealed class ModelLeaseManager : IDisposable
{
    private readonly IModelControl _control;
    private readonly string _directory,_session=Guid.NewGuid().ToString("N");
    private readonly object _sync=new();
    private readonly List<ModelLeaseEntry> _entries=[];
    private readonly Dictionary<string,RuntimeModelBinding> _bindings=new(StringComparer.Ordinal);
    private readonly List<string> _recoveryWarnings=[];
    private readonly HashSet<string> _priorPresentKeys=new(StringComparer.Ordinal);
    private readonly FileStream _sessionLock;
    private string Ledger=>Path.Combine(_directory,_session+".json");
    public ModelLeaseManager(IModelControl control,string directory)
    {
        _control=control;_directory=directory;Directory.CreateDirectory(directory);
        _sessionLock=new FileStream(Path.Combine(directory,_session+".lock"),FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None);
    }
    public IReadOnlyList<string> OwnedModelIds {get{lock(_sync)return _entries.Where(e=>e.State=="owned").Select(e=>e.InstanceId).ToArray();}}
    public bool HasPendingCleanup {get{lock(_sync)return _entries.Count!=0;}}
    public IReadOnlyList<string> RecoveryWarnings {get{lock(_sync)return _recoveryWarnings.ToArray();}}
    private static string Key(ModelProfile p)=>new Uri(p.Endpoint.TrimEnd('/')).AbsoluteUri.TrimEnd('/')+"\n"+p.ApiModelId;
    public RuntimeModelBinding BindingFor(ModelProfile p)
    {lock(_sync)return _bindings.GetValueOrDefault(Key(p),new(p.Endpoint,p.ApiModelId,p.ApiModelId,false));}
    private void Persist()
    {
        string temp=Ledger+".tmp";
        try
        {
            using(var file=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None,4096,FileOptions.WriteThrough))
            {JsonSerializer.Serialize(file,_entries);file.Flush(true);}
            File.Move(temp,Ledger,true);
        }
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
    private void Add(ModelLeaseEntry entry){lock(_sync){_entries.Add(entry);Persist();}}
    private void Replace(ModelLeaseEntry entry){lock(_sync){int index=_entries.FindIndex(e=>e.InstanceId==entry.InstanceId);_entries[index]=entry;Persist();}}
    private void Remove(ModelLeaseEntry entry){lock(_sync){_entries.RemoveAll(e=>e.InstanceId==entry.InstanceId);Persist();}}
    private void ReconcileOtherSessions(IReadOnlyList<ModelInstanceEvidence> inventory)
    {
        lock(_sync)
        {
            _recoveryWarnings.Clear();_priorPresentKeys.Clear();
            foreach(string path in Directory.EnumerateFiles(_directory,"*.json").Where(p=>p!=Ledger))
            {
                try
                {
                    // A live game's lock is exclusive. Never inspect or act on its current ownership.
                    using var ownerLock=new FileStream(Path.ChangeExtension(path,".lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
                    var entries=JsonSerializer.Deserialize<ModelLeaseEntry[]>(File.ReadAllText(path))??[];
                    foreach(var entry in entries)
                    {
                        bool present=inventory.Any(i=>i.InstanceId==entry.InstanceId);
                        if(present)_priorPresentKeys.Add(new Uri(entry.Endpoint.TrimEnd('/')).AbsoluteUri.TrimEnd('/')+"\n"+entry.ModelKey);
                        if(_recoveryWarnings.Count<64)_recoveryWarnings.Add($"Prior session {entry.SessionId}: {entry.InstanceId} ({entry.State}, {(present?"present":"not reported")}); host incarnation unverified, preserved for owner review.");
                    }
                }
                catch(IOException){} // active session or inaccessible ledger: no authority to unload
                catch(Exception e)when(e is JsonException or UriFormatException or ArgumentNullException){if(_recoveryWarnings.Count<64)_recoveryWarnings.Add("Unreadable prior-session lease ledger; no instances claimed.");}
                catch(UnauthorizedAccessException){if(_recoveryWarnings.Count<64)_recoveryWarnings.Add("Inaccessible prior-session ledger; no instances claimed.");}
            }
        }
    }
    public async Task<IReadOnlyList<string>> EnsureLoadedAsync(IEnumerable<ModelProfile> profiles,CancellationToken token,IProgress<ModelLoadProgress>? progress=null,bool isolated=false)
    {
        progress?.Report(new("Inspecting","","Reading loaded model instances…"));
        var inventory=await _control.InventoryAsync(token);ReconcileOtherSessions(inventory);
        foreach(string warning in RecoveryWarnings)progress?.Report(new("Ownership review","",warning));
        var added=new List<string>();
        foreach(var group in profiles.GroupBy(Key))
        {
            token.ThrowIfCancellationRequested();var profile=group.First();
            // Same underlying choice is shared, with conservative minimum client admission elsewhere.
            // Conflicting explicit load configuration is rejected for a new owned instance, not silently chosen.
            RuntimeModelBinding current=BindingFor(profile);
            if(current.Managed)
            {
                var existing=inventory.SingleOrDefault(i=>i.InstanceId==current.InstanceId);
                if(existing!=null&&existing.ModelKey==current.ModelKey){progress?.Report(new("Ready",profile.ApiModelId,"Existing game binding verified"));continue;}
                throw new InvalidOperationException("Managed model binding is no longer verifiable; release/retry startup explicitly.");
            }
            var borrowed=inventory.SingleOrDefault(i=>i.InstanceId==profile.ApiModelId);
            if(borrowed==null&&!isolated)
            {
                var matching=inventory.Where(i=>i.ModelKey==profile.ApiModelId&&!i.InstanceId.StartsWith("fronglet-owned-",StringComparison.Ordinal)).ToArray();
                if(matching.Length>1)throw new InvalidOperationException("Several borrowed aliases match the exact model resource. Select the intended existing API identifier explicitly.");
                borrowed=matching.SingleOrDefault();
            }
            if(borrowed!=null&&!isolated)
            {
                // The owner selected this exact existing transport ID. A game-managed alias is not a permanent resource choice.
                if(profile.ApiModelId.StartsWith("fronglet-owned-",StringComparison.Ordinal))throw new InvalidOperationException("Select the underlying downloaded model, not another game's temporary instance alias.");
                lock(_sync)_bindings[Key(profile)]=new(profile.Endpoint,borrowed.ModelKey,borrowed.InstanceId,true);
                progress?.Report(new("Ready",profile.ApiModelId,"Already loaded · preserving existing instance"));continue;
            }
            lock(_sync)if(_priorPresentKeys.Contains(Key(profile))||_entries.Any(e=>e.Endpoint==profile.Endpoint&&e.ModelKey==profile.ApiModelId))throw new InvalidOperationException("Unresolved earlier load for this resource. Review the local lease ledger before creating another instance.");
            if(group.Any(p=>p.ContextLength!=profile.ContextLength||p.RequestedBackendParallel!=profile.RequestedBackendParallel))throw new InvalidOperationException("Profiles sharing one new model must agree on backend context and prediction slots.");
            if(profile.ApiModelId.StartsWith("fronglet-owned-",StringComparison.Ordinal))throw new InvalidOperationException("Temporary model aliases are not downloadable model choices.");
            string alias="fronglet-owned-"+Guid.NewGuid().ToString("N");
            if(inventory.Any(i=>i.InstanceId==alias))throw new InvalidOperationException("Generated instance alias already exists.");
            var intent=new ModelLeaseEntry(_session,profile.Endpoint,profile.ApiModelId,alias,profile.ContextLength,profile.RequestedBackendParallel,DateTimeOffset.UtcNow,"intent");
            lock(_sync)if(_entries.Count>=64)throw new InvalidOperationException("Too many unresolved model loads. Review the local lease ledger before retrying.");
            Add(intent); // Must be durable before starting CLI work.
            progress?.Report(new("Loading",profile.ApiModelId,"Starting isolated model loader…"));
            var output=progress==null?null:new InlineProgress<string>(line=>progress.Report(ModelLoadProgress.FromOutput(profile.ApiModelId,line)));
            await _control.LoadAsync(profile,alias,token,output);
            inventory=await _control.InventoryAsync(token);
            var evidence=inventory.SingleOrDefault(i=>i.InstanceId==alias);
            if(evidence==null||evidence.ModelKey!=profile.ApiModelId)throw new InvalidOperationException("Exact new instance/resource could not be verified; unresolved load preserved.");
            Replace(intent with{State="owned",Evidence=evidence});
            // The host rounds context allocations up (for example 16000 -> 16128).
            // The observed capacity remains authoritative; never accept less than requested
            // or silently change backend parallelism. Keep the saved requested profile intact.
            if(evidence.ContextLength is {} actualContext&&actualContext<profile.ContextLength||evidence.ParallelPredictions is {} actualParallel&&actualParallel!=profile.RequestedBackendParallel)
                throw new InvalidOperationException($"Model load configuration differs: context {evidence.ContextLength?.ToString()??"unknown"}/{profile.ContextLength} requested, prediction slots {evidence.ParallelPredictions?.ToString()??"unknown"}/{profile.RequestedBackendParallel} requested. A smaller context or different slot count requires review. Verified receipt retained for cleanup.");
            lock(_sync)_bindings[Key(profile)]=new(profile.Endpoint,profile.ApiModelId,alias,true);
            added.Add(alias);progress?.Report(new("Ready",profile.ApiModelId,$"Isolated instance verified · context {evidence.ContextLength?.ToString()??"unknown"}, backend slots {evidence.ParallelPredictions?.ToString()??"unknown"}"));
        }
        return added;
    }
    public async Task<IReadOnlyList<string>> ReleaseOwnedAsync(CancellationToken token)
    {
        ModelLeaseEntry[] entries;lock(_sync){_bindings.Clear();entries=_entries.ToArray();}
        var released=new List<string>();var failures=new List<string>();
        foreach(var entry in entries)
        {
            token.ThrowIfCancellationRequested();
            if(entry.State!="owned"||entry.Evidence==null){failures.Add(entry.InstanceId+": unresolved load/ownership; preserved");continue;}
            try
            {
                var inventory=await _control.InventoryAsync(token);var actual=inventory.SingleOrDefault(i=>i.InstanceId==entry.InstanceId);
                if(actual==null){Remove(entry);continue;}
                if(actual!=entry.Evidence){Replace(entry with{State="ambiguous"});failures.Add(entry.InstanceId+": instance evidence changed; preserved");continue;}
                await _control.UnloadAsync(entry.InstanceId,token);
                inventory=await _control.InventoryAsync(token);
                if(inventory.Any(i=>i.InstanceId==entry.InstanceId))throw new IOException("Instance remains in inventory.");
                Remove(entry);released.Add(entry.InstanceId);
            }
            catch(Exception e)when(e is not OperationCanceledException){failures.Add(entry.InstanceId+": "+e.GetType().Name);}
        }
        if(failures.Count>0)throw new IOException("Model cleanup unresolved: "+string.Join("; ",failures));
        return released;
    }
    public void Dispose()=>_sessionLock.Dispose();
}
