using Fronglet.Props;
using Fronglet.Props.Catalogue;
using System.Numerics;

internal static partial class Review
{
    private static int passed;
    public static T Good<T>(Result<T> result) where T : class => result.Value ?? throw new Exception(result.Error!.ToString());
    static void Check(bool success, string label)
    {
        if (!success) throw new Exception("FAIL " + label);
        passed++;
    }
    static void Refuse<T>(Result<T> result, string code) where T : class =>
        Check(result.Value == null && result.Error?.Code == code, $"want {code}, received {result.Error}");
    static string Freeze(Kit k) => Codec.Json(Good(Codec.Freeze(k)));
    public static void Run(Library lib, string palette, Preset[] presets)
    {
        Check(System.Text.Json.Nodes.JsonNode.DeepEquals(System.Text.Json.Nodes.JsonNode.Parse(Registry.Map()),
            System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText("art-src/prop-kits/current.v2.json"))), "published binding map");
        Check(Registry.All.Select(b => b.Id).Distinct().Count() == 34 && Registry.Rooms.Sum(r => r.Pieces.Length) == 13, "P0 inventory");
        var first = Selection.For("small-deciduous", 1);
        Refuse(lib.Resolve(first with { Id = "building.shop" }), "unknown_id");
        Refuse(lib.Resolve(first with { Id = "../food" }), "unknown_id");
        Refuse(lib.Resolve(first with { Seed = 0 }), "seed");
        Refuse(lib.Resolve(first with { GeneratorVersion = 2 }), "version");
        Refuse(lib.Resolve(first with { PresetVersion = -1 }), "version");
        Refuse(lib.Resolve(first with { SchemaVersion = 1 }), "version");
        Refuse(lib.Resolve(first, new("clay", "bright", [])), "intent");
        Refuse(Codec.Restore("{}"), "malformed");
        Refuse(Codec.Restore(new string(' ', 1500001)), "length");
        Refuse(Codec.Palette(palette.Replace("#386449","res://x")), "material");
        foreach (var p in presets)
        foreach (var seed in Registry.Seeds)
        {
            var legacy = Good(PropGenerator.Generate(Good(PropGenerator.Resolve(p, new(p.Id, 1, 1, seed)))));
            var kit = Good(lib.Resolve(Selection.For(p.Id, seed)));
            var restored = Good(Codec.Restore(Freeze(kit)));
            Check(PropGenerator.Hash(legacy) == PropGenerator.Hash(new(restored.Woodland!, restored.Bounds, restored.Sockets,
                restored.Parts.Single().Surfaces)), "v1 recipe hash " + p.Id);
        }
        var wood = Good(lib.Resolve(first));
        var part = wood.Parts.Single();
        var m = part.Materials[0];
        var tint = part with { Materials = part.Materials.SetItem(0, m with { Color = "#308254" }) };
        Check(Codec.ShapeKey(part) == Codec.ShapeKey(tint) && Codec.RenderKey(part) != Codec.RenderKey(tint), "palette identity");
        Check(Codec.PaintKey(m) != Codec.PaintKey(m with { RoughnessPermille = 799 }), "matte roughness");
        var other = Good(lib.Resolve(first with { Seed = 42 }));
        Check(Codec.ShapeKey(part) != Codec.ShapeKey(other.Parts[0]), "seeded geometry");
        var cache = new KitCache(2);
        var a = Good(cache.Get(lib, first));
        var b = Good(cache.Get(lib, first with { Seed = 42 }));
        Check(ReferenceEquals(a, Good(cache.Get(lib, first))), "reuse");
        Good(cache.Get(lib, first with { Seed = 12 }));
        Check(cache.Hits == 1 && cache.Count == 2 && cache.Evictions == 1, "LRU");
        Check(!ReferenceEquals(b, Good(cache.Get(lib, first with { Seed = 42 }))), "eviction");
        var tiny = new KitCache(2, 1);
        Good(tiny.Get(lib, first));
        Check(tiny.Count == 0 && tiny.Bytes == 0, "oversize bypass");
        Additional(lib, palette, presets);
        Console.WriteLine($"PASS {passed} catalogue checks");
    }
    static partial void Additional(Library lib, string palette, Preset[] presets);
}
