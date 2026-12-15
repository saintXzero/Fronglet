using System.Collections.Immutable;
using Fronglet.Props.Catalogue;
using Fronglet.Simulation;

namespace Fronglet.PropWorld;

public sealed partial class WorldBridge
{

    private Projection ProjectInternal(WorldSave save, WorldStamp stamp)
    {
        ArgumentNullException.ThrowIfNull(save);
        ArgumentNullException.ThrowIfNull(stamp);
        if (string.IsNullOrWhiteSpace(stamp.WorldKey) || string.IsNullOrWhiteSpace(stamp.Fingerprint))
            throw new ArgumentException("World identity and fingerprint required.", nameof(stamp));
        var issues = new List<string>();
        if (save.Version is not (1 or 2 or 3)) return new(stamp, [], ["unsupported_world_version"], 0);
        if (save.Gameplay is { Version: not 1 } || save.Economy is { Version: not 1 } || save.Settlements is { Version: not 1 })
            return new(stamp, [], ["unsupported_subsnapshot_version"], 0);
        var instances = ImmutableArray.CreateBuilder<Instance>();
        var resolved = new Dictionary<Selection, (Kit? Kit, string? Hash, string? Error)>();
        foreach (var group in Inputs(save, stamp, issues).GroupBy(x => x.Identity).OrderBy(g => g.Key.Domain, StringComparer.Ordinal).ThenBy(g => g.Key.Id, StringComparer.Ordinal))
        {
            var input = group.First();
            string? error = group.Count() != 1 ? "duplicate_identity" : input.Error;
            if (!float.IsFinite(input.X) || !float.IsFinite(input.Y)) error = "invalid_position";
            if (input.Selection == null) error ??= "unmapped_kind";
            if (error != null) { instances.Add(Build(input, null, null, null, error)); continue; }
            var s = input.Selection!;
            if (!resolved.TryGetValue(s, out var item))
            {
                var kit = cache.Get(library, s);
                if (!kit.Ok) item = (null, null, kit.Error!.Code);
                else { var frozen = Codec.Freeze(kit.Value!); item = frozen.Ok ? (kit.Value, frozen.Value!.Sha256, null) : (null, null, frozen.Error!.Code); }
                resolved.Add(s, item);
            }
            instances.Add(Build(input, null, item.Kit, item.Hash, item.Error));
        }
        return new(stamp, instances.ToImmutable(), [.. issues], instances.Where(x => x.Supported).Select(x => x.RecipeHash).Distinct().Count());
    }
}
