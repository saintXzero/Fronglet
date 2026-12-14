using System.Numerics;
using static Fronglet.Props.Invalid;

namespace Fronglet.Props.Catalogue;

internal sealed partial class Layout
{
    private void Assembly(Selection request, Binding b)
    {
        void Layer(string role, string id, params string[] colors) =>
            Parts.Add(new(role,id,null,Vector3.Zero,colors));

        if (b.Family == "site")
        {
            Layer("posts",b.Id,"walnut");
            if (request.State.Phase != "posts") Layer("frame",b.Id,"oak");
            if (request.State.Phase == "planks") Layer("planks",b.Id,"board","honey");
            return;
        }

        string timber = b.Source switch
        {
            "town_hall" => "oak", "restaurant" => "bark", _ => "walnut"
        };
        if (b.Family == "room" || b.Id == "building.foundation")
        {
            Layer("foundation","building.foundation","foundation");
            Layer("floor","building.foundation","walnut","board",b.Source == "workshop" ? "oak" : "honey");
            Sockets.Add(new("foot","visual-floor-datum",Vector3.Zero));
        }
        if (b.Family == "room" || b.Id == "building.wall-opening")
        {
            Layer("wall","building.wall-opening","plaster",timber);
            Layer("opening","building.wall-opening",b.Source == "restaurant" ? "teal" : "oak");
            Layer("trim","building.wall-opening",timber);
            Sockets.Add(new("window.0","aperture",Registry.Local(1,12.5,34.5)));
            Sockets.Add(new("window.1","aperture",Registry.Local(1,12.5,42.5)));
        }
        if (b.Family == "room")
            foreach (var piece in Registry.Rooms.Single(r => r.Kind == b.Source).Pieces)
                AddPiece(piece,request.State,true);
    }
}

public sealed partial class Library
{
    // Registered to the supplied roofless house source. The floor is local y=0.
    // The thin backing and board reveals are modeled. No pane, fake light or collider.
    private static void Architecture(Solids m, Spec spec)
    {
        switch (spec.Name)
        {
            case "foundation":
                m.Box(0,0,0,60,60,-4,-.5f);
                break;
            case "floor":
                m.Box(0,0,0,60,60,-.5f,-.3f);
                for (int row = 0; row < 10; row++)
                {
                    int start = 0, end = 8 + row % 3 * 7;
                    for (int col = 0; start < 60; col++)
                    {
                        float width = end >= 60 ? 60-start : end-start-.35f;
                        m.Box(1+((row+col*2)%5 < 2 ? 1 : 0),start,6*row,width,row == 9 ? 6 : 5.65f,-.3f,0);
                        start = end;
                        end += 23;
                    }
                }
                break;
            case "wall":
                // Partition posts, plaster and rails to avoid overlaying coplanar faces.
                foreach (var y in new[] {0,20})
                {
                    m.Box(1,0,0,60,2,y,y+2);
                    m.Box(1,0,2,2,58,y,y+2);
                }
                foreach (var x in new[] {2,20,40,58}) m.Box(1,x,0,2,2,2,20);
                foreach (var (x,w) in new[] {(0,2),(4,16),(22,18),(42,16)}) m.Box(0,x,0,w,2,2,20);
                foreach (var z in new[] {2,19,49,58}) m.Box(1,0,z,2,2,2,20);
                foreach (var (z,d) in new[] {(4,15),(21,9),(46,3),(51,7)}) m.Box(0,0,z,2,d,2,20);
                m.Box(0,0,30,2,16,2,7);
                m.Box(0,0,30,2,16,18,20);
                break;
            case "opening":
                foreach (var z in new[] {30,44}) m.Box(0,.5f,z,1.5f,2,7,18);
                foreach (var y in new[] {7,16}) m.Box(0,.5f,32,1.5f,12,y,y+2);
                m.Box(0,.5f,37.5f,1.5f,2,9,16);
                break;
            case "trim":
                m.Box(0,58,2,2,40,0,2);
                m.Box(0,2,58,40,2,0,2);
                break;
            case "posts":
                foreach (var x in new[] {0,20,40,58}) m.Box(0,x,0,2,2,0,20);
                foreach (var z in new[] {19,49,58}) m.Box(0,0,z,2,2,0,20);
                m.Box(0,58,58,2,2,0,6);
                break;
            case "frame":
                m.Box(0,0,0,60,2,20,22);
                m.Box(0,0,2,2,58,20,22);
                m.Box(0,58,2,2,56,0,2);
                m.Box(0,2,58,56,2,0,2);
                m.Box(0,0,21,2,28,5,7);
                break;
            case "planks":
                for (int row = 0; row < 3; row++)
                    for (int col = 0; col < 3; col++)
                        m.Box((row+col)%2,2+col*20,0,col == 2 ? 16 : 18,2,3*row,3*row+2.86f);
                for (int i = 0; i < 4; i++) m.Box(i%2,7,41+i*3,33,2.77f,0,1.3f);
                for (int i = 0; i < 2; i++) m.Box(1-i,10,43+i*3,34,2.77f,1.3f,2.6f);
                break;
            default: throw new Invalid(new("unknown_id","layer","Unregistered shell layer."));
        }
    }
}

internal static partial class Validate
{
    private static void Shell(Kit kit, Part p, Bounds bounds)
    {
        var (lo,hi) = p.Name switch
        {
            "foundation" => (Registry.Local(0,-4,0),Registry.Local(60,-.5,60)),
            "floor" => (Registry.Local(0,-.5,0),Registry.Local(60,0,60)),
            "wall" or "frame" => (Vector3.Zero,Registry.Local(60,22,60)),
            "opening" => (Registry.Local(.5,7,30),Registry.Local(2,18,46)),
            "trim" => (Registry.Local(2,0,2),Registry.Local(60,2,60)),
            "posts" => (Vector3.Zero,Registry.Local(60,20,60)),
            "planks" => (Registry.Local(2,0,0),Registry.Local(58,8.86,52.77)),
            _ => throw new Invalid(new("unknown_id","layer","Unregistered shell layer."))
        };
        Require(Vector3.Distance(bounds.Min,lo) <= .000002f && Vector3.Distance(bounds.Max,hi) <= .000002f,
            "shell",kit.Binding.Id,"Layer escaped registered extents.");
    }
}
