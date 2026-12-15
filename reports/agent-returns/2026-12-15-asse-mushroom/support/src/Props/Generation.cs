using System.Buffers.Binary;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using static Fronglet.Props.Invalid;

namespace Fronglet.Props;

// One independent SplitMix64 state per field. Never touches simulation RNG.
internal struct Stream64
{
    private ulong state;
    internal Stream64(ulong seed, string name)
    {
        byte[] key = SHA256.HashData(Encoding.UTF8.GetBytes("Fronglet.Props/v1/" + name));
        state = seed ^ BinaryPrimitives.ReadUInt64LittleEndian(key);
    }

    internal ulong Next()
    {
        unchecked
        {
            ulong z = state += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }

    internal int Draw(Interval range) => range.Min + (int)(Next() % (uint)(range.Max - range.Min + 1));
}

public static class PropGenerator
{
    public static Result<Descriptor> Resolve(Preset p, Request request) => Try(() =>
    {
        Presets.Check(p);
        Presets.Match(p, request);
        Require(p.Parameters != null, "unsupported_generator", "generator", "Template only. Use Interiors.Plan for cosmetic intent.");
        Require(request.Intent == null, "intent", "intent", "Interior choices do not apply to woodland props.");
        var ranges = p.Parameters;
        int Pick(string name, Interval range) => new Stream64(request.Seed, p.Id + "/" + name).Draw(range);
        var shape = new Shape(Pick("width", ranges.Width), Pick("height", ranges.Height), Pick("depth", ranges.Depth),
            Pick("turn", ranges.Turn), Pick("slope", ranges.Slope), Pick("profile", ranges.Profile));
        return new Descriptor(1, p.Id, p.PresetVersion, p.Generator, p.GeneratorVersion, request.Seed,
            p.Footprint, p.Budget, p.Materials, shape);
    });

    public static Result<Descriptor> ReadDescriptor(string json) => Try(() =>
    {
        var d = Presets.Read<Descriptor>(json);
        Presets.CheckDescriptor(d);
        return d;
    });

    public static Result<Recipe> Generate(Descriptor descriptor) => Try(() =>
    {
        Presets.CheckDescriptor(descriptor);
        var recipe = Woodland.Build(descriptor);
        Geometry.Check(recipe);
        return recipe;
    });

    public static Result<Recipe> Validate(Recipe recipe) => Try(() =>
    {
        Require(recipe != null, "missing", "recipe", "Recipe required.");
        Presets.CheckDescriptor(recipe.Descriptor);
        Geometry.Check(recipe);
        return recipe;
    });

    // Canonical snapshot: sorted ordinal keys, ordered arrays, strings and integers only.
    public static string WriteDescriptor(Descriptor descriptor)
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            void Canonical(JsonElement e)
            {
                if (e.ValueKind == JsonValueKind.Object)
                {
                    json.WriteStartObject();
                    foreach (var p in e.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
                    {
                        json.WritePropertyName(p.Name);
                        Canonical(p.Value);
                    }
                    json.WriteEndObject();
                }
                else if (e.ValueKind == JsonValueKind.Array)
                {
                    json.WriteStartArray();
                    foreach (var item in e.EnumerateArray()) Canonical(item);
                    json.WriteEndArray();
                }
                else e.WriteTo(json);
            }
            Canonical(JsonSerializer.SerializeToElement(descriptor, Presets.Json));
        }
        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    // Hash the full recipe, including a descriptor, independent of JSON input ordering.
    public static string Hash(Recipe recipe)
    {
        using var bytes = new MemoryStream();
        using var w = new BinaryWriter(bytes, Encoding.UTF8, true);
        void Point(Vector3 v)
        {
            w.Write(Geometry.Micro(v.X));
            w.Write(Geometry.Micro(v.Y));
            w.Write(Geometry.Micro(v.Z));
        }
        w.Write("Fronglet.Props/recipe/v1");
        w.Write(WriteDescriptor(recipe.Descriptor));
        Point(recipe.Bounds.Min);
        Point(recipe.Bounds.Max);
        w.Write(recipe.Sockets.Length);
        foreach (var anchor in recipe.Sockets)
        {
            w.Write(anchor.Name);
            w.Write(anchor.Role);
            Point(anchor.Position);
        }
        w.Write(recipe.Surfaces.Length);
        foreach (var s in recipe.Surfaces)
        {
            w.Write(s.Role);
            w.Write(s.Material);
            w.Write(s.Positions.Length);
            foreach (var p in s.Positions) Point(p);
            foreach (var n in s.Normals) Point(n);
            w.Write(s.Indices.Length);
            foreach (var i in s.Indices) w.Write(i);
        }
        w.Flush();
        return Convert.ToHexStringLower(SHA256.HashData(bytes.GetBuffer().AsSpan(0, (int)bytes.Length)));
    }
}

public readonly record struct CacheStats(int Count, int Capacity, long Hits, long Misses, long Evictions);

// Owned by one generation queue. No static state. Eviction drops only the cache reference.
public sealed class RecipeCache
{
    private readonly Dictionary<string, (Recipe Value, LinkedListNode<string> Node)> entries = new(StringComparer.Ordinal);
    private readonly LinkedList<string> recent = new();
    private readonly int capacity;
    private long hits, misses, evictions;
    public CacheStats Stats => new(entries.Count, capacity, hits, misses, evictions);

    public RecipeCache(int capacity)
    {
        if (capacity is < 1 or > 128) throw new ArgumentOutOfRangeException(nameof(capacity));
        this.capacity = capacity;
    }

    public Result<Recipe> Get(Preset preset, Request request)
    {
        var resolved = PropGenerator.Resolve(preset, request);
        if (!resolved.Ok) return new(resolved.Error!);
        var key = PropGenerator.WriteDescriptor(resolved.Value!);
        if (entries.TryGetValue(key, out var item))
        {
            hits++;
            recent.Remove(item.Node);
            recent.AddFirst(item.Node);
            return new(item.Value);
        }
        misses++;
        var result = PropGenerator.Generate(resolved.Value!);
        if (!result.Ok) return result;
        if (entries.Count == capacity)
        {
            entries.Remove(recent.Last!.Value);
            recent.RemoveLast();
            evictions++;
        }
        entries.Add(key, (result.Value!, recent.AddFirst(key)));
        return result;
    }
}
