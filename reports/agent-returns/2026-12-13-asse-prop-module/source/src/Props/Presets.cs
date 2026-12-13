using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using static Fronglet.Props.Invalid;

namespace Fronglet.Props;

public static class Presets
{
    internal static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 16
    };

    // Generator v1 hard limits. Human-edited data can narrow them, never raise them.
    internal sealed record Spec(string Generator, string[] Roles, string[] Materials, int Vertices, int Triangles);
    internal static Spec Lookup(string id) => id switch
    {
        "small-deciduous" => new("tree", ["trunk", "canopy"], ["hazel", "laurel", "leaf"], 3600, 1500),
        "fieldstone" => new("stone", ["stone"], ["slate", "flint"], 384, 128),
        "leafy" => new("bush", ["bush"], ["myrtle", "sage"], 1500, 600),
        "house" => new("building", ["bed", "chest"], [], 0, 0),
        "shop" => new("building", ["counter", "shelf"], [], 0, 0),
        "restaurant" => new("building", ["counter", "table"], [], 0, 0),
        _ => throw new Invalid(new("unknown_id", "presetId", "No such preset in the v1 catalog."))
    };

    internal static T Read<T>(string text) where T : class
    {
        Require(text is { Length: > 0 and <= 32768 }, "length", "json", "Expected 1..32768 characters.");
        try
        {
            var value = JsonSerializer.Deserialize<T>(text, Json);
            Require(value != null, "malformed", "$", "A JSON object is required.");
            return value;
        }
        catch (JsonException ex)
        {
            throw new Invalid(new("malformed", ex.Path ?? "$", "Check required fields, types, finite numbers and duplicate or unknown keys."));
        }
    }

    public static Result<Preset> Parse(string json) => Try(() => Check(Read<Preset>(json)));
    public static string Write(Preset preset) => JsonSerializer.Serialize(preset, Json);

    public static Result<Preset> Load(string path) => Try(() =>
    {
        try
        {
            using var file = File.OpenRead(path);
            Require(file.Length is > 0 and <= 32768, "length", "file", "Preset exceeds 32 KiB or is empty.");
            using var reader = new StreamReader(file, new UTF8Encoding(false, true), false);
            return Check(Read<Preset>(reader.ReadToEnd()));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw new Invalid(new("file", "path", "Expected a readable UTF-8 preset file."));
        }
    });

    internal static void Versions(int schema, int preset, int generator)
    {
        Require(schema == 1, "schema", "schemaVersion", "Expected schema 1.");
        Require(preset == 1, "preset_version", "presetVersion", "Expected preset version 1.");
        Require(generator == 1, "generator_version", "generatorVersion", "Expected generator version 1.");
    }

    internal static void Match(Preset p, Request request)
    {
        Require(request != null && request.PresetId == p.Id, "unknown_id", "request", "Preset ID mismatch.");
        Versions(1, request.PresetVersion, request.GeneratorVersion);
    }

    internal static Preset Check(Preset p)
    {
        Require(p != null, "missing", "preset", "Preset is required.");
        Versions(p.SchemaVersion, p.PresetVersion, p.GeneratorVersion);
        var spec = Lookup(p.Id);
        bool future = spec.Generator == "building";
        Require(p.Generator == spec.Generator, "generator", "generator", "Unsupported generator for this preset.");
        Require(p.Status == (future ? "template-only" : "ready") && p.Units == "simulation" &&
            p.Origin == (future ? "floor-corner" : "ground-center"), "contract", "origin", "Status, units or origin mismatch.");
        Require(!p.Roles.IsDefault && p.Roles.SequenceEqual(spec.Roles), "roles", "roles", "Required roles changed.");
        if (future)
        {
            Require(p.Parameters == null && p.Footprint == new Footprint(60, 60) &&
                p.Budget == new Budget(0, 0, 0) && !p.Materials.IsDefault && p.Materials.Length == 0,
                "template", "budget", "Building templates do not emit meshes.");
            Interiors.CheckTemplate(p.Id, p.Template);
        }
        else
        {
            Require(p.Parameters != null && p.Template == null, "parameters", "parameters", "Shape ranges required.");
            CheckLive(spec, p.Footprint, p.Budget, p.Materials);
            ShapeLimits(p.Parameters);
        }
        return p;
    }

    internal static void CheckLive(Spec spec, Footprint footprint, Budget b, ImmutableArray<Material> materials)
    {
        Require(spec.Generator != "building", "unsupported_generator", "generator", "Template only. No building mesh generator.");
        Require(footprint == new Footprint(Space.PlotSize, Space.PlotSize), "footprint", "footprint", "Expected one logical plot.");
        Require(b is { Vertices: > 0, Triangles: > 0 } && b.Vertices <= spec.Vertices && b.Triangles <= spec.Triangles &&
            b.Materials == spec.Materials.Length, "budget", "budget", "Invalid v1 budget.");
        Require(!materials.IsDefault && materials.Length == b.Materials, "material", "materials", "Incorrect palette size.");
        for (int i = 0; i < materials.Length; i++)
        {
            var m = materials[i];
            Require(m != null && m.Id == spec.Materials[i] && m.Color is { Length: 7 } &&
                m.Color[0] == '#' && m.Color.Skip(1).All(char.IsAsciiHexDigit) &&
                m.RoughnessPermille is >= 750 and <= 1000, "material", $"materials[{i}]", "Expected the named matte RGB material.");
        }
    }

    internal static void ShapeLimits(ShapeRanges r)
    {
        static void Bound(string field, Interval v, int lo, int hi) =>
            Require(v != null && v.Min >= lo && v.Min <= v.Max && v.Max <= hi, "range", field, $"Expected {lo}..{hi}.");
        Bound("width", r.Width, 720, 1000);
        Bound("height", r.Height, 700, 1040);
        Bound("depth", r.Depth, 720, 1000);
        Bound("turn", r.Turn, -180, 180);
        Bound("slope", r.Slope, -100, 100);
        Bound("profile", r.Profile, 0, 2);
    }

    internal static void CheckDescriptor(Descriptor d)
    {
        Require(d != null, "missing", "descriptor", "Descriptor required.");
        Versions(d.SchemaVersion, d.PresetVersion, d.GeneratorVersion);
        var spec = Lookup(d.PresetId);
        Require(d.Generator == spec.Generator, "generator", "generator", "Wrong generator for preset.");
        CheckLive(spec, d.Footprint, d.Budget, d.Materials);
        var s = d.Choices;
        Require(s != null, "parameters", "choices", "Resolved choices required.");
        static Interval Fixed(int v) => new(v, v);
        ShapeLimits(new(Fixed(s.Width), Fixed(s.Height), Fixed(s.Depth), Fixed(s.Turn), Fixed(s.Slope), Fixed(s.Profile)));
    }
}
