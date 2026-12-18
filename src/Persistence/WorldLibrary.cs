using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Simulation;

namespace Fronglet.Persistence;

public sealed record WorldSaveEntry(string Id, string Name, DateTimeOffset CreatedUtc, DateTimeOffset SavedUtc,
    double SimulationTime, int LivingFrongs, int TotalFrongs, int Seed, int Version,
    bool IsValid = true, string? Error = null,float DayLengthSeconds=360);
public sealed record WorldBackupEntry(string BackupId, string Name, DateTimeOffset SavedUtc,
    double SimulationTime, int LivingFrongs, int TotalFrongs, bool IsValid = true, string? Error = null);
public sealed record WorldSession(WorldSaveEntry Entry, SimulationWorld World, ModelProfile[] Profiles);

/// <summary>
/// Independent world databases. Listing metadata never constructs or advances a simulation.
/// Call Create/Load/Save on a worker; capture live world snapshots on the simulation thread.
/// </summary>
public sealed class WorldLibrary
{
    private static readonly ConcurrentDictionary<string, object> Gates = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _root;
    private readonly IVisualCheckpointCodec? _visuals;
    public string RootDirectory => _root;
    public string? VocabularyExportWarning {get;private set;}
    public string VocabularyPath(string id)=>Path.Combine(WorldDirectory(id),"frong-language.json");

    public WorldLibrary(string rootDirectory,IVisualCheckpointCodec? visuals=null)
    {
        if (string.IsNullOrWhiteSpace(rootDirectory)) throw new ArgumentException("A save directory is required.", nameof(rootDirectory));
        _root = Path.GetFullPath(rootDirectory);
        _visuals=visuals;
    }

    public IReadOnlyList<WorldSaveEntry> List()
    {
        if (!Directory.Exists(_root)) return [];
        var entries = new List<WorldSaveEntry>();
        foreach (string directory in Directory.EnumerateDirectories(_root))
        {
            string id = Path.GetFileName(directory);
            if (!IsId(id)) continue;
            lock (Gate(id))
            {
                string path = DatabasePath(id);
                if (!File.Exists(path)) continue;
                try { entries.Add(ToEntry(ReadCurrent(id,verifyVisuals:false))); }
                catch (Exception error) when (error is IOException or InvalidDataException or JsonException or ArgumentException)
                {
                    if (!File.Exists(path)) continue;
                    DateTimeOffset changed = new(File.GetLastWriteTimeUtc(path));
                    entries.Add(new(id, "Unreadable saved world", changed, changed, 0, 0, 0, 0, 0, false, error.Message));
                }
            }
        }
        return entries.OrderByDescending(entry => entry.SavedUtc).ToArray();
    }

    public WorldSession Create(string name, WorldSettings settings, ModelProfile[] profiles)=>Create(name,settings,profiles,2);

    public WorldSession Create(string name, WorldSettings settings, ModelProfile[] profiles, int terrainVersion)
    {
        name = ValidateName(name);
        var normalized = NormalizeProfiles(profiles);
        settings = settings with
        {
            GroundPopulationCap = normalized.Single(p => p.RegistryId == "ground-default").MaxFrongs,
            SunPopulationCap = normalized.Single(p => p.RegistryId == "sun-default").MaxFrongs
        };
        settings.Validate();
        string id = Guid.NewGuid().ToString("N");
        var world = new SimulationWorld(settings,terrainVersion);
        var entry = Save(id, name, WorldSnapshots.Capture(world), normalized);
        return new(entry, world, normalized);
    }

    public WorldSession Load(string id)
    {
        lock (Gate(id))
        {
            WorldSave snapshot = ReadCurrent(id);
            var profiles = RequiredProfiles(snapshot);
            var world = WorldSnapshots.Restore(snapshot);
            ExportVocabulary(id,snapshot);
            return new(ToEntry(snapshot), world, profiles);
        }
    }

    public WorldSaveEntry Save(string id, string name, WorldSave snapshot, ModelProfile[] profiles)
    {
        ValidateId(id); name = ValidateName(name);
        ArgumentNullException.ThrowIfNull(snapshot);
        var normalized = NormalizeProfiles(profiles);
        WorldSnapshots.ValidateEnvelope(snapshot);
        if (snapshot.Version != 3) throw new InvalidDataException("Capture or import this world into the current schema before saving it.");
        lock (Gate(id))
        {
            if (Directory.Exists(DeletedWorldDirectory(id))) throw new IOException("This world was deleted. Restore it before saving again.");
            string path = DatabasePath(id);
            WorldSave? previous = File.Exists(path) ? ReadCurrent(id,verifyVisuals:false) : null;
            var now = DateTimeOffset.UtcNow;
            var saved = snapshot with
            {
                SaveId = id, SaveName = name, CreatedUtc = previous?.CreatedUtc ?? snapshot.CreatedUtc ?? now,
                SavedUtc = now, ModelProfiles = normalized,
                LegacyImportKey = snapshot.LegacyImportKey ?? previous?.LegacyImportKey
            };
            saved=VisualCheckpoints.Prepare(_visuals,id,saved,previous);
            if (previous is not null) WriteBackup(id, previous);
            SqliteWorldStore.Save(path, saved);
            TrimBackups(id);
            ExportVocabulary(id,saved);
            return ToEntry(saved);
        }
    }

    public const string DeletedDirectoryName = ".deleted-worlds";
    private string DeletedWorldDirectory(string id) => Path.Combine(_root, DeletedDirectoryName, id);

    /// <summary>
    /// Move only an existing managed world and its backups out of the active library.
    /// No recursive delete, copy, overwrite, cross-volume fallback, or merging.
    /// Keep a same-root tombstone so a queued save cannot accidentally recreate the world.
    /// </summary>
    public void MoveToDeleted(string id)
    {
        ValidateId(id);
        lock (Gate(id))
        {
            string source = WorldDirectory(id);
            string database = DatabasePath(id);
            RejectLinkedPath(_root);
            RejectLinkedPath(source);
            RejectLinkedPath(database);
            if (!File.Exists(database)) throw new IOException("This saved world no longer exists.");
            string trash = Path.Combine(_root, DeletedDirectoryName);
            // Reject a pre-existing link before CreateDirectory, even if dangling.
            RejectLinkedPath(trash);
            Directory.CreateDirectory(trash);
            RejectLinkedPath(trash);
            Directory.Move(source,DeletedWorldDirectory(id));
        }
    }

    private static void RejectLinkedPath(string path)
    {
        try
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Deleting a linked save or using a linked saves folder is not supported.");
        }
        catch (FileNotFoundException) { }
        catch (DirectoryNotFoundException) { }
    }

    public IReadOnlyList<WorldBackupEntry> ListBackups(string id)
    {
        ValidateId(id);
        lock (Gate(id))
        {
            var entries = new List<WorldBackupEntry>();
            foreach (var file in ManagedBackups(id).Take(3))
            {
                string backupId = Path.GetFileNameWithoutExtension(file);
                try
                {
                    var snapshot = SqliteWorldStore.Load(file);
                    WorldSnapshots.ValidateEnvelope(snapshot);
                    ValidateIdentity(snapshot, id); RequiredProfiles(snapshot);
                    entries.Add(new(backupId, snapshot.SaveName!, snapshot.SavedUtc!.Value, snapshot.Time,
                        snapshot.Creatures.Count(c => c.Health > 0), snapshot.Creatures.Count));
                }
                catch (Exception error) when (error is IOException or InvalidDataException or JsonException or ArgumentException)
                {
                    entries.Add(new(backupId, "Unreadable backup", new(File.GetLastWriteTimeUtc(file)), 0, 0, 0, false, error.Message));
                }
            }
            return entries;
        }
    }

    public WorldSession RestoreBackup(string id, string backupId, WorldSave? currentState = null, ModelProfile[]? currentProfiles = null)
    {
        ValidateId(id); ValidateBackupId(backupId);
        lock (Gate(id))
        {
            // Read and validate fully before the current world or any rollback point can change.
            var selected = SqliteWorldStore.Load(BackupPath(id, backupId));
            WorldSnapshots.ValidateEnvelope(selected);
            ValidateIdentity(selected, id);
            VisualCheckpoints.Verify(_visuals,id,selected);
            var profiles = RequiredProfiles(selected);
            var world = WorldSnapshots.Restore(selected);
            var current = ReadCurrent(id);
            var now = DateTimeOffset.UtcNow;
            var preserved = current;
            if (currentState is not null)
            {
                if (currentState.Version != 3) throw new InvalidDataException("The current live world must use the current save schema.");
                var liveProfiles = NormalizeProfiles(currentProfiles ?? RequiredProfiles(current));
                // Check the supplied live capture before altering any committed state.
                WorldSnapshots.Restore(currentState);
                preserved = currentState with
                {
                    SaveId = id, SaveName = current.SaveName, CreatedUtc = current.CreatedUtc,
                    SavedUtc = now, ModelProfiles = liveProfiles, LegacyImportKey = current.LegacyImportKey
                };
            }
            if(currentState is not null)preserved=VisualCheckpoints.Prepare(_visuals,id,preserved,current);
            var restored = selected with { CreatedUtc = current.CreatedUtc, SavedUtc = now };
            WriteBackup(id, preserved);
            SqliteWorldStore.Save(DatabasePath(id), restored);
            TrimBackups(id);
            ExportVocabulary(id,restored);
            return new(ToEntry(restored), world, profiles);
        }
    }

    public WorldSession ImportLegacy(string path, string name, ModelProfile[] profiles)
    {
        name = ValidateName(name);
        WorldSave legacy = SqliteWorldStore.Load(Path.GetFullPath(path));
        if(legacy.Visuals is not null)
        {
            if(legacy.SaveId is null)throw new InvalidDataException("This visual checkpoint has no world identity.");
            VisualCheckpoints.Verify(_visuals,legacy.SaveId,legacy);
            throw new InvalidDataException("Import cannot re-key a world with a visual checkpoint. Keep it in its existing world directory.");
        }
        var normalized = NormalizeProfiles(legacy.ModelProfiles ?? profiles);
        string key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(legacy))));
        foreach (var entry in List().Where(entry => entry.IsValid))
            if (ReadCurrent(entry.Id).LegacyImportKey == key) return Load(entry.Id);
        var world = WorldSnapshots.Restore(legacy);
        string id = Guid.NewGuid().ToString("N");
        var snapshot = WorldSnapshots.Capture(world) with { LegacyImportKey = key };
        var imported = Save(id, name, snapshot, normalized);
        return new(imported, world, normalized);
    }

    private WorldSave ReadCurrent(string id,bool verifyVisuals=true)
    {
        var snapshot = SqliteWorldStore.Load(DatabasePath(id));
        WorldSnapshots.ValidateEnvelope(snapshot);
        ValidateIdentity(snapshot, id); RequiredProfiles(snapshot);
        if(verifyVisuals)VisualCheckpoints.Verify(_visuals,id,snapshot);
        return snapshot;
    }

    // The transactional snapshot is authoritative. This human-readable sidecar is
    // regenerated on load/rollback, so an interrupted export can never reassign IDs.
    private void ExportVocabulary(string id,WorldSave snapshot)
    {
        string path=VocabularyPath(id),temporary=path+".tmp-"+Guid.NewGuid().ToString("N");
        try
        {
            var vocabulary=snapshot.VocalLanguage??new VocalLanguage(snapshot.Settings.Seed).Capture();
            File.WriteAllText(temporary,JsonSerializer.Serialize(vocabulary,new JsonSerializerOptions{WriteIndented=true}));File.Move(temporary,path,true);VocabularyExportWarning=null;
        }
        catch(Exception error)when(error is IOException or UnauthorizedAccessException){VocabularyExportWarning="World saved, but its vocabulary export could not be written: "+error.Message;}
        finally{try{if(File.Exists(temporary))File.Delete(temporary);}catch(Exception error)when(error is IOException or UnauthorizedAccessException){}}
    }

    private static ModelProfile[] RequiredProfiles(WorldSave snapshot)
        => snapshot.ModelProfiles is null ? throw new InvalidDataException("Saved world has no model assignments. Import it using explicit model defaults.")
            : NormalizeProfiles(snapshot.ModelProfiles);

    private static ModelProfile[] NormalizeProfiles(ModelProfile[] profiles)
    {
        if (profiles is null || profiles.Any(profile => profile is null || profile.ApiModelId is null
            || profile.Endpoint is null || profile.DisplayName is null))
            throw new InvalidDataException("Model assignments are incomplete.");
        return ModelConfigurationStore.NormalizeAndValidate(profiles);
    }

    private static void ValidateIdentity(WorldSave snapshot, string id)
    {
        if (snapshot.Version != 3 || snapshot.SaveId != id || string.IsNullOrWhiteSpace(snapshot.SaveName)
            || snapshot.CreatedUtc is null || snapshot.SavedUtc is null)
            throw new InvalidDataException("Save metadata does not match this world.");
        ValidateName(snapshot.SaveName);
    }

    private static WorldSaveEntry ToEntry(WorldSave snapshot) => new(
        snapshot.SaveId!, snapshot.SaveName!, snapshot.CreatedUtc!.Value, snapshot.SavedUtc!.Value,
        snapshot.Time, snapshot.Creatures.Count(c => c.Health > 0), snapshot.Creatures.Count,
        snapshot.Settings.Seed, snapshot.Version,DayLengthSeconds:snapshot.Settings.DayLengthSeconds);

    private void WriteBackup(string id, WorldSave previous)
    {
        string backupId = DateTime.UtcNow.Ticks.ToString("D19", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N");
        string destination = BackupPath(id, backupId);
        string temporary = destination + ".tmp";
        SqliteWorldStore.Save(temporary, previous);
        File.Move(temporary, destination);
    }

    private void TrimBackups(string id)
    {
        foreach (string path in ManagedBackups(id).Skip(3))
        {
            // Only library-owned file names beneath this exact world's backup directory are eligible.
            string backupId = Path.GetFileNameWithoutExtension(path);
            if (!IsBackupId(backupId) || Path.GetFullPath(path) != BackupPath(id, backupId))
                throw new InvalidDataException("Unexpected backup path.");
            foreach (string suffix in new[] { "", "-wal", "-shm" })
                if (File.Exists(path + suffix)) File.Delete(path + suffix);
        }
    }

    private IEnumerable<string> ManagedBackups(string id)
    {
        string directory = Path.Combine(WorldDirectory(id), "backups");
        return !Directory.Exists(directory) ? [] : Directory.EnumerateFiles(directory, "*.sqlite")
            .Where(path => IsBackupId(Path.GetFileNameWithoutExtension(path)))
            .OrderByDescending(Path.GetFileName, StringComparer.Ordinal).ToArray();
    }

    private object Gate(string id) => Gates.GetOrAdd(DatabasePath(id), _ => new object());
    private string WorldDirectory(string id) { ValidateId(id); return Path.Combine(_root, id); }
    private string DatabasePath(string id) => Path.Combine(WorldDirectory(id), "world.sqlite");
    private string BackupPath(string id, string backupId)
    {
        ValidateBackupId(backupId);
        return Path.Combine(WorldDirectory(id), "backups", backupId + ".sqlite");
    }
    private static bool IsId(string id) => id.Length == 32 && Guid.TryParseExact(id, "N", out _);
    private static void ValidateId(string id)
    {
        if (id is null || !IsId(id)) throw new ArgumentException("Invalid saved-world identifier.", nameof(id));
    }
    private static bool IsBackupId(string id) => id.Length == 52 && id[19] == '-'
        && id.AsSpan(0, 19).ToString().All(char.IsAsciiDigit) && IsId(id[20..]);
    private static void ValidateBackupId(string id)
    {
        if (id is null || !IsBackupId(id)) throw new ArgumentException("Invalid backup identifier.", nameof(id));
    }
    private static string ValidateName(string name)
    {
        if (name is null) throw new ArgumentException("A world name is required.", nameof(name));
        name = name.Trim();
        if (name.Length is < 1 or > 80 || name.Any(char.IsControl)) throw new ArgumentException("Use a world name between 1 and 80 visible characters.", nameof(name));
        return name;
    }
}
