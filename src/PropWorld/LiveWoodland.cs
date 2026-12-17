using Fronglet.Props;
using Fronglet.Props.Catalogue;
using Fronglet.Simulation;

namespace Fronglet.PropWorld;

/// <summary>Identity-only input from a read-only live roster, never a saved cosmetic state.</summary>
public sealed record LivePropSource(SourceIdentity Identity, string Kind);

public sealed partial class WorldBridge
{
    // Same identity/seed and fixed item selection as the snapshot adapter. No transforms,
    // simulation RNG, serialization of the world, or second generator/cache.
    public static Selection? SelectLive(LivePropSource source)
    {
        if (string.IsNullOrWhiteSpace(source.Identity.WorldKey) || string.IsNullOrWhiteSpace(source.Identity.Id)) return null;
        if (source.Identity.Domain == "prop")
        {
            if (!Guid.TryParseExact(source.Identity.Id, "N", out var id) || id == Guid.Empty) return null;
            string? binding = source.Kind switch { "tree" => "small-deciduous", "rock" => "fieldstone", "bush" => "leafy", _ => null };
            return binding == null ? null : Selection.For(binding, WoodlandSeed(source.Identity, binding));
        }
        if (source.Identity.Domain == "food" && int.TryParse(source.Identity.Id,
            System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var food)
            && food >= 0 && ItemCatalog.IsFood(source.Kind)) return Item(source.Kind);
        if (source.Identity.Domain == "drop" && Guid.TryParseExact(source.Identity.Id, "N", out var drop)
            && drop != Guid.Empty) return Item(source.Kind);
        return null;
    }

    public Result<Kit> ResolveLive(Selection selection) => cache.Get(library, selection);
}
