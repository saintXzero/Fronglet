using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using Fronglet.Props;
using Fronglet.Props.Catalogue;
using Fronglet.Simulation;

namespace Fronglet.PropWorld;

// WorldKey is caller-owned (not a display name or seed). Incarnation is optional external
// authoritative evidence of ID reuse; Core does not currently persist such a counter.
public sealed record SourceIdentity(string WorldKey, string Domain, string Id);
public sealed record WorldStamp(string WorldKey, string Fingerprint);
public sealed record VisualState(float? Portions = null, int? Quantity = null,
    int? Delivered = null, int? Required = null, float? Work = null, float? RequiredWork = null,
    Guid? Resident = null, ImmutableArray<Guid?> SleepingSlots = default, bool FoodStock = false)
{
    public ImmutableArray<Guid?> SleepingSlots { get; init; } = SleepingSlots.IsDefault ? [] : SleepingSlots;
}
public sealed record PartIdentity(SourceIdentity Parent, string Key);
public sealed record PartView(PartIdentity Identity, Part Geometry, Vector3 Origin, float? Depth,
    Vector3? VisualTop, Rect? LogicalRect, Guid? AssignedSleeper)
{
    public float? AssignedSleeperDepth => AssignedSleeper != null && Depth is float d ? d + .1f : null;
}
public sealed record Instance(SourceIdentity Identity, string Kind, string Stage, string? Incarnation,
    Vector3 Origin, float LogicalX, float LogicalY, int? LogicalWidth, int? LogicalDepth,
    VisualState State, Kit? Kit, string? RecipeHash, ImmutableArray<PartView> Parts, string? Fallback)
{
    public bool Supported => Kit != null && Fallback == null;
    // Existing room kits are roofless, with registered partial walls/openings only.
    public bool CompleteShell => false;
    public bool HasRoof => false;
    public bool HasDoor => false;
    public bool SupportsWallFade => false;
    public bool HasRegisteredWindowOpenings => Supported && Stage == "room";
}
public sealed record Projection(WorldStamp Stamp, ImmutableArray<Instance> Instances,
    ImmutableArray<string> Issues, int UniqueKits, string LibraryRevision, string ContractRevision);

internal sealed record Input(SourceIdentity Identity, string Kind, string Stage, float X, float Y,
    int? Width, int? Depth, VisualState State, Selection? Selection, string? Error = null);

// One caller-owned, serial projection queue. No world reference, I/O, inference or renderer.
public sealed partial class WorldBridge
{
    private readonly Library library;
    private readonly KitCache cache;
    public WorldBridge(Library library, int capacity = 64, int byteLimit = 16 * 1024 * 1024)
    {
        this.library = library ?? throw new ArgumentNullException(nameof(library));
        cache = new KitCache(capacity, byteLimit);
    }
    public (int Count, int Capacity, int Bytes, int ByteLimit, long Hits, long Misses, long Evictions) CacheStats =>
        (cache.Count, cache.Capacity, cache.Bytes, cache.ByteLimit, cache.Hits, cache.Misses, cache.Evictions);

    private static SourceIdentity Identity(WorldStamp stamp, string domain, Guid id) =>
        new(stamp.WorldKey, domain, id.ToString("N"));
    private static SourceIdentity Identity(WorldStamp stamp, string domain, int id) =>
        new(stamp.WorldKey, domain, id.ToString(CultureInfo.InvariantCulture));
    public static ulong WoodlandSeed(SourceIdentity identity, string binding)
    {
        // JSON array frames each field; no randomized GetHashCode, positions or simulation RNG.
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(Codec.Json(new[] {
            "Fronglet.PropWorld/woodland/v1", identity.WorldKey, identity.Domain, identity.Id, binding })));
        return Registry.Seeds[(int)(BinaryPrimitives.ReadUInt64LittleEndian(digest) % (ulong)Registry.Seeds.Length)];
    }
    private static Selection? Item(string kind) => kind == "mushroom" ? Selection.MushroomV2() :
        ItemCatalog.Kinds.Contains(kind, StringComparer.Ordinal) ? Selection.For("item." + kind) : null;

    private static IEnumerable<Input> Inputs(WorldSave save, WorldStamp stamp, List<string> issues)
    {
        if (save.Props == null) issues.Add("props_missing: project a Core-restored snapshot for legacy generated props; no invented identities");
        foreach (var p in save.Props ?? [])
        {
            var id = Identity(stamp, "prop", p.Id);
            string? binding = p.Kind switch { "tree" => "small-deciduous", "rock" => "fieldstone", "bush" => "leafy", _ => null };
            yield return new(id, p.Kind, "prop", p.X, p.Y, 20, 20, new(),
                binding == null ? null : Selection.For(binding, WoodlandSeed(id, binding)),
                p.Id == Guid.Empty ? "invalid_identity" : null);
        }
        foreach (var f in save.Foods)
        {
            if (f.Portions == 0) continue;
            yield return new(Identity(stamp, "food", f.Id), f.Kind, "food", f.X, f.Y, null, null,
                new(Portions: f.Portions), ItemCatalog.IsFood(f.Kind) ? Item(f.Kind) : null,
                f.Id < 0 || !float.IsFinite(f.Portions) || f.Portions < 0 || f.Portions > 100 ? "invalid_food" : null);
        }
        foreach (var d in (save.Version >= 3 ? save.Economy?.DroppedItems : null) ?? [])
        {
            if (d.Quantity == 0) continue;
            yield return new(Identity(stamp, "drop", d.Id), d.Kind, "drop", d.X, d.Y, null, null,
                new(Quantity: d.Quantity), Item(d.Kind), d.Id == Guid.Empty || d.Quantity < 0 || (Item(d.Kind) != null && d.Quantity > ItemCatalog.StackLimit(d.Kind)) ? "invalid_drop" : null);
        }
        foreach (var room in Rooms(save, stamp)) yield return room;
    }

    private static ImmutableArray<PartView> Views(Input input, Kit kit, Vector3 origin)
    {
        var result = ImmutableArray.CreateBuilder<PartView>();
        var room = Registry.Rooms.FirstOrDefault(r => r.Kind == input.Kind && input.Stage == "room");
        float baseDepth = input.X + input.Y - 20;
        foreach (var part in kit.Parts)
        {
            var piece = part.Index is int index ? room?.Pieces.Single(p => p.Index == index) : null;
            float? depth = null;
            Guid? sleeper = null;
            if (piece != null)
            {
                depth = baseDepth + piece.Rect.X + piece.Rect.Z + piece.Rect.Width + piece.Rect.Depth;
                if (piece.Detail == "bed") sleeper = input.State.Resident;
                else if (piece.Detail.StartsWith("bed", StringComparison.Ordinal)) sleeper = input.State.SleepingSlots[piece.Index];
            }
            else if (input.Stage == "room") depth = part.Name == "trim" ? baseDepth + 120 + .1f : baseDepth - 1;
            else if (input.Stage == "prop") depth = input.X + input.Y;
            // Part.Offset is included here exactly once. Draw only these views, never the whole kit again.
            result.Add(new(new(input.Identity, part.Index is int i ? "slot/" + i.ToString(CultureInfo.InvariantCulture) : "part/" + part.Name),
                part, origin + part.Offset, depth, piece == null ? null : origin + piece.Top, piece?.Rect, sleeper));
        }
        return result.ToImmutable();
    }

    private static Vector3 Origin(Input input) => input.Identity.Domain == "building" ?
        Registry.BuildingOrigin(new(input.X, input.Y)) : Registry.Local(input.X, 0, input.Y);
    private static Instance Build(Input input, string? incarnation, Kit? kit, string? hash, string? error)
    {
        var origin = float.IsFinite(input.X) && float.IsFinite(input.Y) ? Origin(input) : Vector3.Zero;
        return new(input.Identity, input.Kind, input.Stage, incarnation, origin, input.X, input.Y,
            input.Width, input.Depth, input.State, kit, hash, kit == null ? [] : Views(input, kit, origin), error);
    }

    public Projection Project(WorldSave save, WorldStamp stamp) => ProjectInternal(save, stamp, null, null, null, false).Projection;
}
