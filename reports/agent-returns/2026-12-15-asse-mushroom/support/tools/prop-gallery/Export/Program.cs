using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using Fronglet.Props;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var seeds = new List<ulong>();
if (args.Length is < 2 or > 5) return Usage();
foreach (var value in args.Skip(1))
{
    if (!ulong.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var seed) || seeds.Contains(seed))
        return Usage();
    seeds.Add(seed);
}
var root = Path.GetFullPath(args[0]);
Directory.CreateDirectory(root);
var cache = new RecipeCache(12);
var rows = new List<object>();
var files = new[] { "trees/small-deciduous.v1.json", "stones/fieldstone.v1.json", "bushes/leafy.v1.json" };
foreach (var file in files)
{
    var loaded = Presets.Load(Path.Combine("assets/props/presets", file));
    if (!loaded.Ok) return Fail(loaded.Error!);
    var preset = loaded.Value!;
    if (Path.GetFileName(file) != $"{preset.Id}.v1.json") return Fail(new("id", file, "ID and file differ."));
    foreach (var seed in seeds)
    {
        var request = new Request(preset.Id, 1, 1, seed);
        var result = cache.Get(preset, request);
        if (!result.Ok) return Fail(result.Error!);
        Recipe recipe = result.Value!;
        var bytes = Glb.Encode(recipe);
        string stem = $"{preset.Id}-{seed}";
        File.WriteAllBytes(Path.Combine(root, stem + ".glb"), bytes);
        File.WriteAllText(Path.Combine(root, stem + ".json"), PropGenerator.WriteDescriptor(recipe.Descriptor) + "\n");
        rows.Add(new
        {
            id = preset.Id,
            seed = seed.ToString(CultureInfo.InvariantCulture),
            file = stem + ".glb",
            descriptor = stem + ".json",
            hash = PropGenerator.Hash(recipe),
            glbSha256 = Convert.ToHexStringLower(SHA256.HashData(bytes)),
            glbBytes = bytes.Length,
            min = Xyz(recipe.Bounds.Min),
            max = Xyz(recipe.Bounds.Max),
            sockets = recipe.Sockets.Select(s => new { s.Name, s.Role, position = Xyz(s.Position) }),
            recipe.Vertices,
            recipe.Triangles,
            recipe.AttributeBytes,
            recipe.IndexBytes,
            surfaces = recipe.Surfaces.Length,
            materials = recipe.Descriptor.Materials
        });
    }
}
var options = new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
File.WriteAllText(Path.Combine(root, "catalog.json"), JsonSerializer.Serialize(new
{
    schemaVersion = 1,
    columns = seeds.Count,
    rows,
    cache = cache.Stats
}, options) + "\n");
Console.WriteLine($"Exported {rows.Count} woodland recipes and GLBs to {root}");
return 0;

static float[] Xyz(Vector3 v) => [v.X, v.Y, v.Z];
static int Fail(Problem problem)
{
    Console.Error.WriteLine(JsonSerializer.Serialize(problem));
    return 1;
}
static int Usage()
{
    Console.Error.WriteLine("From the repository root, supply OUTPUT_DIRECTORY and one to four distinct unsigned 64-bit seeds.");
    return 2;
}
