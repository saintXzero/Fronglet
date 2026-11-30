using System.Security.Cryptography;
using System.Text.Json;
using Fronglet.Simulation;

namespace Fronglet.Inference;

// No runtime alias, lease, credential or report is authoritative here. Profiles are
// copied on every read/apply; setup IDs are not references from saved worlds.
public sealed record NamedModelSetup(Guid Id,string Name,int Revision,ModelProfile[] Profiles,CognitionTuning Minds,
    float DecisionIntervalSeconds=3,int MaxConversationParticipants=5)
{
    public static NamedModelSetup From(string name,ModelProfile[] profiles,WorldSettings settings)=>
        new NamedModelSetup(Guid.NewGuid(),name,0,profiles,settings.Minds,settings.DecisionIntervalSeconds,settings.MaxConversationParticipants).Validated();
    public NamedModelSetup Validated()
    {
        if(Id==Guid.Empty||Revision<0||Name==null||Name.Trim().Length is <1 or >64||Name.Any(char.IsControl)||Profiles==null||Profiles.Any(p=>p==null||p.ApiModelId==null||p.Endpoint==null||p.DisplayName==null)||Minds==null||!float.IsFinite(DecisionIntervalSeconds)||DecisionIntervalSeconds<1||DecisionIntervalSeconds>300||MaxConversationParticipants is <2 or >16)
            throw new InvalidDataException("Invalid named model setup.");
        Minds.Validate();
        return this with{Name=Name.Trim(),Profiles=ModelConfigurationStore.NormalizeAndValidate(Profiles),Minds=Minds with{}};
    }
    public WorldSettings CopyInto(WorldSettings target)
    {
        var setup=Validated();var result=target with{Minds=setup.Minds,DecisionIntervalSeconds=setup.DecisionIntervalSeconds,MaxConversationParticipants=setup.MaxConversationParticipants,GroundPopulationCap=setup.Profiles[0].MaxFrongs,SunPopulationCap=setup.Profiles[1].MaxFrongs};result.Validate();return result;
    }
}

public sealed class NamedSetupStore
{
    private sealed record Library(int Version,NamedModelSetup[] Setups);
    private sealed record ExportDocument(int Version,NamedModelSetup Setup);
    private static readonly JsonSerializerOptions Json=new(){PropertyNameCaseInsensitive=true,WriteIndented=true,PropertyNamingPolicy=JsonNamingPolicy.CamelCase};
    private readonly string _directory,_path;
    public NamedSetupStore(string directory){_directory=Path.GetFullPath(directory);_path=Path.Combine(_directory,"model-setups.json");}
    private FileStream Lock(){Directory.CreateDirectory(_directory);return new FileStream(_path+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
    private static T Read<T>(string path) where T:class
    {
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);if(stream.Length>8*1024*1024)throw new InvalidDataException("Setup file too large.");
        return JsonSerializer.Deserialize<T>(stream,Json)??throw new InvalidDataException("Empty setup document.");
    }
    private NamedModelSetup[] ReadUnlocked()
    {
        if(!File.Exists(_path))return [];
        var doc=Read<Library>(_path);if(doc.Version!=1||doc.Setups==null||doc.Setups.Length>100||doc.Setups.Any(s=>s==null))throw new InvalidDataException("Unsupported or invalid setup library.");
        var rows=doc.Setups.Select(s=>s.Validated()).ToArray();if(rows.Select(s=>s.Id).Distinct().Count()!=rows.Length||rows.Select(s=>s.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=rows.Length)throw new InvalidDataException("Duplicate setup identity or name.");return rows;
    }
    public NamedModelSetup[] List(){using var gate=Lock();return ReadUnlocked().OrderBy(s=>s.Name,StringComparer.OrdinalIgnoreCase).ToArray();}
    // Atomic replacement under exclusive file handle; a stale editor cannot overwrite
    // a newer revision. A competing writer gets an explicit retryable IOException.
    public NamedModelSetup Save(NamedModelSetup draft)
    {
        draft=draft.Validated();using var gate=Lock();var rows=ReadUnlocked().ToList();var existing=rows.SingleOrDefault(s=>s.Id==draft.Id);
        if(existing==null?draft.Revision!=0:existing.Revision!=draft.Revision)throw new IOException("Setup changed or was deleted. Reload before saving.");
        if(rows.Any(s=>s.Id!=draft.Id&&string.Equals(s.Name,draft.Name,StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException("Setup name already exists.");
        if(existing!=null)rows.Remove(existing);if(rows.Count>=100)throw new InvalidDataException("Setup library limit reached.");
        var saved=draft with{Revision=checked(draft.Revision+1)};rows.Add(saved);WriteAtomic(_path,new Library(1,rows.ToArray()),true);return saved.Validated();
    }
    public NamedModelSetup Duplicate(NamedModelSetup source,string name)=>Save(source.Validated() with{Id=Guid.NewGuid(),Name=name,Revision=0});
    public void Delete(Guid id,int revision)
    {
        using var gate=Lock();var rows=ReadUnlocked();var current=rows.SingleOrDefault(s=>s.Id==id);if(current==null||current.Revision!=revision)throw new IOException("Setup changed or was deleted. Reload before deleting.");
        WriteAtomic(_path,new Library(1,rows.Where(s=>s.Id!=id).ToArray()),true);
    }
    public static void Export(string path,NamedModelSetup setup)=>WriteAtomic(Path.GetFullPath(path),new ExportDocument(1,setup.Validated()),false);
    public NamedModelSetup Import(string path,string name)
    {
        var doc=Read<ExportDocument>(path);if(doc.Version!=1||doc.Setup==null)throw new InvalidDataException("Unsupported setup export version.");
        return Duplicate(doc.Setup,name);
    }
    internal static void WriteAtomic<T>(string path,T data,bool overwrite)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,4096,FileOptions.WriteThrough)){JsonSerializer.Serialize(file,data,Json);file.Flush(true);}File.Move(temp,path,overwrite);}
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
    public static NamedModelSetup ReadExport(string path){var doc=Read<ExportDocument>(path);if(doc.Version!=1||doc.Setup==null)throw new InvalidDataException("Unsupported setup export version.");return doc.Setup.Validated();}
}

public static class SetupFingerprint
{
    // Hash guidance rather than publishing it. Runtime aliases are not stable identity.
    public static string Compute(ModelProfile[] profiles,CognitionTuning? minds=null,object? workload=null,IReadOnlyList<BackendModelObservation>? observed=null,PcObservation? pc=null,string? runtimeIdentity=null)
    {
        var canonical=new{version=2,profiles=ModelConfigurationStore.NormalizeAndValidate(profiles),minds,workload,
            observed=observed?.OrderBy(x=>x.RegistryId).Select(x=>new{x.RegistryId,x.ApiModelId,x.Endpoint,x.ContextLength,x.ParallelPredictions,x.KvCacheOnGpu}).ToArray(),
            hardware=pc==null?null:new{pc.Cpu,pc.LogicalProcessors,pc.PhysicalRamMiB,pc.Environment},runtimeIdentity};
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(canonical))).ToLowerInvariant();
    }
}

// Shared across the native world and new CLI/native capacity runner. No claim
// about unrelated host clients or historical CLI tools that do not use this lock.
public static class BackendWorkloadLock
{
    public static FileStream Acquire()
    {
        return AcquireAt(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Fronglet"));
    }
    internal static FileStream AcquireAt(string directory)
    {
        Directory.CreateDirectory(directory);
        try{return new FileStream(Path.Combine(directory,"backend-workload.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
        catch(IOException error){throw new IOException("Another Fronglet world or capacity laboratory holds the backend workload lock. Close and drain it first.",error);}
    }
}
