using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
using Fronglet.Props;
using static Fronglet.Props.PropGenerator;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
int checks = 0;
void Check(bool ok, string name)
{
    if (!ok) throw new Exception("FAIL " + name);
    checks++;
}
T Good<T>(Result<T> r) where T : class => r.Value ?? throw new Exception($"FAIL {r.Error}");
void Bad<T>(Result<T> r, string code) where T : class =>
    Check(!r.Ok && r.Error?.Code == code && r.Value == null, $"expected {code}, received {r.Error}");

string directory = "assets/props/presets";
var catalog = Directory.EnumerateFiles(directory, "*.json", SearchOption.AllDirectories)
    .Order(StringComparer.Ordinal).Select(f => Good(Presets.Load(f))).ToDictionary(p => p.Id);
Check(catalog.Count == 6, "six shipped presets");
var tree = catalog["small-deciduous"];
var bush = catalog["leafy"];
var stone = catalog["fieldstone"];
var house = catalog["house"];
Request Req(Preset p, ulong seed = 1, DesignIntent? intent = null) => new(p.Id, 1, 1, seed, intent);
Descriptor ResolveOne(Preset p, ulong seed) => Good(Resolve(p, Req(p, seed)));
Recipe Make(Preset p, ulong seed) => Good(Generate(ResolveOne(p, seed)));

foreach (var p in catalog.Values)
{
    var json = Presets.Write(p);
    Check(Presets.Write(Good(Presets.Parse(json))) == json, "preset round trip " + p.Id);
}
Check(Vector3.Distance(Space.FromPlot(60, -20, .09f), new(.6f, .09f, -.2f)) < 1e-6f, "X/Y mapping and elevation");
string raw = Presets.Write(tree);
Bad(Presets.Parse(raw.Replace("\"schemaVersion\":1", "\"schemaVersion\":1,\"schemaVersion\":2")), "malformed");
Bad(Presets.Parse(raw.Replace("\"schemaVersion\":1", "\"schemaVersion\":2")), "schema");
Bad(Presets.Parse(raw.Replace("small-deciduous", "../house")), "unknown_id");
Bad(Presets.Parse(raw.Replace("\"tree\"", "\"vine\"")), "generator");
Bad(Presets.Parse(raw.Replace("844", "1e9999")), "malformed");
Bad(Presets.Parse(raw.Replace("844", "NaN")), "malformed");
Bad(Presets.Parse(raw.Replace("844", "1001")), "range");
Bad(Presets.Parse(raw.Replace("1500", "1501")), "budget");
Bad(Presets.Parse(raw.Replace("#956543", "invalid")), "material");
Bad(Presets.Parse(raw.Replace("900", "699")), "material");
Bad(Presets.Parse(raw.Replace("canopy", "chest")), "roles");
Bad(Presets.Parse(raw.Replace("\"schemaVersion\"", "\"untrusted\"")), "malformed");
Bad(Presets.Parse("null"), "malformed");
Bad(Presets.Parse("{"), "malformed");
Bad(Presets.Parse(new string(' ', 33000)), "length");
Bad(Presets.Load("no-such-preset.json"), "file");
Bad(Resolve(tree, Req(stone)), "unknown_id");
Bad(Resolve(tree, Req(tree) with { PresetVersion = 2 }), "preset_version");
Bad(Resolve(tree, Req(tree) with { GeneratorVersion = 2 }), "generator_version");
Bad(Resolve(tree, Req(tree, 9, new("clay", "bright", []))), "intent");
Console.WriteLine("PASS presets, units, schema, version and malformed input checks");

var fixedShape = ResolveOne(tree, 1);
Check(fixedShape.Choices == new Shape(996, 903, 991, 18, 73, 0), "named SplitMix64 stream fixture");
var descriptor = WriteDescriptor(fixedShape);
var reversed = new JsonObject();
foreach (var kv in JsonNode.Parse(descriptor)!.AsObject().Reverse()) reversed.Add(kv.Key, kv.Value!.DeepClone());
Check(WriteDescriptor(Good(ReadDescriptor(reversed.ToJsonString()))) == descriptor, "canonical property order");
Bad(ReadDescriptor(descriptor.Replace("\"generatorVersion\":1", "\"generatorVersion\":42")), "generator_version");
Bad(ReadDescriptor(descriptor.Replace("\"presetVersion\":1", "\"presetVersion\":0")), "preset_version");
Bad(ReadDescriptor(descriptor.Replace("\"profile\":0", "\"profile\":-1")), "range");
var altered = tree with { Parameters = tree.Parameters! with { Width = new(750, 750) } };
var changed = ResolveOne(altered, 1);
Check(changed.Choices == fixedShape.Choices with { Width = 750 }, "independent substreams");
var repainted = tree with { Materials = tree.Materials.SetItem(0, tree.Materials[0] with { Color = "#885532" }) };
var original = Make(tree, 1);
string pinnedHash = Hash(original);
Check(pinnedHash != Hash(Make(altered, 1)) && pinnedHash != Hash(Make(repainted, 1)), "changed inputs change output");
Check(pinnedHash == Hash(Good(Generate(Good(ReadDescriptor(descriptor))))), "frozen descriptor survives edits");
var custom = Good(Generate(changed with { Seed = 0 }));
Check(custom.Surfaces[0].Positions.SequenceEqual(Make(altered, 1).Surfaces[0].Positions), "restore never rerolls choices");
Check(Good(ReadDescriptor(WriteDescriptor(ResolveOne(tree, ulong.MaxValue)))).Seed == ulong.MaxValue, "full 64-bit seed");

var fixtures = new Dictionary<string, string>
{
    ["small-deciduous"] = "6a65d0eb97429cd2223c06d4dac8ee68afe56d757f9b495e8149988b8d110d9e",
    ["fieldstone"] = "c6834422d04aa0e2f0bc8c9da6525ada16abd0554c7197ccb39b1a7a77ceb8d6",
    ["leafy"] = "5674f51ff9a5a39ad1fa8410b6c751e4e80eb9f6211680474309c31b649b2fe6"
};
var expectedOrder = new Dictionary<(string, ulong), string>();
foreach (var p in new[] { tree, bush, stone })
{
    Check(Hash(Make(p, 1)) == fixtures[p.Id], "v1 recipe fixture " + p.Id);
    foreach (ulong seed in new ulong[] { 1, 2, 42, 995, ulong.MaxValue })
        expectedOrder[(p.Id, seed)] = Hash(Make(p, seed));
}
foreach (var ((id, seed), hash) in expectedOrder.Reverse())
{
    Make(stone, seed ^ 1777);
    var restored = Good(Generate(Good(ReadDescriptor(WriteDescriptor(ResolveOne(catalog[id], seed))))));
    Check(Hash(restored) == hash, "reverse order and intervening work");
}
Console.WriteLine("PASS pinned stream and recipe fixtures, order independence, frozen replay after edits");

var s = original.Surfaces[0];
Result<Recipe> Mutant(Surface mutated) => Validate(original with { Surfaces = original.Surfaces.SetItem(0, mutated) });
Bad(Mutant(s with { Positions = s.Positions.SetItem(0, new(float.NaN, 0, 0)) }), "finite");
Bad(Mutant(s with { Normals = s.Normals.SetItem(0, new(0, float.PositiveInfinity, 0)) }), "finite");
Bad(Mutant(s with { Normals = s.Normals.SetItem(0, Vector3.Zero) }), "normal");
Bad(Mutant(s with { Indices = s.Indices.SetItem(0, ushort.MaxValue) }), "index");
Bad(Mutant(s with { Indices = s.Indices.RemoveAt(0) }), "count");
Bad(Mutant(s with { Indices = s.Indices.SetItem(0, s.Indices[1]) }), "winding");
Bad(Mutant(s with { Material = 4 }), "material");
Bad(Mutant(s with { Positions = s.Positions.SetItem(0, new(0, -.01f, 0)) }), "envelope");
Bad(Mutant(s with { Positions = s.Positions.SetItem(0, new(.023f, 0, 0)) }), "ground");
Bad(Validate(original with { Bounds = default }), "bounds");
Bad(Validate(original with { Sockets = [] }), "socket");
Bad(Validate(original with { Surfaces = [] }), "count");
Bad(Generate(fixedShape with { Budget = new(3000, 100, 3) }), "budget");
Bad(Generate(fixedShape with { Budget = new(30, 1500, 3) }), "budget");
Bad(Generate(fixedShape with { Materials = [] }), "material");

var cache = new RecipeCache(2);
Recipe Cached(Preset p, ulong seed) => Good(cache.Get(p, Req(p, seed)));
var a = Cached(tree, 1);
var b = Cached(stone, 42);
Check(ReferenceEquals(a, Cached(tree, 1)), "same cached resource");
Cached(bush, 56);
Check(ReferenceEquals(a, Cached(tree, 1)), "promoted LRU entry survives");
Check(!ReferenceEquals(b, Cached(stone, 42)), "least recent evicted");
Check(cache.Stats == new CacheStats(2, 2, 2, 4, 2), "bounded LRU counters");
Check(Hash(Cached(repainted, 1)) != pinnedHash, "palette changes cannot hit stale entry");
var before = cache.Stats;
Bad(cache.Get(tree, Req(stone)), "unknown_id");
Check(before == cache.Stats, "invalid request excluded from cache");
Console.WriteLine("PASS invalid mesh, material, socket and budget mutations, bounded LRU reuse and eviction");

var quiet = new DesignIntent("moss", "quiet", [new("west", "fern")]);
var bright = new DesignIntent("clay", "bright", [new("window", "vase"), new("alcove", "basket")]);
Result<InteriorRecipe> Plan(DesignIntent intent, Template? t = null) =>
    Interiors.Plan(house with { Template = t ?? house.Template }, Req(house, 123, intent));
var left = Good(Plan(quiet));
var right = Good(Plan(bright));
Check(left.Decorations.Single().Area == new Rect(6, 35, 7, 8) &&
    right.Decorations[0].Area == new Rect(17, 44, 8, 8) && right.Decorations[1].Area == new Rect(45, 7, 8, 8),
    "two layouts and stable slot order");
Check(left.Template.Anchors.SequenceEqual(right.Template.Anchors) && left.Footprint == new Footprint(60, 60) &&
    left.Template.Anchors[0] == new Anchor("bed", new(8, 8, 30, 17), "sleep", 23, 6.698027926132379m, 16.5m) &&
    left.Template.Anchors[1] == new Anchor("chest", new(45, 43, 10, 10), "chest", 50, 9.568611323046257m, 48), "reference anchors");
foreach (var p in new[] { house, catalog["shop"], catalog["restaurant"] })
{
    Bad(Resolve(p, Req(p)), "unsupported_generator");
    var planned = Good(Interiors.Plan(p, Req(p, 41, bright)));
    string snapshot = Interiors.Write(planned);
    Check(Interiors.Write(Good(Interiors.Restore(snapshot))) == snapshot, "resolved interior replay " + p.Id);
    Check(planned.Template.Anchors[0].Socket == (p.Id == "house" ? "sleep" : "work"), "protected role");
}
var t = house.Template!;
Template Move(int index, Rect area) => t with { Slots = t.Slots.SetItem(index, t.Slots[index] with { Area = area }) };
Bad(Plan(quiet, Move(0, new(35, 39, 5, 6))), "blocked_access");
Bad(Plan(quiet, Move(0, new(13, 12, 8, 9))), "overlap");
Bad(Plan(quiet, Move(0, new(46, 45, 7, 5))), "overlap");
Bad(Plan(quiet, Move(0, new(int.MaxValue, 0, 1, 1))), "bounds");
Bad(Plan(bright, Move(3, new(44, 5, 9, 7))), "overlap");
Bad(Plan(quiet, t with { Anchors = t.Anchors.RemoveAt(1) }), "anchors");
Bad(Plan(quiet, t with { Clearances = [] }), "access");
Bad(Plan(quiet with { LayoutId = "../shop" }), "layout");
Bad(Plan(quiet with { PaletteId = "res://custom" }), "palette");
Bad(Plan(quiet with { Decorations = [new("west", "../fern")] }), "invalid_id");
Bad(Plan(quiet with { Decorations = [new("window", "fern")] }), "invalid_id");
Bad(Plan(bright with { Decorations = [.. bright.Decorations, new("corner", "fern")] }), "budget");
Bad(Plan(quiet with { Decorations = [new("west", "vase"), new("west", "fern")] }), "overlap");
Bad(Interiors.Restore(Interiors.Write(left with { Decorations = [new("west", "fern", new(33, 39, 3, 3))] })), "snapshot");
Bad(Interiors.Plan(tree, Req(tree)), "not_template");
Check(Interiors.Write(Good(Interiors.Restore(Interiors.Write(left)))) == Interiors.Write(left), "preserve accepted design");
Console.WriteLine("PASS cosmetic arrangements, required anchors, access, overlap, allowlists, budget and unsupported generators");

foreach (var p in new[] { tree, stone, bush })
{
    int minVertices = int.MaxValue, maxVertices = 0, triangles = 0;
    float heightMin = 1, heightMax = 0, radiusMax = 0, footMax = 0;
    var shapes = new HashSet<(Vector3 Min, Vector3 Max)>();
    for (ulong seed = 0; seed < 512; seed++)
    {
        var result = Generate(ResolveOne(p, seed));
        if (!result.Ok) throw new Exception($"FAIL {p.Id} seed {seed} {result.Error}");
        var recipe = result.Value!;
        var xyz = recipe.Surfaces.SelectMany(x => x.Positions).ToArray();
        var lo = new Vector3(xyz.Min(v => v.X), xyz.Min(v => v.Y), xyz.Min(v => v.Z));
        var hi = new Vector3(xyz.Max(v => v.X), xyz.Max(v => v.Y), xyz.Max(v => v.Z));
        Check(lo.Y == 0 && xyz.Contains(Vector3.Zero) && recipe.Bounds == new Bounds(lo, hi), "independent origin and bounds");
        Check(recipe.Vertices == xyz.Length && recipe.Vertices <= p.Budget.Vertices && recipe.Triangles <= p.Budget.Triangles &&
            recipe.Surfaces.Length <= 3 && recipe.Descriptor.Materials.Length <= 3, "v1 corpus budgets");
        float radius = xyz.Max(v => new Vector2(v.X, v.Z).Length());
        float foot = xyz.Where(v => v.Y == 0).Max(v => v.Length());
        Check(p.Id switch
        {
            "small-deciduous" => 2 * radius <= .30f && 2 * foot <= .045f && hi.Y <= .42f && hi.Y >= .31f,
            "fieldstone" => radius <= .1f && hi.Y <= .11f && hi.Y >= .03f,
            _ => radius <= .1f && hi.Y <= .16f && hi.Y >= .07f
        }, "independent family envelope");
        Check(recipe.Surfaces.All(surface => surface.Indices.All(i => i < surface.Positions.Length) &&
            surface.Normals.All(n => float.IsFinite(n.Length()) && Math.Abs(n.Length() - 1) < .00001f)), "indices and normals");
        shapes.Add((lo, hi));
        minVertices = Math.Min(minVertices, recipe.Vertices);
        maxVertices = Math.Max(maxVertices, recipe.Vertices);
        triangles = Math.Max(triangles, recipe.Triangles);
        heightMin = Math.Min(heightMin, hi.Y);
        heightMax = Math.Max(heightMax, hi.Y);
        radiusMax = Math.Max(radiusMax, radius);
        footMax = Math.Max(footMax, foot);
    }
    Check(shapes.Count > 500, "geometry variation independent of seed metadata");
    Console.WriteLine($"{p.Id} seeds=0..511 distinctAABBs={shapes.Count} height={heightMin:F6}..{heightMax:F6} radiusMax={radiusMax:F6} footRadiusMax={footMax:F6} vertices={minVertices}..{maxVertices} trianglesMax={triangles} attributeBytes={minVertices * 24}..{maxVertices * 24} indexBytesMax={triangles * 6}");
    // Exercise every profile at the eight corners of the allowed scale box and both lean limits.
    var baseline = ResolveOne(p, 1);
    foreach (int width in new[] { 720, 1000 })
        foreach (int height in new[] { 700, 1040 })
            foreach (int depth in new[] { 720, 1000 })
                foreach (int slope in new[] { -100, 100 })
                    foreach (int profile in new[] { 0, 1, 2 })
                    {
                        var shape = new Shape(width, height, depth, 0, slope, profile);
                        var r = Generate(baseline with { Choices = shape });
                        Check(r.Ok, $"extreme {p.Id} {shape} {r.Error}");
                    }
}
Console.WriteLine($"PASS {checks} assertions, 1536 seeded recipes, 144 additional corner cases");
