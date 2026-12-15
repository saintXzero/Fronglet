using Fronglet.Props;
using Fronglet.Props.Catalogue;
using System.Numerics;

internal static partial class Review
{
    // Floor-space diagnostic only. Expand the rectangles by a 3x3 square proxy
    // and flood the free lattice from the open corner. No approach is persisted.
    private static void Clearance(Room room)
    {
        static float Gap(int x,int z,Rect r) =>
            Math.Max(Math.Max(r.X-x,x-r.X-r.Width),Math.Max(r.Z-z,z-r.Z-r.Depth));
        var visited = new HashSet<(int,int)>();
        var queue = new Queue<(int,int)>();
        queue.Enqueue((55,55));
        while (queue.TryDequeue(out var point))
        {
            var (x,z) = point;
            if (x is < 4 or > 56 || z is < 4 or > 56 || visited.Contains(point) ||
                room.Pieces.Any(p => Gap(x,z,p.Rect) < 1.5f)) continue;
            visited.Add(point);
            queue.Enqueue((x-1,z)); queue.Enqueue((x+1,z)); queue.Enqueue((x,z-1)); queue.Enqueue((x,z+1));
        }
        foreach (var p in room.Pieces)
        {
            var a = p.Rect;
            Check(a.X >= 2 && a.Z >= 2 && a.X + a.Width <= 58 && a.Z + a.Depth <= 58,"wall clearance");
            foreach (var q in room.Pieces.Where(q => q.Index < p.Index))
            {
                var b = q.Rect;
                Check(a.X+a.Width <= b.X || b.X+b.Width <= a.X || a.Z+a.Depth <= b.Z || b.Z+b.Depth <= a.Z,"overlap");
            }
            Check(visited.Any(u => Gap(u.Item1,u.Item2,a) == 2 &&
                ((u.Item1 > a.X && u.Item1 < a.X+a.Width) || (u.Item2 > a.Z && u.Item2 < a.Z+a.Depth))),
                "fixture clearance " + room.Kind + "." + p.Index);
        }
    }

    // Test +X rays in exported coordinates against triangles of both wall layers.
    private static bool Hit(Kit kit, double rise, double z)
    {
        Vector3 point = Registry.Local(0,rise,z);
        static float Side(Vector3 a,Vector3 b,Vector3 p) => (b.Y-a.Y)*(p.Z-a.Z)-(b.Z-a.Z)*(p.Y-a.Y);
        foreach (var layer in kit.Parts.Where(p => p.Name is "wall" or "opening"))
        foreach (var s in layer.Surfaces)
        for (int i = 0; i < s.Indices.Length; i += 3)
        {
            var a = s.Positions[s.Indices[i]];
            var b = s.Positions[s.Indices[i+1]];
            var c = s.Positions[s.Indices[i+2]];
            if (Math.Abs(Side(a,b,c)) < 1e-10f) continue;
            float u = Side(a,b,point), v = Side(b,c,point), w = Side(c,a,point);
            if ((u <= 0 && v <= 0 && w <= 0) || (u >= 0 && v >= 0 && w >= 0)) return true;
        }
        return false;
    }

    static partial void Rooms(Library lib)
    {
        var controls = new Dictionary<string, string>();
        foreach (var room in Registry.Rooms)
        {
            Clearance(room);
            var request = Selection.For("building." + room.Kind);
            var generated = lib.Resolve(request);
            Check(generated.Ok,room.Kind + " " + generated.Error);
            var k = Good(generated);
            controls.Add(room.Kind,Freeze(k));
            var shell = Codec.Measure(k.Parts.Where(x => x.Index == null));
            Check(shell.Vertices <= 4096 && shell.Triangles <= 2048 && shell.Surfaces <= 8 && Codec.Measure(k.Parts).Triangles <= 8000, "shell and room targets " + shell);
            Check(k.Parts.Count(p => p.Index.HasValue) == room.Pieces.Length,"complete room");
            Check(Freeze(Good(Codec.Restore(controls[room.Kind]))) == controls[room.Kind],"assembly restore");
            foreach (var slot in room.Pieces)
            {
                var p = k.Parts.Single(x => x.Index == slot.Index);
                var single = Good(lib.Resolve(Selection.For(slot.Id))).Parts.Single();
                Check(p.Id == slot.Id && p.Offset == new Vector3(slot.Rect.X/100f,0,slot.Rect.Z/100f) &&
                    Codec.RenderKey(p) == Codec.RenderKey(single),room.Kind + " registered reusable piece " + slot.Index);
                Check(k.Sockets.Count(s => s.Position == slot.Top) == 1, "center " + slot.Index);
            }
            Check(!Hit(k,12.5,34.5) && !Hit(k,12.5,42.5) && Hit(k,12.5,38.5) &&
                Hit(k,8,34.5) && Hit(k,17,34.5) && Hit(k,7.3,30.5) && Hit(k,13,51.5),"two open lights and solid borders");
            var last = k.Parts[^1];
            Refuse(Codec.Freeze(k with { Parts = k.Parts.SetItem(k.Parts.Length-1,last with { Index = 17 }) }),"registration");
            Refuse(Codec.Freeze(k with { Parts = k.Parts.Remove(last) }),"layout");
            Refuse(Codec.Freeze(k with { Sockets = k.Sockets.RemoveAt(1) }),"layout");
        }
        foreach (var r in Registry.Rooms.Reverse())
            Check(controls[r.Kind] == Freeze(Good(lib.Resolve(Selection.For("building." + r.Kind)))),"room order");
        var home = Good(Codec.Restore(controls["house"]));
        Check(home.Sockets.Single(s => s.Name == "sleep").Position == new Vector3(.23f,.06698028f,.165f) &&
            home.Sockets.Single(s => s.Name == "chest").Position == new Vector3(.50f,.095686115f,.48f),"house anchors");
        Check(Registry.BuildingOrigin(new Vector2(30,40)) == new Vector3(.2f,0,.3f),"plot conversion");
        foreach (var id in new[] {"building.foundation","building.wall-opening"})
        {
            var kit = Good(lib.Resolve(Selection.For(id)));
            Check(Freeze(Good(Codec.Restore(Freeze(kit)))) == Freeze(kit) && kit.Parts.All(p =>
                Codec.RenderKey(home.Parts.Single(x => x.Name == p.Name)) == Codec.RenderKey(p)),id + " shared");
        }
        for (int mask = 0; mask <= 7; mask++)
        {
            var hall = Good(lib.Resolve(Selection.For("building.town_hall",0,new(mask,mask%2==1,"none"))));
            Check(hall.Sockets.Where(x => x.Name.StartsWith("sleep.")).Select(x => x.Position).Distinct().Count() == 3,"separate beds");
            for (int i = 0; i < 3; i++)
                Check(hall.Parts.Single(p => p.Index == i).Materials[2].Id == ((mask & (1<<i)) == 0 ? "faded" : "teal"),"assignment bit");
            Check(hall.Parts.Single(p => p.Index == 4).Materials[2].Id == (mask%2==1 ? "soup" : "ceramic"),"meal marker");
        }
        Refuse(lib.Resolve(Selection.For("building.town_hall",0,new(8,false,"none"))),"fixture");
        Refuse(lib.Resolve(Selection.For("construction.site")),"fixture");
        Refuse(lib.Resolve(Selection.For("construction.site",0,new(0,false,"finished"))),"fixture");
        var stages = new[] {"posts","frame","planks"};
        for (int i = 0; i < stages.Length; i++)
        {
            var site = Good(lib.Resolve(Selection.For("construction.site",0,new(0,false,stages[i]))));
            Check(Good(Codec.Restore(Freeze(site))).Parts.Select(x => x.Name).SequenceEqual(stages.Take(i+1)),"site " + stages[i]);
        }
    }
}
