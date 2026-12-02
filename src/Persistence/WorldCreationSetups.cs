using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Simulation;
namespace Fronglet.Persistence;

public sealed record WorldCreationSetup(Guid Id,int Revision,string Name,WorldSettings Settings,ModelProfile[] Profiles)
{
    public WorldCreationSetup Validated()
    {
        if(Id==Guid.Empty||Revision<0||Name==null||Name.Trim().Length is <1 or >64||Name.Any(char.IsControl)||Settings==null||Profiles==null)throw new InvalidDataException("Invalid world setup.");
        Settings.Validate();return this with{Name=Name.Trim(),Profiles=ModelConfigurationStore.NormalizeAndValidate(Profiles)};
    }
}
public sealed class WorldCreationSetupStore(string directory)
{
    private sealed record Document(int Version,WorldCreationSetup[] Setups);
    private readonly string _path=Path.Combine(Path.GetFullPath(directory),"world-setups.json");
    private static readonly JsonSerializerOptions Json=new(){PropertyNameCaseInsensitive=true};
    private WorldCreationSetup[] Read()
    {
        if(!File.Exists(_path))return [];
        using var stream=File.OpenRead(_path);if(stream.Length>8*1024*1024)throw new InvalidDataException("World setup library is too large.");
        var doc=JsonSerializer.Deserialize<Document>(stream,Json);
        if(doc is not{Version:1,Setups:not null}||doc.Setups.Length>100||doc.Setups.Any(s=>s==null))throw new InvalidDataException("Unsupported world setup library.");
        var rows=doc.Setups.Select(s=>s.Validated()).ToArray();if(rows.Select(s=>s.Id).Distinct().Count()!=rows.Length||rows.Select(s=>s.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=rows.Length)throw new InvalidDataException("Duplicate world setup.");return rows;
    }
    public WorldCreationSetup[] List()=>Read().OrderBy(s=>s.Name,StringComparer.OrdinalIgnoreCase).ToArray();
    public WorldCreationSetup Save(WorldCreationSetup draft)
    {
        draft=draft.Validated();Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        using var gate=new FileStream(_path+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        var rows=Read().ToList();var prior=rows.SingleOrDefault(s=>s.Id==draft.Id);
        if(prior==null?draft.Revision!=0:prior.Revision!=draft.Revision)throw new IOException("Setup changed. Load it again before saving.");
        if(rows.Any(s=>s.Id!=draft.Id&&s.Name.Equals(draft.Name,StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException("A setup already uses this name. Load it to update it, or use another world name.");
        if(prior!=null)rows.Remove(prior);if(rows.Count>=100)throw new InvalidDataException("World setup limit reached.");
        var saved=draft with{Revision=checked(draft.Revision+1)};rows.Add(saved);NamedSetupStore.WriteAtomic(_path,new Document(1,rows.ToArray()),true);return saved;
    }
}
