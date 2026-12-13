using System.Collections.Immutable;
using System.Numerics;
using static System.MathF;
using V = System.Numerics.Vector3;

namespace Fronglet.Props;

// Original Asse profiles. Work in a 45 degree drafting frame, in tenths of
// simulation units. Warp joined pieces together before calculating normals.
internal static class Woodland
{
    internal static Recipe Build(Descriptor d)
    {
        Shape shape = d.Choices;
        float angle = (45 + shape.Turn) * PI / 180;
        float cs = Cos(angle), sn = Sin(angle);
        V Transform(V p)
        {
            float x = p.X, y = p.Y, z = p.Z;
            switch (d.Generator)
            {
                case "tree":
                    float high = Math.Clamp((y - 268) / 108, 0, 1);
                    x += (shape.Profile - 1) * 28 * high * high;
                    y += (shape.Profile - 1) * (high * 8 - Math.Clamp((y - 130) / 75, 0, 1) * 5);
                    y += shape.Slope * .001f * x * Math.Clamp((y - 90) / 100, 0, 1);
                    break;
                case "bush":
                    y *= 1 + shape.Slope * .000012f * x;
                    break;
                case "stone":
                    y *= 1 + shape.Slope * .000024f * x;
                    break;
            }
            x *= shape.Width * 1e-6f;
            y *= shape.Height * 1e-6f;
            z *= shape.Depth * 1e-6f;
            return new(cs * x + sn * z, y, cs * z - sn * x);
        }

        MeshBuilder first = new(), second = new();
        ImmutableArray<Surface> surfaces;
        if (d.Generator == "tree")
        {
            MeshBuilder flush = new();
            Trunk(first);
            Crown(second, flush);
            surfaces = [first.Pack("trunk", 0, 32, Transform), second.Pack("canopy", 1, 26, Transform),
                flush.Pack("canopy", 2, 26, Transform)];
        }
        else if (d.Generator == "stone")
        {
            Rock(first, second, shape.Profile);
            surfaces = [first.Pack("stone", 0, 16, Transform), second.Pack("stone", 1, 16, Transform)];
        }
        else if (d.Generator == "bush")
        {
            Shrub(first, second, shape.Profile);
            surfaces = [first.Pack("bush", 0, 28, Transform), second.Pack("bush", 1, 28, Transform)];
        }
        else throw new Invalid(new("unsupported_generator", "generator", d.Generator));
        Bounds bounds = Geometry.Measure(surfaces);
        return new(d, bounds, [new("origin", surfaces[0].Role, V.Zero),
            new("top", surfaces[^1].Role, new V(0, bounds.Max.Y, 0))], surfaces);
    }

    private readonly record struct Section(float X, float Y, float Z, float Radius)
    {
        internal V Center => new(X, Y, Z);
    }

    private static readonly Section[] Stem = [
        new(0,0,0,22), new(-1,11,0,19), new(-4,38,-1,16), new(-7,77,-3,15),
        new(-4,106,-3,14), new(6,129,-6,12.5f), new(18,154,-9,11.5f),
        new(25,176,-10,11), new(24,198,-7,10), new(18,229,-11,8), new(9,282,-16,5)
    ];

    private static readonly Dictionary<int, (int Mid, Section[] Limb)> Forks = new()
    {
        [3] = (4, [new(-31, 107, 0, 11), new(-49, 127, 3, 9.5f), new(-69, 142, 5, 8.5f), new(-79, 164, 9, 7), new(-81, 203, 12, 5)]),
        [4] = (2, [new(-4, 137, -26, 9), new(-11, 155, -51, 8), new(3, 201, -70, 5)]),
        [5] = (0, [new(36, 153, -3, 10.5f), new(56, 162, 9, 9.3f), new(76, 181, 10, 8.5f), new(85, 223, 13, 5)]),
        [7] = (6, [new(15, 198, 16, 8), new(-6, 213, 38, 7), new(-14, 246, 57, 4)])
    };

    private static void Trunk(MeshBuilder m)
    {
        var rings = new int[Stem.Length][];
        for (int j = 0; j < Stem.Length; j++)
        {
            rings[j] = new int[8];
            for (int i = 0; i < 8; i++)
            {
                float a = i * PI / 4;
                float r = Stem[j].Radius * (j < 2 && i % 2 == 1 ? .9f : 1);
                rings[j][i] = m.Add(Stem[j].Center + new V(r * Cos(a), 0, -r * Sin(a)));
            }
        }
        m.Cap(rings[0], V.Zero, false);
        for (int j = 0; j < rings.Length - 1; j++)
        {
            var lo = rings[j];
            var hi = rings[j + 1];
            if (!Forks.TryGetValue(j, out var fork)) { m.Band(lo, hi); continue; }
            var (mid, branch) = fork;
            // Each branch shares the six edges of an opening in the parent ring.
            m.Band(lo, hi, mid);
            int l = (mid + 7) % 8, r = (mid + 1) % 8;
            int[] last = [lo[l], lo[mid], lo[r], hi[r], hi[mid], hi[l]];
            V previous = (Stem[j].Center + Stem[j + 1].Center) * .5f;
            V side = V.Cross(V.UnitY, new(Cos(mid * PI / 4), 0, -Sin(mid * PI / 4)));
            for (int k = 0; k < branch.Length; k++)
            {
                var current = branch[k];
                V axis = V.Normalize(branch[Math.Min(k + 1, branch.Length - 1)].Center - previous);
                V low = V.Normalize(V.Cross(side, axis)), across = V.Cross(axis, low);
                var ring = new int[6];
                for (int i = 0; i < 6; i++)
                {
                    float a = (i - 1) * PI / 3;
                    ring[i] = m.Add(current.Center + (low * Cos(a) + across * Sin(a)) * current.Radius);
                }
                m.Band(last, ring);
                last = ring;
                previous = current.Center;
            }
            m.Cap(last, previous, true);
        }
        m.Cap(rings[^1], Stem[^1].Center, true);
    }

    private static readonly (int[] Reach, int[] Edge)[] Contours = [
        ([99,100,80,99,94,76,98,102,93,78,101,96], [1,-6,8,3,0,7,-6,-1,2,9,0,2]),
        ([90,101,98,78,96,99,80,95,101,97,76,99], [5,0,-4,5,6,2,8,3,-2,-6,7,-2]),
        ([97,79,101,96,79,100,96,98,77,95,101,96], [3,7,-3,-6,6,1,-2,2,7,5,-2,-4])
    ];
    private static readonly (float H, float W, float Turn, float Amount)[] Levels =
        [(-.74f, .69f, 4, .75f), (-.32f, 1, 0, 1), (.20f, .95f, 2, .78f), (.69f, .72f, 9, .32f)];

    private static void Lobe(MeshBuilder m, V center, V size, float heading, Vector2 lean, Vector2 slope, int contour,
        bool rooted = false)
    {
        var (reach, edge) = Contours[contour];
        int[]? last = null;
        foreach (var (h, width, twist, amount) in Levels)
        {
            int[] ring = new int[12];
            for (int i = 0; i < ring.Length; i++)
            {
                float a = (heading + twist + 30 * i) * PI / 180;
                float u = Cos(a), v = -Sin(a), radius = width * (1 + (reach[i] * .01f - 1) * amount);
                if (rooted && last == null)
                {
                    ring[i] = m.Add(new(37 * u, 0, 32 * v));
                    continue;
                }
                float y = size.Y * h + (slope.X * u + slope.Y * v) * width + edge[i] * size.Y * .025f * amount;
                ring[i] = m.Add(center + new V(size.X * u * radius + lean.X * h, y, size.Z * v * radius + lean.Y * h));
            }
            if (last == null) m.Cap(ring, center - new V(lean.X, size.Y, lean.Y), false);
            else m.Band(last, ring);
            last = ring;
        }
        m.Cap(last!, center + new V(lean.X, size.Y, lean.Y), true);
    }

    private static void Pair(MeshBuilder m, V start, V normal, V a, float widthA, V b, float widthB)
    {
        void Bud(V tip, float width)
        {
            V origin = V.Lerp(start, tip, .03f);
            V d = tip - origin;
            V across = V.Normalize(V.Cross(normal, d)), up = V.Cross(V.Normalize(d), across);
            int[] Ring(float t, float scale, float offset)
            {
                V c = origin + d * t + up * (offset * width);
                float r = width * scale;
                return [m.Add(c + across * r), m.Add(c + up * (.65f * r)),
                    m.Add(c - across * r), m.Add(c - up * (.55f * r))];
            }
            var low = Ring(.40f, 1, .20f);
            var high = Ring(.74f, .82f, .22f);
            m.Cap(low, origin, false);
            m.Band(low, high);
            m.Cap(high, tip, true);
        }
        Bud(a, widthA);
        Bud(b, widthB);
    }

    private static void Crown(MeshBuilder green, MeshBuilder leaf)
    {
        Lobe(green, new(18, 239, -62), new(85, 68, 68), 7, new(-10, 4), new(-10, 3), 1);
        Lobe(leaf, new(-56, 275, -29), new(70, 53, 65), -9, new(-5, 10), new(12, -4), 0);
        Lobe(green, new(-80, 226, 11), new(62, 48, 62), 18, new(10, -5), new(13, 6), 2);
        Lobe(green, new(75, 251, 17), new(65, 58, 66), -6, new(-9, -9), new(-14, 3), 0);
        Lobe(green, new(-18, 255, 58), new(68, 56, 64), 38, new(7, -5), new(-6, -8), 1);
        Lobe(leaf, new(22, 319, -3), new(76, 61, 72), -18, new(10, -6), new(-6, 4), 2);
        Lobe(leaf, new(73, 257, 65), new(48, 41, 40), 16, new(-8, 2), new(-10, 4), 0);
        Pair(leaf, new(-101, 274, -2), new(-.3f, .9f, 1), new(-141, 257, 6), 14, new(-112, 243, 40), 15);
        Pair(leaf, new(-19, 285, 95), new(0, .7f, 1), new(-60, 266, 108), 13, new(-6, 252, 131), 16);
        Pair(green, new(-89, 227, 49), new(0, .2f, 1), new(-118, 195, 59), 13, new(-77, 180, 59), 18);
        Pair(leaf, new(31, 353, -36), new(0, 1, 1), new(-2, 355, -74), 12, new(77, 371, -60), 16);
        Pair(green, new(99, 263, 29), new(.7f, .6f, 1), new(136, 233, 54), 17, new(135, 278, 41), 14);
        Pair(leaf, new(19, 270, -106), new(0, .5f, -1), new(-26, 250, -124), 15, new(34, 232, -138), 16);
    }

    // Broad lower skirt, a raised central rosette and three pairs of folded tips.
    private static void Shrub(MeshBuilder dark, MeshBuilder light, int profile)
    {
        int lift = (profile - 1) * 10;
        Lobe(dark, new(0, 39, 0), new(68, 39, 58), 5, new(0, 0), new(3, -2), profile, true);
        Lobe(dark, new(-40, 47 + lift, -4), new(46, 34, 40), -5, new(4, 3), new(5, 2), 1);
        Lobe(light, new(36, 48 - lift, 8), new(47, 33, 45), 12, new(-2, 1), new(-4, 1), 0);
        Lobe(light, new(-5, 76, -14), new(53, 38, 44), 0, new(lift, 1), new(-3, 4), 2);
        Pair(light, new(-42, 58 + lift, 12), new(0, 1, 1), new(-76, 52 + lift, 36), 12, new(-47, 39 + lift, 48), 11);
        Pair(dark, new(4, 51, 31), new(0, 1, 1), new(-24, 74, 60), 13, new(20, 66, 63), 12);
        Pair(light, new(-9, 92, -24), new(0, 1, 1), new(-44, 119, -33), 13, new(9, 130, -34), 14);
    }

    // A clipped, sloping slab with a small attached flake. No face-based color noise.
    private static readonly (int X, int Z, int Cut)[][] Outlines = [
        [(78,6,6), (50,-41,3), (-5,-52,-1), (-63,-31,-6), (-76,-4,-9), (-42,39,0), (6,48,1), (64,29,5)],
        [(61,5,8), (57,-35,12), (11,-54,5), (-46,-43,-5), (-67,-11,-8), (-40,44,0), (-3,56,1), (41,41,4)],
        [(69,8,1), (32,-49,-8), (-19,-55,-12), (-49,-20,-6), (-54,1,1), (-37,44,9), (12,55,14), (48,36,6)]
    ];

    private static void Rock(MeshBuilder body, MeshBuilder flake, int profile)
    {
        void Slab(MeshBuilder m, V center, float size, int style)
        {
            int[] Ring(float width, float height, float skew)
            {
                var ring = new int[Outlines[style].Length];
                for (int i = 0; i < ring.Length; i++)
                {
                    var (x, z, cut) = Outlines[style][i];
                    float h = height + cut * (height / 65);
                    // The exposed edge of the small flake meets the floor.
                    if (height == 0 && size < 1 && x > 0) h = -center.Y / size;
                    ring[i] = m.Add(center + new V(x * width + skew * (style - 1), h, z * width + skew * .4f) * size);
                }
                return ring;
            }
            var baseRing = Ring(.78f, 0, 0);
            var belt = Ring(1, 17, 1);
            var rim = Ring(.68f - style * .12f, 52 + style * 9, 12);
            m.Cap(baseRing, center, false);
            m.Band(baseRing, belt);
            if (size == 1)
            {
                var shoulder = Ring(.92f - style * .08f, 39 + style * 5, 5);
                m.Band(belt, shoulder);
                m.Band(shoulder, rim);
            }
            else m.Band(belt, rim);
            m.Cap(rim, center + new V(10 * (style - 1), 56 + style * 11, 0) * size, true);
        }
        Slab(body, V.Zero, 1, profile);
        Slab(flake, new V(47, 3, 28 - 10 * profile), .44f, 2 - profile);
    }
}
