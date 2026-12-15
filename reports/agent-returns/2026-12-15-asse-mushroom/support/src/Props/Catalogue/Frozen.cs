using System.Collections.Immutable;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using static Fronglet.Props.Invalid;

namespace Fronglet.Props.Catalogue;

public sealed record Swatches(int SchemaVersion, int Revision, ImmutableArray<Material> Materials);
public sealed record Part(string Name, string Id, int? Index, Vector3 Offset, ImmutableArray<Material> Materials,
    ImmutableArray<Surface> Surfaces);
public sealed record Kit(Selection Selection, Binding Binding, Bounds Bounds, ImmutableArray<Socket> Sockets,
    ImmutableArray<Part> Parts, Descriptor? Woodland);
public sealed record Frozen(string Sha256, Kit Kit);
public readonly record struct Cost(int Vertices, int Triangles, int Surfaces, int Materials, int Bytes);

public static class Codec
{
    private sealed class Triple : JsonConverter<Vector3>
    {
        public override Vector3 Read(ref Utf8JsonReader r, Type type, JsonSerializerOptions options)
        {
            if (r.TokenType != JsonTokenType.StartArray) throw new JsonException();
            static float Float(ref Utf8JsonReader reader)
            {
                if (!reader.Read() || reader.TokenType != JsonTokenType.Number || !reader.TryGetSingle(out var n)
                    || !float.IsFinite(n)) throw new JsonException();
                return n;
            }
            Vector3 p = new(Float(ref r), Float(ref r), Float(ref r));
            if (!r.Read() || r.TokenType != JsonTokenType.EndArray) throw new JsonException();
            return p;
        }
        public override void Write(Utf8JsonWriter w, Vector3 p, JsonSerializerOptions options)
        {
            w.WriteStartArray(); w.WriteNumberValue(p.X); w.WriteNumberValue(p.Y); w.WriteNumberValue(p.Z); w.WriteEndArray();
        }
    }

    private static readonly JsonSerializerOptions Options = new(Presets.Json)
    {
        Converters = { new Triple() }
    };
    public static string Json<T>(T value) => JsonSerializer.Serialize(value, Options);
    public static string Key<T>(T value) => Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value, Options)));
    public static string PaintKey(Material m) => Key(new { m.Color, m.RoughnessPermille, model = "srgb-pbr-opaque-single-sided-metal0-noEmission-noMaps-v1" });
    public static string ShapeKey(Part p) => Key(p.Surfaces.Select(s => new { s.Positions, s.Normals, s.Indices }));
    public static string RenderKey(Part p) => Key(new
    {
        format = "p3f-n3f-u16-v1", geometry = ShapeKey(p),
        shading = p.Surfaces.Select(s => PaintKey(p.Materials[s.Material]))
    });
    public static Cost Measure(IEnumerable<Part> source)
    {
        var surfaces = source.SelectMany(x => x.Surfaces).ToArray();
        int v = surfaces.Sum(x => x.Positions.Length), t = surfaces.Sum(x => x.Indices.Length / 3);
        return new(v, t, surfaces.Length, source.SelectMany(x => x.Materials).Distinct().Count(), 24 * v + 6 * t);
    }
    internal static T Read<T>(string text, int limit) where T : class
    {
        Require(text != null && text.Length > 0 && text.Length <= limit, "length","json","Missing or oversized payload.");
        try { return JsonSerializer.Deserialize<T>(text, Options) ?? throw new JsonException(); }
        catch (JsonException ex) { throw new Invalid(new("malformed", ex.Path ?? "$", "Invalid typed data or unsupported fields.")); }
    }
    public static Result<Swatches> Palette(string json) => Try(() =>
    {
        var p = Read<Swatches>(json, 8192);
        Require(p.SchemaVersion == 2 && p.Revision == 1, "version","swatches","Unsupported palette revision.");
        Require(!p.Materials.IsDefault && p.Materials.Length == Registry.PaintIds.Length, "palette","materials","Wrong palette size.");
        for (int i = 0; i < p.Materials.Length; i++)
        {
            var m = p.Materials[i];
            Validate.Paint(m);
            Require(m.Id == Registry.PaintIds[i], "palette","materials","Unexpected swatch or order.");
        }
        return p;
    });
    public static Result<Kit> Restore(string json) => Try(() =>
    {
        var f = Read<Frozen>(json, 1_500_000);
        Validate.Check(f.Kit);
        Require(Key(f.Kit) == f.Sha256, "digest","sha256","Frozen content changed.");
        return f.Kit;
    });
    public static Result<Frozen> Freeze(Kit kit) => Try(() =>
    {
        Validate.Check(kit);
        return new Frozen(Key(kit), kit);
    });
}

internal static partial class Validate
{
    private static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
    internal static void Paint(Material m) => Require(m != null && m.Color is { Length: 7 } &&
        m.Color[0] == '#' && m.Color.Skip(1).All(char.IsAsciiHexDigit) && m.RoughnessPermille is >= 750 and <= 1000,
        "material","paint","Expected matte #RRGGBB.");
    internal static Bounds Measure(IEnumerable<Part> parts)
    {
        var lo = new Vector3(float.PositiveInfinity);
        var hi = new Vector3(float.NegativeInfinity);
        foreach (var p in parts)
        foreach (var s in p.Surfaces)
        foreach (var v in s.Positions)
        {
            lo = Vector3.Min(lo, v + p.Offset);
            hi = Vector3.Max(hi, v + p.Offset);
        }
        return new(lo, hi);
    }

    private static void Mesh(Surface s, int material)
    {
        Require(s != null && s.Material == material && !string.IsNullOrEmpty(s.Role) && !s.Positions.IsDefaultOrEmpty &&
            s.Positions.Length <= 8192 && !s.Normals.IsDefault && s.Positions.Length == s.Normals.Length &&
            !s.Indices.IsDefaultOrEmpty && s.Indices.Length <= 24000 && s.Indices.Length % 3 == 0,
            "surface","mesh","Bad surface reference or counts.");
        var used = new bool[s.Positions.Length];
        for (int i = 0; i < s.Positions.Length; i++)
        {
            var n = s.Normals[i];
            Require(Finite(s.Positions[i]) && s.Positions[i].LengthSquared() <= 2 && Finite(n) &&
                Math.Abs(n.LengthSquared() - 1) < .00002f, "attribute","mesh","Invalid position or normal.");
        }
        for (int i = 0; i < s.Indices.Length; i += 3)
        {
            int a = s.Indices[i], b = s.Indices[i+1], c = s.Indices[i+2];
            Require(Math.Max(a, Math.Max(b, c)) < used.Length, "index","mesh","Index out of range.");
            used[a] = used[b] = used[c] = true;
            var face = Vector3.Cross(s.Positions[b] - s.Positions[a], s.Positions[c] - s.Positions[a]);
            Require(face.LengthSquared() > 1e-20f && Vector3.Dot(face, s.Normals[a]) > 0 &&
                Vector3.Dot(face, s.Normals[b]) > 0 && Vector3.Dot(face, s.Normals[c]) > 0,
                "winding","mesh","Degenerate or inverted face.");
        }
        Require(used.All(x => x), "index","mesh","Orphaned vertex.");
    }

    internal static void Check(Kit k)
    {
        Require(k != null, "kit","snapshot","Missing kit.");
        var b = Registry.Check(k.Selection);
        Require(b == k.Binding, "binding","snapshot","Binding or target changed.");
        Require(!k.Parts.IsDefault && k.Parts.Length is > 0 and <= 16 && !k.Sockets.IsDefault &&
            k.Sockets.Length is > 0 and <= 20, "count","snapshot","Wrong part or socket count.");
        var names = new HashSet<string>();
        foreach (var p in k.Parts)
        {
            Require(p != null && !string.IsNullOrEmpty(p.Name) && names.Add(p.Name) && Finite(p.Offset) &&
                !p.Materials.IsDefaultOrEmpty && p.Materials.Length <= 8 && !p.Surfaces.IsDefault &&
                p.Surfaces.Length == p.Materials.Length, "part","snapshot","Bad name, transform or surface count.");
            for (int i = 0; i < p.Materials.Length; i++)
            {
                Paint(p.Materials[i]);
                Mesh(p.Surfaces[i], i);
            }
        }
        Require(Measure(k.Parts) == k.Bounds && k.Sockets.All(x => Finite(x.Position)) &&
            k.Sockets.Select(x => x.Name).Distinct().Count() == k.Sockets.Length, "bounds","snapshot","Bounds or registration invalid.");
        if (b.Family == "woodland")
        {
            var part = k.Parts[0];
            Require(k.Woodland != null && k.Woodland.PresetId == b.Id && k.Woodland.Seed == k.Selection.Seed &&
                k.Parts.Length == 1 && part.Id == b.Id && part.Name == "natural" && part.Offset == Vector3.Zero &&
                part.Index == null && part.Materials.SequenceEqual(k.Woodland.Materials),
                "woodland","descriptor","Wrong woodland control.");
            Presets.CheckDescriptor(k.Woodland);
            Geometry.Check(new(k.Woodland, k.Bounds, k.Sockets, part.Surfaces));
        }
        else
        {
            Require(k.Woodland == null && k.Parts.SelectMany(p => p.Materials).All(m => Registry.PaintIds.Contains(m.Id)),
                "palette","kit","Unrecognized paint.");
            bool supported = false;
            Authored(k, ref supported);
            Require(supported, "unsupported","kit","No generator registered.");
        }
    }
    static partial void Authored(Kit kit, ref bool supported);
}
