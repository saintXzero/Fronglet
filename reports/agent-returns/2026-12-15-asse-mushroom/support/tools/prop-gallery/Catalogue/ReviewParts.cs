using Fronglet.Props;
using Fronglet.Props.Catalogue;
using System.Numerics;

internal static partial class Review
{
    static partial void Additional(Library lib, string palette, Preset[] presets)
    {
        var list = Registry.All.Where(b => b.Family is "item" or "furniture").ToArray();
        Check(list.Count(x => x.Family == "item") == 13 && list.Length == 24,"item and furniture coverage");
        var saved = new Dictionary<string, string>();
        foreach (var b in list)
        {
            var result = lib.Resolve(Selection.For(b.Id));
            Check(result.Ok, b.Id + " " + result.Error);
            var kit = Good(result);
            var cost = Codec.Measure(kit.Parts);
            Check(cost.Vertices <= b.Target.Vertices && cost.Triangles <= b.Target.Triangles &&
                cost.Surfaces <= b.Target.Materials, b.Id + " " + cost);
            var text = saved[b.Id] = Freeze(kit);
            Check(text == Freeze(Good(Codec.Restore(text))),"round trip " + b.Id);
        }
        foreach (var b in list.Reverse())
            Check(saved[b.Id] == Freeze(Good(lib.Resolve(Selection.For(b.Id)))),"reverse order " + b.Id);
        foreach (var (a,b) in new[] { ("item.raw_fish","item.cooked_fish"), ("item.knife","item.weapon") })
        {
            var x = Good(Codec.Restore(saved[a])).Parts[0];
            var y = Good(Codec.Restore(saved[b])).Parts[0];
            Check(Codec.ShapeKey(x) == Codec.ShapeKey(y) && Codec.RenderKey(x) != Codec.RenderKey(y), "shared " + a);
        }
        var bed = Selection.For("furniture.bed.house");
        var original = Good(lib.Resolve(bed));
        var assigned = Good(lib.Resolve(bed with { State = new(1,false,"none") }));
        Check(Codec.ShapeKey(original.Parts[0]) == Codec.ShapeKey(assigned.Parts[0]) &&
            Codec.RenderKey(original.Parts[0]) != Codec.RenderKey(assigned.Parts[0]),"bed tint");
        var other = Good(Library.Open(palette.Replace("#798B71","#ABCDAB"),presets.Reverse().ToArray()));
        var cache = new KitCache(2);
        var prev = Good(cache.Get(lib,bed));
        var next = Good(cache.Get(other,bed));
        Check(Freeze(prev) != Freeze(next) && saved[bed.Id] == Freeze(Good(Codec.Restore(saved[bed.Id]))) &&
            cache.Misses == 2, "frozen across swatch edit");
        var limited = new KitCache(3,Codec.Measure(prev.Parts).Bytes);
        Good(limited.Get(lib,bed));
        Good(limited.Get(other,bed));
        Check(limited.Count == 1 && limited.Evictions == 1 && limited.Bytes == limited.ByteLimit,"byte cap");
        Refuse(lib.Resolve(bed with { State = new(2,false,"none") }),"fixture");
        Refuse(lib.Resolve(bed with { State = new(0,true,"none") }),"fixture");
        Refuse(lib.Resolve(bed with { Seed = 1 }),"seed");
        Refuse(Codec.Restore(saved[bed.Id].Replace("#798B71","#ABCDAB")),"digest");
        Refuse(Codec.Restore(saved[bed.Id].Replace("\"sha256\":","\"sha256\":\"\",\"sha256\":")),"malformed");
        var part = original.Parts[0];
        var surface = part.Surfaces[0];
        void Reject(Surface s, string code) => Refuse(Codec.Freeze(original with
            { Parts = [part with { Surfaces = part.Surfaces.SetItem(0,s) }] }),code);
        Reject(surface with { Positions = surface.Positions.SetItem(0,new(float.NaN,0,0)) },"attribute");
        Reject(surface with { Normals = surface.Normals.SetItem(0,Vector3.Zero) },"attribute");
        Reject(surface with { Indices = surface.Indices.SetItem(0,ushort.MaxValue) },"index");
        Reject(surface with { Indices = surface.Indices.SetItem(0,surface.Indices[1]) },"winding");
        Reject(surface with { Indices = surface.Indices.SetItem(0,surface.Indices[1]).SetItem(1,surface.Indices[0]) },"winding");
        Reject(surface with { Role = "wrong" },"registration");
        Refuse(Codec.Freeze(original with { Sockets = [] }),"count");
        Refuse(Codec.Freeze(original with { Binding = original.Binding with { Width = 99 } }),"binding");
        Rooms(lib);
    }
    static partial void Rooms(Library lib);
}
