using System.Collections.Immutable;
using System.Numerics;
using static Fronglet.Props.Invalid;

namespace Fronglet.Props;

internal static class Geometry
{
    internal static int Micro(float v) => checked((int)Math.Round((double)v * 1_000_000, MidpointRounding.ToEven));
    internal static Vector3 Snap(Vector3 v) => new(Micro(v.X) / 1e6f, Micro(v.Y) / 1e6f, Micro(v.Z) / 1e6f);
    private static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    internal static Bounds Measure(ImmutableArray<Surface> surfaces)
    {
        Vector3 min = new(float.PositiveInfinity), max = new(float.NegativeInfinity);
        foreach (var s in surfaces)
            foreach (var p in s.Positions)
            {
                min = Vector3.Min(p, min);
                max = Vector3.Max(p, max);
            }
        return new(min, max);
    }

    internal static void Check(Recipe r)
    {
        var d = r.Descriptor;
        var roles = Presets.Lookup(d.PresetId).Roles;
        var b = d.Budget;
        Require(!r.Surfaces.IsDefault && r.Surfaces.Length == d.Materials.Length, "count", "surfaces", "One surface per material.");
        int vertices = 0, triangles = 0;
        var ground = new HashSet<Vector3>();
        var edges = new HashSet<(Vector3, Vector3)>();
        for (int k = 0; k < r.Surfaces.Length; k++)
        {
            var s = r.Surfaces[k];
            Require(s != null && s.Role == roles[Math.Min(k, roles.Length - 1)], "roles", "surface", "Unexpected role.");
            Require(s.Material == k, "material", s.Role, "Missing or misordered material reference.");
            Require(!s.Positions.IsDefaultOrEmpty && !s.Normals.IsDefault && s.Normals.Length == s.Positions.Length &&
                !s.Indices.IsDefaultOrEmpty && s.Indices.Length % 3 == 0, "count", s.Role, "Invalid attribute or index count.");
            vertices += s.Positions.Length;
            triangles += s.Indices.Length / 3;
            Require(vertices <= b.Vertices && triangles <= b.Triangles, "budget", s.Role, "Geometry budget exceeded.");
            (float height, float radius) = s.Role switch
            {
                "trunk" or "canopy" => (.42f, .15f),
                "stone" => (.11f, .1f),
                _ => (.16f, .10f)
            };
            for (int j = 0; j < s.Positions.Length; j++)
            {
                Vector3 p = s.Positions[j], n = s.Normals[j];
                Require(Finite(p) && Finite(n), "finite", s.Role, "Nonfinite position or normal.");
                Require(Math.Abs(n.LengthSquared() - 1) < .00001f, "normal", s.Role, "Unit normals required.");
                Require(p.Y >= 0 && p.Y <= height && p.X * p.X + p.Z * p.Z <= radius * radius,
                    "envelope", s.Role, "Outside local height or radial limit.");
                if (p.Y == 0)
                {
                    Require(s.Role != "canopy" && (s.Role != "trunk" || p.Length() <= .0225f), "ground", s.Role, "Invalid foot.");
                    ground.Add(p);
                }
            }

            var used = new bool[s.Positions.Length];
            for (int j = 0; j < s.Indices.Length; j += 3)
            {
                int ia = s.Indices[j], ib = s.Indices[j + 1], ic = s.Indices[j + 2];
                Require(Math.Max(ia, Math.Max(ib, ic)) < used.Length, "index", s.Role, "Out-of-bounds index.");
                used[ia] = used[ib] = used[ic] = true;
                var a = s.Positions[ia];
                var v = s.Positions[ib];
                var c = s.Positions[ic];
                var face = Vector3.Cross(v - a, c - a);
                Require(face.LengthSquared() > 1e-18f && Vector3.Dot(face, s.Normals[ia]) > 0 &&
                    Vector3.Dot(face, s.Normals[ib]) > 0 && Vector3.Dot(face, s.Normals[ic]) > 0,
                    "winding", s.Role, "Degenerate or inverted triangle.");
                Require(edges.Add((a, v)) && edges.Add((v, c)) && edges.Add((c, a)), "edge", s.Role, "Repeated directed edge.");
            }
            Require(used.All(v => v), "index", s.Role, "Unused vertex.");
        }
        Require(edges.All(e => edges.Contains((e.Item2, e.Item1))), "edge", "surfaces", "Open edge.");
        Require(ground.Contains(Vector3.Zero), "ground", "origin", "Missing centered ground contact.");
        Require(Measure(r.Surfaces) == r.Bounds && r.Bounds.Max.Y > 0, "bounds", "bounds", "Incorrect measured bounds.");
        Require(!r.Sockets.IsDefault && r.Sockets.Length == 2 &&
            r.Sockets[0] == new Socket("origin", roles[0], Vector3.Zero) &&
            r.Sockets[1] == new Socket("top", roles[^1], new(0, r.Bounds.Max.Y, 0)),
            "socket", "sockets", "Wrong socket names, roles or registration.");
    }
}

// One builder per material. Closed rings run counterclockwise around the positive axis.
internal sealed class MeshBuilder
{
    private readonly List<Vector3> points = [];
    private readonly List<(int A, int B, int C)> faces = [];

    public int Add(Vector3 p)
    {
        points.Add(p);
        return points.Count - 1;
    }

    public void Cap(int[] ring, Vector3 center, bool top)
    {
        int c = Add(center);
        for (int i = 0; i < ring.Length; i++)
        {
            int a = ring[i], b = ring[(i + 1) % ring.Length];
            faces.Add(top ? (a, b, c) : (b, a, c));
        }
    }

    public void Band(int[] lower, int[] upper, int skip = -2)
    {
        for (int i = 0; i < lower.Length; i++)
        {
            int j = (i + 1) % lower.Length;
            if (i == skip || j == skip) continue;
            int a = lower[i], b = lower[j], c = upper[j], d = upper[i];
            if (Vector3.DistanceSquared(points[a], points[c]) <= Vector3.DistanceSquared(points[b], points[d]))
            {
                faces.Add((a, b, c));
                faces.Add((c, d, a));
            }
            else
            {
                faces.Add((a, b, d));
                faces.Add((b, c, d));
            }
        }
    }

    // Split hard edges but share smooth corners within each material.
    public Surface Pack(string role, int material, float crease, Func<Vector3, Vector3> warp)
    {
        var xyz = points.Select(p => Geometry.Snap(warp(p))).ToArray();
        var normals = new Vector3[faces.Count];
        var adjacent = new List<int>[xyz.Length];
        for (int i = 0; i < faces.Count; i++)
        {
            var (a, b, c) = faces[i];
            normals[i] = Vector3.Normalize(Vector3.Cross(xyz[b] - xyz[a], xyz[c] - xyz[a]));
            (adjacent[a] ??= []).Add(i);
            (adjacent[b] ??= []).Add(i);
            (adjacent[c] ??= []).Add(i);
        }
        var vertices = ImmutableArray.CreateBuilder<Vector3>();
        var outputNormals = ImmutableArray.CreateBuilder<Vector3>();
        var indices = new ushort[faces.Count * 3];
        float threshold = MathF.Cos(crease * MathF.PI / 180);
        // Group faces at each vertex by smooth edge connectivity, in fixed insertion order.
        for (int v = 0; v < xyz.Length; v++)
        {
            var pending = adjacent[v];
            if (pending == null) continue;
            var group = new List<int>();
            while (pending.Count != 0)
            {
                group.Clear();
                group.Add(pending[0]);
                pending.RemoveAt(0);
                for (int i = 0; i < group.Count; i++)
                {
                    int f = group[i];
                    for (int j = pending.Count - 1; j >= 0; j--)
                    {
                        int g = pending[j];
                        if (Vector3.Dot(normals[f], normals[g]) < threshold || !SharesEdge(faces[f], faces[g])) continue;
                        group.Add(g);
                        pending.RemoveAt(j);
                    }
                }
                Vector3 sum = Vector3.Zero;
                foreach (int i in group)
                {
                    sum += normals[i];
                    int corner = faces[i].A == v ? 0 : faces[i].B == v ? 1 : 2;
                    indices[i * 3 + corner] = checked((ushort)vertices.Count);
                }
                vertices.Add(xyz[v]);
                outputNormals.Add(Geometry.Snap(Vector3.Normalize(sum)));
            }
        }
        return new(role, material, vertices.ToImmutable(), outputNormals.ToImmutable(), [.. indices]);
    }

    private static bool SharesEdge((int, int, int) f, (int, int, int) g)
    {
        int In(int i) => i == g.Item1 || i == g.Item2 || i == g.Item3 ? 1 : 0;
        return In(f.Item1) + In(f.Item2) + In(f.Item3) == 2;
    }
}
