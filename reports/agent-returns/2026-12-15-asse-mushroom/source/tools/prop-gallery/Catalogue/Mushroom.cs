using System.Security.Cryptography;
using System.Text;
using Fronglet.Props;
using Fronglet.Props.Catalogue;

// Explicit comparison command. Never adds selections to the standard catalogue.
internal static partial class Review
{
    internal static void Mushroom(Library lib, string controls, string output)
    {
        if (Path.GetFullPath(controls).TrimEnd('/','\\').Equals(
            Path.GetFullPath(output).TrimEnd('/','\\'), StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose a separate output directory.");
        Directory.CreateDirectory(output);
        var rows = new List<object>();
        var next = Selection.MushroomV2();
        var legacy = Selection.For("item.mushroom");
        var apple = Selection.For("item.apple");

        Kit Sample(string name, Selection request, bool control)
        {
            string descriptor = name + ".kit.json", file = name + ".glb";
            var generated = Good(lib.Resolve(request));
            var encoded = Encoding.UTF8.GetBytes(Freeze(generated));
            var source = control ? File.ReadAllBytes(Path.Combine(controls,descriptor)) : encoded;
            Check(source.SequenceEqual(encoded), name + " descriptor bytes");
            var kit = Good(Codec.Restore(Encoding.UTF8.GetString(source)));
            Check(kit.Selection == request && Freeze(kit) == Freeze(generated),name + " frozen round trip");
            var binary = KitGlb.Encode(kit);
            if (control)
                Check(binary.SequenceEqual(File.ReadAllBytes(Path.Combine(controls,file))),name + " control GLB bytes");
            File.WriteAllBytes(Path.Combine(output,descriptor),source);
            File.WriteAllBytes(Path.Combine(output,file),binary);
            rows.Add(new
            {
                name, file, descriptor, control, kit.Binding, kit.Selection, kit.Bounds, kit.Sockets,
                contentSha256 = Codec.Key(kit), glbSha256 = Convert.ToHexStringLower(SHA256.HashData(binary)),
                descriptorSha256 = Convert.ToHexStringLower(SHA256.HashData(source)),
                glbBytes = binary.Length, cost = Codec.Measure(kit.Parts), parts = kit.Parts.Select(Export.Layer)
            });
            return kit;
        }

        var fruit = Sample(apple.Id,apple,true);
        var old = Sample(legacy.Id,legacy,true);
        var revised = Sample("item.mushroom-g2",next,false);
        Check(legacy.GeneratorVersion == 1 && (next with { GeneratorVersion = 1 }) == legacy,"opt-in only");
        Check(!Export.Samples().Any(x => x.Request.GeneratorVersion != 1),"default catalogue");
        Check(old.Binding == revised.Binding && old.Bounds == revised.Bounds &&
            old.Sockets.SequenceEqual(revised.Sockets),"binding, envelope, origin and grip");
        var a = old.Parts.Single();
        var b = revised.Parts.Single();
        Check(a.Offset == b.Offset && a.Name == b.Name && a.Id == b.Id && a.Index == b.Index,"part registration");
        Check(Codec.ShapeKey(a) != Codec.ShapeKey(b),"independent mushroom profile");
        Check(a.Materials[1] == b.Materials[1] && a.Materials[1] == fruit.Parts[0].Materials[0],"unchanged red cap");
        Check(a.Materials[0].Id == b.Materials[0].Id && b.Materials[0] == (a.Materials[0] with { Color = "#FFFCE0" }),
            "item-local cream");
        Check(Codec.PaintKey(a.Materials[0]) != Codec.PaintKey(b.Materials[0]) &&
            Codec.PaintKey(b.Materials[0]) != Codec.PaintKey(b.Materials[0] with { RoughnessPermille = 830 }) &&
            Codec.RenderKey(a) != Codec.RenderKey(b),"resolved material identity");
        var cost = Codec.Measure(revised.Parts);
        Check(cost.Vertices <= 256 && cost.Triangles <= 128 && cost.Materials <= 2,"item cost");
        var cache = new KitCache(2);
        foreach (var k in new[] {revised,old,revised,old})
            Check(Freeze(Good(cache.Get(lib,k.Selection))) == Freeze(k),"revision isolation");
        Check(cache.Hits == 2 && cache.Misses == 2,"bounded cache");
        foreach (var other in Registry.All.Where(r => r.Id != next.Id))
            Refuse(lib.Resolve(next with { Id = other.Id }),"version");
        foreach (int revision in new[] {-1,0,3,int.MaxValue})
        {
            var bad = next with { GeneratorVersion = revision };
            Refuse(lib.Resolve(bad),"version");
            var invalid = revised with { Selection = bad };
            Refuse(Codec.Restore(Codec.Json(new Frozen(Codec.Key(invalid),invalid))),"version");
        }
        Refuse(lib.Resolve(next with { SchemaVersion = 3 }),"version");
        Refuse(lib.Resolve(next with { PresetVersion = 2 }),"version");
        Refuse(lib.Resolve(next with { Seed = 1 }),"seed");
        Refuse(lib.Resolve(next with { State = new(0,true,"none") }),"fixture");
        Refuse(Codec.Restore(Freeze(revised).Replace("\"generatorVersion\":2","\"generatorVersion\":1")),"digest");
        Refuse(Codec.Restore(Freeze(revised).Replace("#FFFCE0","#FFFCE1")),"digest");
        foreach (var k in new[] {revised,fruit,old,revised})
        {
            var repeat = Good(lib.Resolve(k.Selection));
            Check(Freeze(k) == Freeze(repeat) && KitGlb.Encode(k).SequenceEqual(KitGlb.Encode(repeat)),
                "order-independent kit and GLB " + k.Selection.Id);
        }
        File.WriteAllText(Path.Combine(output,"item.mushroom-g2.selection.json"),Codec.Json(next));
        File.WriteAllText(Path.Combine(output,"pair.json"),Codec.Json(new
        {
            schemaVersion = 2, library = lib.RevisionKey, author = "Asse (AI)", units = "0.01 XZ ground +Y up",
            scope = "Opt-in apple and mushroom comparison", rows
        }));
        Console.WriteLine($"PASS {passed} focused checks. Apple and mushroom controls match. Candidate {cost}");
    }
}
