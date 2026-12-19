using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fronglet.Inference.Backends;

/// <summary>User-selected, machine-only bindings; construction and listing never start servers. File data never enters a world.</summary>
public sealed class DirectBackendSetupStore
{
    const int MaxBytes=192*1024,MaxSetups=8;
    const string FileName="direct-setups-v1.json";
    readonly string root;
    static readonly JsonSerializerOptions Options=new(){UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,AllowDuplicateProperties=false,MaxDepth=12,WriteIndented=true};
    sealed record Entry(string Name,DirectSetupRow[] Rows);
    // Every released v1 writer emitted all three fields, including an explicit Active:null
    // for Use Bionic. Do not mistake a truncated document for an owner choice.
    sealed record FileState([property:JsonRequired]int Version,[property:JsonRequired]string? Active,[property:JsonRequired]Entry[] Setups);
    public DirectBackendSetupStore(string absoluteDirectory)
    {
        if(!Path.IsPathFullyQualified(absoluteDirectory))throw new ArgumentException("Expected a machine-local setup directory.");
        root=Path.GetFullPath(absoluteDirectory);
    }
    static void Name(string name)
    {
        if(string.IsNullOrWhiteSpace(name)||name!=name.Trim()||name.Length>50||name.Any(c=>char.IsControl(c)))
            throw new InvalidDataException("Choose a setup name of 1–50 visible characters.");
    }
    FileState Read()
    {
        FileState state;
        try
        {
            using var f=File.Open(Path.Combine(root,FileName),FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
            if(f.Length is <2 or >MaxBytes)throw new InvalidDataException("Machine setup file size is invalid.");
            state=JsonSerializer.Deserialize<FileState>(f,Options)??throw new InvalidDataException("Machine setup file is empty.");
        }
        catch(FileNotFoundException){return new(0,null,[]);}
        catch(DirectoryNotFoundException){return new(0,null,[]);}
        catch(JsonException e){throw new InvalidDataException("Machine setup file is malformed; no automatic fallback was selected.",e);}
        if(state.Version!=1||state.Setups==null||state.Setups.Length>MaxSetups||state.Setups.Any(e=>e==null||e.Rows==null||e.Rows.Length!=2))
            throw new InvalidDataException("Unsupported or incomplete machine setup file.");
        foreach(var e in state.Setups)
        {
            Name(e.Name);
            if(e.Rows.Any(r=>r?.Selected==null||r.Spec==null||r.Spec.RegistryId!=r.Selected.RegistryId||r.Spec.ApiModelId!=r.Selected.ApiModelId)||
                !e.Rows.Select(r=>r.Selected.RegistryId).Order().SequenceEqual(new[]{"ground-default","sun-default"}))
                throw new InvalidDataException("Malformed machine setup binding.");
        }
        if(state.Setups.Select(e=>e.Name).Distinct(StringComparer.Ordinal).Count()!=state.Setups.Length||
           state.Active!=null&&!state.Setups.Any(e=>e.Name==state.Active))
            throw new InvalidDataException("Machine setup selection is inconsistent; choose a trusted setup explicitly.");
        return state;
    }
    void Change(Func<FileState,FileState> update,bool explicitlyUseBionic=false)
    {
        Directory.CreateDirectory(root);
        using var lease=File.Open(Path.Combine(root,"write.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        string? preserve=null;FileState before;
        try{before=Read();}
        catch(InvalidDataException)when(explicitlyUseBionic)
        {
            // Only the explicit Bionic button may recover a malformed recipe. Atomic replacement keeps
            // the old bytes for manual review; never discard a bad mapping on read or during startup.
            preserve=Path.Combine(root,"direct-setups-unreadable-"+Guid.NewGuid().ToString("N")+".json");
            before=new(1,null,[]);
        }
        var next=update(before);byte[] bytes=JsonSerializer.SerializeToUtf8Bytes(next,Options);
        if(bytes.Length>MaxBytes)throw new InvalidDataException("Machine setup collection is full.");
        string tmp=Path.Combine(root,".direct-"+Guid.NewGuid().ToString("N")+".tmp");
        try
        {
            var options=new FileStreamOptions{Mode=FileMode.CreateNew,Access=FileAccess.Write,Share=FileShare.None};
            if(!OperatingSystem.IsWindows())options.UnixCreateMode=UnixFileMode.UserRead|UnixFileMode.UserWrite;
            using(var f=new FileStream(tmp,options)){f.Write(bytes);f.Flush(true);}
            if(preserve==null)File.Move(tmp,Path.Combine(root,FileName),true);
            else File.Replace(tmp,Path.Combine(root,FileName),preserve);
        }
        finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    static string Fingerprint(FileState s)=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(s,Options)));
    public string Revision=>Fingerprint(Read());
    public V004BackendRoute Selection
    {
        get{var s=Read();return s.Version==0?V004BackendRoute.DirectSetupRequired:
            s.Active==null?V004BackendRoute.Bionic:V004BackendRoute.DirectMachine;}
    }
    // A reviewed active map specifically, not the fresh-install routing default.
    public bool DirectSelected=>Selection==V004BackendRoute.DirectMachine;
    public string? ActiveName=>Read().Active;
    public string[] Names()=>Read().Setups.Select(e=>e.Name).ToArray();
    public DirectSetupRow[] Get(string name)=>Read().Setups.SingleOrDefault(e=>e.Name==name)?.Rows??throw new InvalidDataException("Unknown machine setup.");
    public DirectRuntimeSetup ResolveRuntime(ModelProfile[] selected)
    {
        var s=Read();if(s.Active==null)throw new InvalidOperationException(s.Version==0?V004Selection.SetupInstruction:"Bionic compatibility is selected. Activate a reviewed direct setup to change it.");
        return DirectBackendPreparation.Bind(selected,s.Setups.Single(e=>e.Name==s.Active).Rows,false);
    }
    public LlamaCppLaunchSpec[] Resolve(ModelProfile[] selected)=>ResolveRuntime(selected).Specs;
    public void ApproveAndSelect(string name,ReviewedDirectSetup prepared,ModelProfile[] selected,string? expectedStateRevision=null)
    {
        Name(name);var rows=prepared.Rows;DirectBackendPreparation.Bind(selected,rows,false);
        Change(s=>{
            if(expectedStateRevision!=null&&expectedStateRevision!=Fingerprint(s))
                throw new InvalidDataException("This machine setup changed after inspection. Load the current settings and review again.");
            var rest=s.Setups.Where(e=>e.Name!=name).ToList();
            if(rest.Count>=MaxSetups)throw new InvalidDataException("Eight machine setups already exist. Review and replace a named setup.");
            rest.Add(new(name,rows));return new(1,name,rest.ToArray());
        });
    }
    /// <summary>Explicit recovery for a corrupt store, without ever selecting compatibility mode.
    /// The exact unreadable bytes are archived locally under the same writer lock as activation.</summary>
    public void ArchiveUnreadableForDirect()
    {
        if(!Directory.Exists(root))throw new InvalidOperationException("No unreadable setup to archive.");
        using var lease=File.Open(Path.Combine(root,"write.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        try{_ = Read();}
        catch(InvalidDataException)
        {
            File.Move(Path.Combine(root,FileName),Path.Combine(root,"direct-setups-unreadable-"+Guid.NewGuid().ToString("N")+".json"));
            return;
        }
        throw new InvalidOperationException("The machine selection is readable; it was not changed.");
    }
    public void UseBionic()=>Change(s=>s with{Version=1,Active=null},explicitlyUseBionic:true); // keeps the reviewed named recipes for future explicit rebind
}
