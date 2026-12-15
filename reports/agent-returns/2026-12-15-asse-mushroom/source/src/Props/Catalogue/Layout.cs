using System.Collections.Immutable;
using System.Numerics;
using static Fronglet.Props.Invalid;

namespace Fronglet.Props.Catalogue;

internal sealed record Spec(string Name, string Id, int? Index, Vector3 Offset, string[] Colors, Piece? Piece = null);
internal sealed partial class Layout
{
    internal List<Spec> Parts { get; } = [];
    internal List<Socket> Sockets { get; } = [new("origin","registration",Vector3.Zero)];

    internal Layout(Selection request, Binding b)
    {
        if (b.Family == "item")
        {
            string[] colors = b.Source switch
            {
                "apple" => ["clay","pine"], "berries" => ["berry","sage"], "mushroom" => ["cream","clay"],
                "bread" => ["crust","oat"], "raw_fish" => ["fish","char"], "cooked_fish" => ["crust","char"],
                "stew" => ["ceramic","soup"], "timber" => ["bark","endgrain"], "stone" => ["stone"],
                "axe" or "knife" => ["walnut","steel"], "weapon" => ["walnut","brass"],
                "fishing_rod" => ["oak","clay"],
                _ => throw new Invalid(new("unknown_id","item","No item kit."))
            };
            Parts.Add(new("item",b.Id,null,Vector3.Zero,colors));
            Sockets.Add(new("grip","visual-carry",new(0,.012f,0)));
        }
        else if (b.Family == "furniture")
            AddPiece(Registry.Rooms.SelectMany(r => r.Pieces).First(p => p.Id == b.Id), request.State, false);
        else Assembly(request, b);
    }

    private void AddPiece(Piece p, Fixture state, bool placed)
    {
        string type = p.Id.Split('.')[1];
        bool assigned = (state.BedMask & (1 << (placed ? p.Index : 0))) != 0;
        string[] colors = type switch
        {
            "bed" => ["walnut","cream",assigned ? "teal" : "faded"],
            "chest" => ["walnut","oak","brass"],
            "crate" => ["oak","honey","walnut"],
            "bench" => ["walnut","board","iron"],
            "table" => ["oak","honey",state.Stock ? "soup" : "ceramic"],
            "anvil" => ["walnut","iron","steel"],
            "stove" => ["stone","char","ceramic"],
            _ => throw new Invalid(new("unknown_id","piece","No furniture kit."))
        };
        var offset = placed ? p.Offset : Vector3.Zero;
        Parts.Add(new(placed ? $"slot-{p.Index}-{type}" : type, p.Id, placed ? p.Index : null, offset, colors, p));
        string socket = type switch
        {
            "bed" when placed && p.Id.EndsWith(".hall",StringComparison.Ordinal) => "sleep." + p.Index,
            "bed" => "sleep", "bench" => "work", "table" => "meal", _ => type
        };
        Sockets.Add(new(socket,"visual-" + p.Detail,placed ? p.Top : Registry.Local(p.Rect.Width/2d,p.Rise,p.Rect.Depth/2d)));
    }
}

public sealed partial class Library
{
    partial void Build(Selection selection, Binding b, ref Kit? value)
    {
        var layout = new Layout(selection, b);
        if (layout.Parts.Count == 0) return;
        var parts = ImmutableArray.CreateBuilder<Part>();
        foreach (var spec in layout.Parts)
        {
            var batch = new Solids(spec);
            if (spec.Piece != null) Furniture(batch, spec.Piece, selection.State.Stock);
            else if (selection.IsMushroomV2) MushroomV2(batch);
            else if (b.Family == "item") Item(batch, b.Source);
            else Architecture(batch, spec);
            // Only the opt-in mushroom's stem and small cap fleck share this warmer cream.
            var colors = selection.IsMushroomV2
                ? paint.SetItem("cream", paint["cream"] with { Color = "#FFFCE0" })
                : paint;
            parts.Add(batch.Finish(colors));
        }
        value = new(selection,b,Validate.Measure(parts),[.. layout.Sockets],parts.ToImmutable(),null);
    }
}

internal static partial class Validate
{
    static partial void Authored(Kit kit, ref bool supported)
    {
        var plan = new Layout(kit.Selection,kit.Binding);
        Require(kit.Parts.Length == plan.Parts.Count && kit.Sockets.SequenceEqual(plan.Sockets),
            "layout","parts","Role count or socket mismatch.");
        var paints = new Dictionary<string, Material>();
        for (int i = 0; i < plan.Parts.Count; i++)
        {
            var s = plan.Parts[i];
            var p = kit.Parts[i];
            Require(p.Name == s.Name && p.Id == s.Id && p.Index == s.Index && p.Offset == s.Offset &&
                p.Materials.Select(m => m.Id).SequenceEqual(s.Colors) &&
                p.Surfaces.Select(x => x.Role).SequenceEqual(s.Colors.Select(c => p.Name + "/" + c)),
                "registration","part","Unexpected role, transform or material.");
            foreach (var m in p.Materials)
                Require(paints.TryAdd(m.Id,m) || paints[m.Id] == m, "palette","part","Conflicting paint definitions.");
            var bounds = Measure([p]);
            if (s.Piece is { } piece)
            {
                var goal = Registry.Local(piece.Rect.Width,piece.Rise,piece.Rect.Depth) + p.Offset;
                Require(Vector3.Distance(bounds.Min,p.Offset) <= .000002f && Vector3.Distance(bounds.Max,goal) <= .000002f,
                    "envelope","piece","Piece outside source rectangle or rise.");
            }
            else if (kit.Binding.Family == "item")
            {
                var (a,b) = bounds;
                Require(a.Y == 0 && b.Y is > 0 and <= .12f && a.X >= -.06f && a.Z >= -.05f &&
                    b.X <= .06f && b.Z <= .05f, "envelope","item","Expected a grounded 12 by 10 loose visual.");
            }
            else Shell(kit,p,bounds);
        }
        supported = true;
    }
}
