using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Fronglet.Props;
using Fronglet.Props.Catalogue;
using Fronglet.PropWorld;
using Fronglet.Simulation;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
try
{
    var library = Cli.LibraryFromRepo();
    switch (args)
    {
        case ["test"]:
            Checks.Run(library, null);
            break;
        case ["test", var output]:
            Checks.Run(library, output);
            break;
        case ["project", var file, var world, var dest]:
            Cli.ProjectFile(library, file, world, dest, null, null);
            break;
        case ["project", var file, var world, var dest, var prior, var fingerprint]:
            Cli.ProjectFile(library, file, world, dest, prior, fingerprint);
            break;
        default:
            Console.Error.WriteLine("From repository root: test [OUTPUT_DIR] | project WORLD_JSON WORLD_KEY OUTPUT_DIR [PRIOR_MANIFEST EXPECTED_PRIOR_SHA256]");
            return 2;
    }
    return 0;
}
catch (Exception e)
{
    Console.Error.WriteLine(e);
    return 1;
}

internal static class Cli
{
    internal static T Good<T>(Result<T> result) where T : class => result.Ok ? result.Value! :
        throw new InvalidDataException($"{result.Error!.Code}: {result.Error.Reason}");
    internal static Library LibraryFromRepo()
    {
        string[] names = ["trees/small-deciduous.v1.json", "stones/fieldstone.v1.json", "bushes/leafy.v1.json"];
        return Good(Library.Open(File.ReadAllText("art-src/prop-kits/matte.v2.json"),
            names.Select(n => Good(Presets.Load("assets/props/presets/" + n))).ToArray()));
    }
    internal static byte[] Bytes(WorldSave save) => JsonSerializer.SerializeToUtf8Bytes(save);
    internal static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
    internal static WorldStamp Stamp(WorldSave save, string world = "disposable-prop-check-world") => new(world, Hash(Bytes(save)));
    internal static void ProjectFile(Library library, string file, string world, string dest, string? priorPath, string? priorHash)
    {
        byte[] source = File.ReadAllBytes(file);
        var save = JsonSerializer.Deserialize<WorldSave>(source) ?? throw new InvalidDataException("Invalid snapshot JSON.");
        var stamp = new WorldStamp(world, Hash(source));
        PresentationManifest? prior = null;
        if (priorPath != null && !ManifestCodec.TryRead(File.ReadAllText(priorPath), out prior, out var error))
            throw new InvalidDataException(error);
        var bridge = new WorldBridge(library);
        var result = bridge.Reconcile(save, stamp, prior, priorHash == null ? null : new(world, priorHash));
        WriteOutput(dest, result, bridge);
        if (result.Manifest == null || result.Projection.Issues.Length != 0 || result.Projection.Instances.Any(x => !x.Supported))
            throw new InvalidDataException("Projection includes fallback or an incompatible/incomplete manifest; inspect instances.json. No save changed.");
        if (!ManifestCodec.TryRead(ManifestCodec.Write(result.Manifest), out var reloaded, out var why))
            throw new InvalidDataException(why);
        var reload = bridge.Reload(save, stamp, reloaded!);
        if (reload.Manifest == null || ManifestCodec.Write(reload.Manifest) != ManifestCodec.Write(result.Manifest))
            throw new InvalidDataException("Manifest round trip mismatch.");
        Console.WriteLine(Codec.Json(Measure(library, save, stamp, result.Manifest)));
    }
    internal static void WriteOutput(string dest, Reconciliation result, WorldBridge bridge)
    {
        Directory.CreateDirectory(dest);
        // Do not leave a stale prior manifest in an output directory after a failed projection.
        string path = Path.Combine(dest, "manifest.json");
        if (Directory.EnumerateFileSystemEntries(dest).Any()) throw new IOException("Choose a fresh empty output directory.");
        if (result.Manifest != null) File.WriteAllText(path, ManifestCodec.Write(result.Manifest));
        var projection = result.Projection;
        var stats = bridge.CacheStats;
        File.WriteAllText(Path.Combine(dest, "instances.json"), Codec.Json(new
        {
            projection.Stamp, projection.Issues, projection.LibraryRevision, projection.ContractRevision, instanceCount = projection.Instances.Length, projection.UniqueKits,
            cache = new { stats.Count, stats.Capacity, stats.Bytes, stats.ByteLimit, stats.Hits, stats.Misses, stats.Evictions },
            instances = projection.Instances.Select(x => new
            {
                x.Identity, x.Kind, x.Stage, x.Incarnation, x.Origin, x.LogicalX, x.LogicalY,
                x.LogicalWidth, x.LogicalDepth, x.State, x.RecipeHash, x.Fallback, x.Supported,
                x.CompleteShell, x.HasRoof, x.HasDoor, x.SupportsWallFade, x.HasRegisteredWindowOpenings,
                selection = x.Kit?.Selection,
                parts = x.Parts.Select(p => new { p.Identity, p.Geometry.Id, p.Geometry.Index, p.Geometry.Name,
                    p.Origin, p.Depth, p.VisualTop, p.LogicalRect, p.AssignedSleeper, p.AssignedSleeperDepth })
            })
        }));
    }
    internal sealed record Timing(string Phase, int Iterations, double TotalMs, long ThreadAllocatedBytes,
        int Instances, int UniqueKits, int CacheCount, int CacheCapacity, int CacheBytes, int CacheByteLimit,
        long CacheHits, long CacheMisses, long CacheEvictions);
    internal static Timing[] Measure(Library library, WorldSave save, WorldStamp stamp, PresentationManifest manifest)
    {
        var queue = new WorldBridge(library);
        Timing Run(string phase, int n, Func<Projection> action)
        {
            Projection? result = null;
            long before = GC.GetAllocatedBytesForCurrentThread(), started = Stopwatch.GetTimestamp();
            for (int i = 0; i < n; i++) result = action();
            double ms = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            var s = queue.CacheStats;
            if (result!.Issues.Length != 0 || result.Instances.Any(x => !x.Supported)) throw new InvalidDataException("Timing input has fallback.");
            return new(phase, n, ms, bytes, result.Instances.Length, result.UniqueKits, s.Count, s.Capacity, s.Bytes,
                s.ByteLimit, s.Hits, s.Misses, s.Evictions);
        }
        return [Run("cold_cache_snapshot_projection", 1, () => queue.Project(save, stamp)),
            Run("warm_snapshot_projection", 5, () => queue.Project(save, stamp)),
            Run("frozen_manifest_reload", 3, () => queue.Reload(save, stamp, manifest).Projection)];
    }
}
