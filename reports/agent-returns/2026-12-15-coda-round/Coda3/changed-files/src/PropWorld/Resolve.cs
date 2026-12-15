using System.Collections.Immutable;
using Fronglet.Props.Catalogue;
using Fronglet.Simulation;

namespace Fronglet.PropWorld;

public sealed partial class WorldBridge
{
    // expectedPrior must come from the caller's independently tracked checkpoint, not from
    // the sidecar itself. Reconcile an earlier world with its own earlier manifest on rollback.
    public Reconciliation Reconcile(WorldSave save, WorldStamp stamp, PresentationManifest? prior = null,
        WorldStamp? expectedPrior = null, IReadOnlyDictionary<SourceIdentity, string>? incarnations = null)
        => ProjectInternal(save, stamp, prior, expectedPrior, incarnations, true);

    public Reconciliation Reload(WorldSave save, WorldStamp checkpoint, PresentationManifest manifest,
        IReadOnlyDictionary<SourceIdentity, string>? incarnations = null)
        => Reconcile(save, checkpoint, manifest, checkpoint, incarnations);

    private sealed record Resolved(Kit? Kit, string? Hash, string? Error, string? FrozenJson);

    private string? ReadPrior(PresentationManifest manifest, WorldStamp target, WorldStamp? expected,
        Dictionary<SourceIdentity, ManifestEntry> entries, Dictionary<Selection, Resolved> recipes,
        Dictionary<string, Resolved> byHash)
    {
        if (expected == null || manifest.Stamp == null || manifest.Stamp != expected || target.WorldKey != expected.WorldKey)
            return "manifest_checkpoint_mismatch";
        if (manifest.SchemaVersion != ManifestCodec.Schema || manifest.ContractRevision != ManifestCodec.ContractRevision ||
            manifest.LibraryRevision != library.RevisionKey) return "manifest_revision_mismatch";
        if (manifest.Entries.IsDefault || manifest.Recipes.IsDefault || manifest.Entries.Length > 120000 || manifest.Recipes.Length > 128)
            return "manifest_limits";
        foreach (var recipe in manifest.Recipes)
        {
            if (recipe == null || string.IsNullOrEmpty(recipe.FrozenJson) || string.IsNullOrEmpty(recipe.Hash) || byHash.ContainsKey(recipe.Hash))
                return "manifest_recipe_reference";
            Fronglet.Props.Result<Kit> restored;
            try { restored = Codec.Restore(recipe.FrozenJson); }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or NullReferenceException or IndexOutOfRangeException or OverflowException or System.Text.Json.JsonException)
            { return "manifest_recipe_invalid"; }
            if (!restored.Ok || Codec.Key(restored.Value!) != recipe.Hash) return "manifest_recipe_invalid";
            var resolved = new Resolved(restored.Value, recipe.Hash, null, recipe.FrozenJson);
            if (!recipes.TryAdd(restored.Value!.Selection, resolved)) return "manifest_ambiguous_selection";
            byHash.Add(recipe.Hash, resolved);
        }
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var e in manifest.Entries)
        {
            if (e == null || e.Identity == null || e.Identity.WorldKey != target.WorldKey ||
                string.IsNullOrEmpty(e.Identity.Id) || e.Identity.Domain is not ("prop" or "food" or "drop" or "building") ||
                string.IsNullOrEmpty(e.Kind) || string.IsNullOrEmpty(e.Stage) || !entries.TryAdd(e.Identity, e))
                return "manifest_identity_invalid";
            if (e.RecipeHash == null)
            {
                if (string.IsNullOrEmpty(e.Fallback)) return "manifest_missing_recipe";
            }
            else
            {
                if (e.Fallback != null || !byHash.TryGetValue(e.RecipeHash, out var item)) return "manifest_recipe_reference";
                if (!EntryMatches(e, item.Kit!.Selection)) return "manifest_binding_mismatch";
                used.Add(e.RecipeHash);
            }
        }
        return used.Count == byHash.Count ? null : "manifest_unused_recipe";
    }

    private static bool EntryMatches(ManifestEntry e, Selection selection)
    {
        var expectedBinding = (e.Identity.Domain, e.Stage) switch
        {
            ("prop", "prop") => e.Kind switch { "tree" => "small-deciduous", "rock" => "fieldstone", "bush" => "leafy", _ => null },
            ("food", "food") when ItemCatalog.IsFood(e.Kind) => "item." + e.Kind,
            ("drop", "drop") when ItemCatalog.Kinds.Contains(e.Kind, StringComparer.Ordinal) => "item." + e.Kind,
            ("building", "room") when Registry.Rooms.Any(r => r.Kind == e.Kind) => "building." + e.Kind,
            ("building", "site") when e.Kind is "house" or "town_hall" => "construction.site",
            _ => null
        };
        return expectedBinding == selection.Id && (e.Identity.Domain != "prop" || selection.Seed == WoodlandSeed(e.Identity, selection.Id));
    }

    private Reconciliation ProjectInternal(WorldSave save, WorldStamp stamp, PresentationManifest? prior,
        WorldStamp? expectedPrior, IReadOnlyDictionary<SourceIdentity, string>? incarnations, bool emitManifest)
    {
        ArgumentNullException.ThrowIfNull(save);
        ArgumentNullException.ThrowIfNull(stamp);
        if (string.IsNullOrWhiteSpace(stamp.WorldKey) || string.IsNullOrWhiteSpace(stamp.Fingerprint))
            throw new ArgumentException("World identity and fingerprint required.", nameof(stamp));
        var issues = new List<string>();
        if (save.Version is not (1 or 2 or 3)) return new(new(stamp, [], ["unsupported_world_version"], 0, library.RevisionKey, ManifestCodec.ContractRevision), null);
        if (save.Gameplay is { Version: not 1 } || save.Economy is { Version: not 1 } || save.Settlements is { Version: not 1 })
            return new(new(stamp, [], ["unsupported_subsnapshot_version"], 0, library.RevisionKey, ManifestCodec.ContractRevision), null);
        if (save.Foods == null || save.Foods.Any(f => f == null) || save.Props?.Any(p => p == null) == true ||
            (save.Gameplay != null && (save.Gameplay.Buildings == null || save.Gameplay.Buildings.Any(b => b == null))) || (save.Economy != null && (save.Economy.DroppedItems == null || save.Economy.DroppedItems.Any(d => d == null))) ||
            (save.Settlements != null && (save.Settlements.Sites == null || save.Settlements.Sites.Any(s => s == null))))
            return new(new(stamp, [], ["invalid_snapshot_entities"], 0, library.RevisionKey, ManifestCodec.ContractRevision), null);

        var oldEntries = new Dictionary<SourceIdentity, ManifestEntry>();
        // Temporary deduplication for this result only, not a second persistent cache.
        var resolved = new Dictionary<Selection, Resolved>();
        var byHash = new Dictionary<string, Resolved>(StringComparer.Ordinal);
        string? globalError = prior == null ? (expectedPrior == null ? null : "manifest_required") :
            ReadPrior(prior, stamp, expectedPrior, oldEntries, resolved, byHash);
        if (globalError == null && prior != null && (save.Version < 3 || save.Props == null)) globalError = "incomplete_legacy_snapshot";
        if (save.Version < 3) issues.Add("legacy_snapshot: restore through Core and recapture v3 before freezing");
        // Build the authoritative identity set once. Same-checkpoint reload is stricter than
        // forward reconciliation: a missing/new identity or changed fixture cannot be a silent update.
        var groups = Inputs(save, stamp, issues).GroupBy(x => x.Identity)
            .OrderBy(g => g.Key.Domain, StringComparer.Ordinal).ThenBy(g => g.Key.Id, StringComparer.Ordinal).ToArray();
        if (globalError == null && prior != null && stamp == expectedPrior)
        {
            if (groups.Length != oldEntries.Count || groups.Any(g => !oldEntries.ContainsKey(g.Key)))
                globalError = "manifest_checkpoint_identity_set_mismatch";
            else foreach (var group in groups)
            {
                var input = group.First();
                var previous = oldEntries[group.Key];
                string kind = group.Count() != 1 ? "ambiguous" : string.IsNullOrEmpty(input.Kind) ? "invalid-kind" : input.Kind;
                string stage = group.Count() != 1 ? "ambiguous" : input.Stage;
                if (previous.Kind != kind || previous.Stage != stage || previous.Incarnation != incarnations?.GetValueOrDefault(group.Key))
                { globalError = "manifest_checkpoint_identity_mismatch"; break; }
                if (previous.RecipeHash != null)
                {
                    var old = byHash[previous.RecipeHash].Kit!.Selection;
                    if (input.Error != null || input.Selection == null || !float.IsFinite(input.X) || !float.IsFinite(input.Y) ||
                        old.Id != input.Selection.Id || old.Seed != input.Selection.Seed || old.State != input.Selection.State)
                    { globalError = "manifest_checkpoint_fixture_mismatch"; break; }
                }
            }
        }
        if (globalError != null) issues.Add(globalError);
        var instances = ImmutableArray.CreateBuilder<Instance>();
        var manifestEntries = ImmutableArray.CreateBuilder<ManifestEntry>();
        var manifestRecipes = new Dictionary<string, ManifestRecipe>(StringComparer.Ordinal);
        foreach (var group in groups)
        {
            var input = group.First();
            string? error = globalError ?? input.Error;
            if (group.Count() != 1)
            {
                // No arbitrary member of an ambiguous identity may win.
                input = new(group.Key, "ambiguous", "ambiguous", 0, 0, null, null, new(), null);
                error ??= "duplicate_identity";
            }
            if (!float.IsFinite(input.X) || !float.IsFinite(input.Y)) error ??= "invalid_position";
            if (string.IsNullOrEmpty(input.Kind)) { input = input with { Kind = "invalid-kind" }; error ??= "invalid_kind"; }
            if (input.Selection == null) error ??= "unmapped_kind";
            string? incarnation = incarnations?.GetValueOrDefault(input.Identity);
            oldEntries.TryGetValue(input.Identity, out var previous);
            var selection = input.Selection;
            if (error == null && previous != null)
            {
                if (previous.Kind != input.Kind || previous.Incarnation != incarnation ||
                    (previous.Stage != input.Stage && !(previous.Stage == "site" && input.Stage == "room")))
                    error = "identity_reuse_or_stage_mismatch";
                else if (previous.Fallback != null) error = previous.Fallback;
                else if (previous.Stage == input.Stage)
                {
                    var old = byHash[previous.RecipeHash!].Kit!.Selection;
                    if (old.Id != selection!.Id || old.Seed != selection.Seed) error = "saved_binding_mismatch";
                    else
                    {
                        // Retain original revisions, including the legacy mushroom. Only finite
                        // authoritative fixture-state transitions can select a different kit.
                        selection = old with { State = selection.State };
                    }
                }
            }
            Resolved? item = null;
            if (error == null)
            {
                if (!resolved.TryGetValue(selection!, out item))
                {
                    var kit = cache.Get(library, selection!);
                    if (!kit.Ok) item = new(null, null, kit.Error!.Code, null);
                    else
                    {
                        var frozen = Codec.Freeze(kit.Value!);
                        item = frozen.Ok ? new(kit.Value, frozen.Value!.Sha256, null,
                            emitManifest ? Codec.Json(frozen.Value) : null) : new(null, null, frozen.Error!.Code, null);
                    }
                    resolved.Add(selection!, item);
                }
                error = item!.Error;
            }
            var instance = Build(input, incarnation, item?.Kit, item?.Hash, error);
            instances.Add(instance);
            if (emitManifest && globalError == null)
            {
                // Keep a blocked identity while it remains present; do not silently heal it
                // by rerolling on the following reconciliation. Removal prunes it normally.
                manifestEntries.Add(new(input.Identity, input.Kind, input.Stage, incarnation, instance.RecipeHash, error));
                if (instance.Supported) manifestRecipes.TryAdd(item!.Hash!, new(item.Hash!, item.FrozenJson!));
            }
        }
        var result = new Projection(stamp, instances.ToImmutable(), [.. issues], instances.Where(x => x.Supported).Select(x => x.RecipeHash).Distinct().Count(), library.RevisionKey, ManifestCodec.ContractRevision);
        PresentationManifest? manifest = emitManifest && globalError == null && save.Version == 3 && save.Props != null ? new(ManifestCodec.Schema, ManifestCodec.ContractRevision,
            library.RevisionKey, stamp, manifestEntries.ToImmutable(), [.. manifestRecipes.Values.OrderBy(x => x.Hash, StringComparer.Ordinal)]) : null;
        return new(result, manifest);
    }
}
