using System.Collections.Immutable;
using System.Numerics;
using static Fronglet.Props.Invalid;

namespace Fronglet.Props.Catalogue;

// All lengths in this table are logical units, except Rise which is projected pixels.
public sealed record Piece(int Index, string Id, string Detail, Rect Rect, int Rise, string SourceColor)
{
    public Vector3 Offset => Registry.Local(Rect.X, 0, Rect.Z);
    public Vector3 Top => Registry.Local(Rect.X + Rect.Width / 2d, Rise, Rect.Z + Rect.Depth / 2d);
}
public sealed record Room(string Kind, ImmutableArray<Piece> Pieces);
public sealed record Binding(string Id, string Family, string Source, string Origin, int Width, int Depth, Budget Target);
public sealed record Fixture(int BedMask, bool Stock, string Phase)
{
    public static readonly Fixture Empty = new(0, false, "none");
}
public sealed record Selection(string Id, int SchemaVersion, int PresetVersion, int GeneratorVersion, ulong Seed, Fixture State)
{
    public static Selection For(string id, ulong seed = 0, Fixture? state = null) => new(id, 2, 1, 1, seed, state ?? Fixture.Empty);
    public static Selection MushroomV2() => For("item.mushroom") with { GeneratorVersion = 2 };
    internal bool IsMushroomV2 => Id == "item.mushroom" && GeneratorVersion == 2;
}

public static class Registry
{
    public const double H = 1.045083728703112;
    public static string Map() => Codec.Json(new
    {
        schemaVersion = 2, units = new { plot = 20, scale = .01, ground = "X/Z", up = "+Y", projectedRiseDivisor = H },
        buildingOriginOffsetXZ = new[] { -10, -10 }, physicalActionApproach = (string?)null,
        authority = "visual only", bindings = All, rooms = Rooms, pool = Seeds
    });
    public static Vector3 Local(double x, double rise, double z) => new((float)(x / 100), (float)(rise / H / 100), (float)(z / 100));
    public static Vector3 BuildingOrigin(Vector2 position) => Local(position.X - 10, 0, position.Y - 10);
    public static readonly ImmutableArray<ulong> Seeds = [1, 42, 12];
    public static readonly ImmutableArray<Room> Rooms = [
        new("house", [
            new(0,"furniture.bed.house","bed",new(8,8,30,17),7,"#8d704b"),
            new(1,"furniture.chest.house","crate",new(45,43,10,10),10,"#a78050")]),
        new("town_hall", [
            new(0,"furniture.bed.hall","bed0",new(4,4,25,14),5,"#9b7952"),
            new(1,"furniture.bed.hall","bed1",new(4,22,25,14),5,"#9b7952"),
            new(2,"furniture.bed.hall","bed2",new(4,40,25,14),5,"#9b7952"),
            new(3,"furniture.crate.hall","crate",new(37,8,17,14),10,"#987049"),
            new(4,"furniture.table.hall","meal",new(34,33,20,15),8,"#bc9760")]),
        new("workshop", [
            new(0,"furniture.bench.workshop","tools",new(7,9,46,13),11,"#8d6843"),
            new(1,"furniture.anvil.workshop","anvil",new(33,31,12,10),8,"#626b60"),
            new(2,"furniture.crate.workshop","crate",new(8,42,12,11),7,"#9b794c")]),
        new("restaurant", [
            new(0,"furniture.stove.restaurant","stove",new(7,8,24,13),13,"#7e8370"),
            new(1,"furniture.table.restaurant","meal",new(31,35,20,17),8,"#ae8655"),
            new(2,"furniture.crate.restaurant","crate",new(46,9,8,9),7,"#947146")])
    ];
    public static readonly ImmutableArray<Binding> All = [.. Define()];
    public static readonly ImmutableArray<string> PaintIds =
        ["pine","sage","teal","faded","cream","oat","clay","wine","berry","crust","soup","bark","oak",
         "endgrain","board","honey","walnut","plaster","foundation","iron","steel","stone","ceramic","fish","char","brass"];

    private static IEnumerable<Binding> Define()
    {
        yield return new("small-deciduous","woodland","tree","ground-center",20,20,new(3600,1500,3));
        yield return new("fieldstone","woodland","rock","ground-center",20,20,new(384,128,2));
        yield return new("leafy","woodland","bush","ground-center",20,20,new(1500,600,2));
        foreach (var id in new[] {"apple","berries","mushroom","bread","raw_fish","cooked_fish","stew",
                                   "timber","stone","axe","knife","weapon","fishing_rod"})
            yield return new("item." + id,"item",id,"ground-center",12,10,new(256,128,2));
        foreach (var p in Rooms.SelectMany(r => r.Pieces).DistinctBy(p => p.Id))
            yield return new(p.Id,"furniture",p.Detail,"floor-corner",p.Rect.Width,p.Rect.Depth,new(1024,512,3));
        foreach (var r in Rooms)
            yield return new("building." + r.Kind,"room",r.Kind,"floor-corner",60,60,new(9216,8000,23));
        yield return new("building.foundation","subkit","foundation","floor-corner",60,60,new(4096,2048,8));
        yield return new("building.wall-opening","subkit","aperture","floor-corner",60,60,new(4096,2048,8));
        yield return new("construction.site","site","construction","floor-corner",60,60,new(4096,2048,8));
    }

    internal static Binding Check(Selection s)
    {
        Require(s != null && s.State != null, "missing","selection","Selection and fixture required.");
        Require(s.SchemaVersion == 2 && s.PresetVersion == 1 && (s.GeneratorVersion == 1 || s.IsMushroomV2),
            "version","selection","Unsupported schema, preset or generator revision.");
        var b = All.FirstOrDefault(b => b.Id == s.Id);
        Require(b != null, "unknown_id","id","Unknown current binding.");
        Require(b.Family == "woodland" ? Seeds.Contains(s.Seed) : s.Seed == 0, "seed","seed","Use the frozen v1 pool or zero for fixed kits.");
        int maxMask = b.Id switch
        {
            "building.town_hall" => 7,
            "building.house" or "furniture.bed.hall" or "furniture.bed.house" => 1,
            _ => 0
        };
        bool table = b.Id is "building.town_hall" or "building.restaurant" or "furniture.table.hall" or "furniture.table.restaurant";
        Require(s.State.BedMask >= 0 && s.State.BedMask <= maxMask && (!s.State.Stock || table) &&
            (b.Family == "site" ? s.State.Phase is "posts" or "frame" or "planks" : s.State.Phase == "none"),
            "fixture","state","Fixture incompatible with this binding.");
        return b;
    }
}
