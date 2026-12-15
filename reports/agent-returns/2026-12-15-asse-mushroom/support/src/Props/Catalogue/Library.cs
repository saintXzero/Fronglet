using System.Collections.Immutable;
using System.Numerics;
using static Fronglet.Props.Invalid;

namespace Fronglet.Props.Catalogue;

// An immutable palette plus the three existing preset values. No engine or filesystem.
public sealed partial class Library
{
    private readonly ImmutableDictionary<string, Material> paint;
    private readonly ImmutableDictionary<string, Preset> nature;
    public string RevisionKey { get; }

    private Library(Swatches palette, Preset[] v1)
    {
        paint = palette.Materials.ToImmutableDictionary(m => m.Id);
        nature = v1.ToImmutableDictionary(p => p.Id);
        RevisionKey = Codec.Key(new { palette, controls = v1.OrderBy(x => x.Id, StringComparer.Ordinal) });
    }

    public static Result<Library> Open(string paletteJson, params Preset[] presets) => Try(() =>
    {
        var palette = Codec.Palette(paletteJson);
        if (!palette.Ok) throw new Invalid(palette.Error!);
        Require(presets is { Length: 3 } && presets.All(p => p != null) &&
            Registry.All.Take(3).All(b => presets.Any(p => p.Id == b.Id)), "controls","woodland","Three v1 presets required.");
        foreach (var p in presets) Presets.Check(p);
        return new Library(palette.Value!, presets);
    });

    public Result<Kit> Resolve(Selection selection, DesignIntent? intent = null) => Try(() =>
    {
        Binding b = Registry.Check(selection);
        Require(intent == null, "intent","design","Fixed layouts only.");
        Kit? value = null;
        if (b.Family == "woodland")
        {
            var resolved = PropGenerator.Resolve(nature[b.Id], new(b.Id, 1, 1, selection.Seed));
            if (!resolved.Ok) throw new Invalid(resolved.Error!);
            var generated = PropGenerator.Generate(resolved.Value!);
            if (!generated.Ok) throw new Invalid(generated.Error!);
            var r = generated.Value!;
            value = new(selection, b, r.Bounds, r.Sockets,
                [new("natural", b.Id, null, Vector3.Zero, r.Descriptor.Materials, r.Surfaces)], r.Descriptor);
        }
        else Build(selection, b, ref value);
        Require(value != null, "unsupported","generator","Binding is mapped but not generated.");
        Validate.Check(value);
        return value;
    });
    partial void Build(Selection selection, Binding b, ref Kit? value);
}

// One queue owns this cache. Account for neutral arrays, not GPU or managed overhead.
public sealed class KitCache
{
    private readonly Dictionary<(string, Selection), (Kit Kit, int Size, LinkedListNode<(string, Selection)> Node)> entries = [];
    private readonly LinkedList<(string, Selection)> order = [];
    public int Capacity { get; }
    public int ByteLimit { get; }
    public int Bytes { get; private set; }
    public int Count => entries.Count;
    public long Hits { get; private set; }
    public long Misses { get; private set; }
    public long Evictions { get; private set; }

    public KitCache(int capacity = 64, int byteLimit = 16 * 1024 * 1024)
    {
        if (capacity is < 1 or > 128 || byteLimit is < 1 or > 16777216) throw new ArgumentOutOfRangeException();
        Capacity = capacity;
        ByteLimit = byteLimit;
    }

    public Result<Kit> Get(Library library, Selection s)
    {
        var key = (library.RevisionKey, s);
        if (entries.TryGetValue(key, out var item))
        {
            Hits++;
            order.Remove(item.Node);
            order.AddFirst(item.Node);
            return new(item.Kit);
        }
        Misses++;
        var result = library.Resolve(s);
        if (!result.Ok) return result;
        int n = Codec.Measure(result.Value!.Parts).Bytes;
        if (n > ByteLimit) return result;
        while (Bytes + n > ByteLimit || Count == Capacity)
        {
            var last = order.Last!.Value;
            Bytes -= entries[last].Size;
            entries.Remove(last);
            order.RemoveLast();
            Evictions++;
        }
        entries.Add(key, (result.Value, n, order.AddFirst(key)));
        Bytes += n;
        return result;
    }
}
