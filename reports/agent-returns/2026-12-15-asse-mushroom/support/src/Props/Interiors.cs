using System.Collections.Immutable;
using System.Text.Json;
using static Fronglet.Props.Invalid;

namespace Fronglet.Props;

/// <summary>Cosmetic proposals only. No mesh, pathfinding, occupancy or job assignment.</summary>
public static class Interiors
{
    // Bed and chest come from the pinned roofless house. Future templates have
    // provisional review fixtures, never aliases for actual simulation buildings.
    private static Anchor[] Protected(string id) => id switch
    {
        "house" => [
            new("bed", new(8, 8, 30, 17), "sleep", 23, 6.698027926132379m, 16.5m),
            new("chest", new(45, 43, 10, 10), "chest", 50, 9.568611323046257m, 48)
        ],
        "shop" or "restaurant" => [
            new("counter", new(10, 10, 26, 15), "work", 23, 0, 25),
            new(id == "shop" ? "shelf" : "table", new(45, 43, 10, 10), "serve", 50, 0, 43)
        ],
        _ => throw new Invalid(new("not_template", "presetId", "No interior template."))
    };

    // Connected reserved floor strips from the two open front edges to both roles.
    private static readonly Rect[] Routes =
        [new(30, 25, 14, 35), new(16, 25, 14, 8), new(40, 33, 20, 10), new(42, 53, 18, 7), new(55, 42, 5, 18)];

    private static void Ids(ImmutableArray<string> ids, string[] allowed, string field)
    {
        Require(!ids.IsDefaultOrEmpty && ids.Length <= allowed.Length && ids.Distinct().Count() == ids.Length &&
            ids.All(id => allowed.Contains(id)), "invalid_id", field, "Expected distinct allowlisted IDs.");
    }

    internal static void CheckTemplate(string id, Template? t)
    {
        Require(t != null && !t.Anchors.IsDefault && t.Anchors.SequenceEqual(Protected(id)),
            "anchors", "template.anchors", "Required furniture or socket changed.");
        Require(!t.Clearances.IsDefault && t.Clearances.SequenceEqual(Routes),
            "access", "template.clearances", "Protected circulation changed.");
        Ids(t.Palettes, ["moss", "clay", "oat"], "palettes");
        Ids(t.Decorations, ["fern", "basket", "vase"], "decorations");
        Require(t.MaxDecorations is >= 0 and <= 2 && !t.Slots.IsDefaultOrEmpty && t.Slots.Length <= 4 &&
            t.Slots.All(s => s != null), "budget", "slots", "Expected 1..4 slots and at most two decorations.");
        string[] names = t.Slots.Select(s => s.Id).ToArray();
        Ids([.. names], ["west", "alcove", "corner", "window"], "slots");
        foreach (var s in t.Slots)
        {
            var a = s.Area;
            Require(a != null && a.Inside(57) && a.X >= 3 && a.Z >= 3 && a.Width <= 10 && a.Depth <= 10,
                "bounds", s.Id, "Slot crosses wall margin or size limit.");
            Require(!Routes.Any(a.Intersects), "blocked_access", s.Id, "Slot blocks a protected path.");
            Require(!t.Anchors.Any(r => a.Intersects(r.Occupied)), "overlap", s.Id, "Slot overlaps required furniture.");
        }
        Require(!t.Layouts.IsDefaultOrEmpty && t.Layouts.Length <= 2 && t.Layouts.All(x => x != null),
            "layout", "layouts", "Expected one or two cosmetic layouts.");
        Ids([.. t.Layouts.Select(l => l.Id)], ["quiet", "bright"], "layouts");
        foreach (var l in t.Layouts) Ids(l.Slots, names, l.Id);
    }

    public static Result<InteriorRecipe> Plan(Preset p, Request request) => Try(() =>
    {
        Presets.Check(p);
        Presets.Match(p, request);
        Require(p.Template != null, "not_template", "template", "No interior support for props.");
        return Resolve(p.Id, request.Seed, p.Template, request.Intent);
    });

    private static InteriorRecipe Resolve(string id, ulong seed, Template t, DesignIntent? intent)
    {
        var design = intent ?? new DesignIntent(t.Palettes[0], t.Layouts[0].Id, []);
        Require(t.Palettes.Contains(design.PaletteId), "palette", "paletteId", "Unknown palette.");
        var layout = t.Layouts.FirstOrDefault(l => l.Id == design.LayoutId);
        Require(layout != null, "layout", "layoutId", "Unknown layout.");
        Require(!design.Decorations.IsDefault && design.Decorations.Length <= t.MaxDecorations,
            "budget", "decorations", "Too many decorations.");
        var placed = new List<Placement>();
        foreach (var d in design.Decorations)
        {
            Require(d != null && t.Decorations.Contains(d.Item) && layout.Slots.Contains(d.Slot),
                "invalid_id", "decoration", "Unknown item or unavailable slot.");
            Rect area = t.Slots.Single(s => s.Id == d.Slot).Area;
            Require(!placed.Any(x => x.Area.Intersects(area)), "overlap", d.Slot, "Decorations overlap.");
            placed.Add(new(d.Slot, d.Item, area));
        }
        return new(1, id, 1, 1, seed, new(60, 60), t, design.PaletteId, design.LayoutId,
            [.. placed.OrderBy(d => d.Slot, StringComparer.Ordinal)]);
    }

    public static string Write(InteriorRecipe recipe) => JsonSerializer.Serialize(recipe, Presets.Json);

    // Revalidate the frozen, bounded template and the recorded placements without loading today's preset.
    public static Result<InteriorRecipe> Restore(string json) => Try(() =>
    {
        var r = Presets.Read<InteriorRecipe>(json);
        Presets.Versions(r.SchemaVersion, r.PresetVersion, r.GeneratorVersion);
        CheckTemplate(r.PresetId, r.Template);
        Require(r.Footprint == new Footprint(60, 60) && !r.Decorations.IsDefault &&
            r.Decorations.Length <= 2 && r.Decorations.All(d => d != null),
            "snapshot", "decorations", "Invalid interior snapshot.");
        var intent = new DesignIntent(r.PaletteId, r.LayoutId, [.. r.Decorations.Select(d => new Decoration(d.Slot, d.Item))]);
        var restored = Resolve(r.PresetId, r.Seed, r.Template, intent);
        Require(r.Decorations.SequenceEqual(restored.Decorations), "snapshot", "placements", "Slot geometry changed.");
        return restored;
    });
}
