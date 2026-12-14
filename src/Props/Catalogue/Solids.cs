using System.Collections.Immutable;
using System.Numerics;

namespace Fronglet.Props.Catalogue;

// Per-part paint batches. XZ outlines wind counterclockwise as seen from above.
// Heights are projected rises for room parts, physical logical units for loose items.
internal sealed class Solids(Spec spec)
{
    private readonly MeshBuilder[] batches = spec.Colors.Select(_ => new MeshBuilder()).ToArray();

    private void Sweep(int shade, Vector3[][] rings)
    {
        var mesh = batches[shade];
        int[]? previous = null;
        static Vector3 Center(Vector3[] r) => r.Aggregate(Vector3.Zero, (a, b) => a + b) / r.Length;
        foreach (var ring in rings)
        {
            var next = ring.Select(mesh.Add).ToArray();
            if (previous == null) mesh.Cap(next, Center(ring), false);
            else mesh.Band(previous, next);
            previous = next;
        }
        mesh.Cap(previous!, Center(rings[^1]), true);
    }

    private static Vector3[] Rectangle(float x, float z, float w, float d, float y) =>
        [new(x,y,z), new(x,y,z+d), new(x+w,y,z+d), new(x+w,y,z)];

    public void Box(int shade, float x, float z, float w, float d, float bottom, float top, float inset = 0) =>
        Sweep(shade, [Rectangle(x,z,w,d,bottom), Rectangle(x+inset,z+inset,w-2*inset,d-2*inset,top)]);

    public void Bar(int shade, float x, float z, float endX, float endZ, float width, float bottom, float top)
    {
        var u = Vector2.Normalize(new Vector2(endX - x, endZ - z)) * (width / 2);
        Vector3[] Ring(float y) => [new(x+u.Y,y,z-u.X), new(x-u.Y,y,z+u.X),
                                    new(endX-u.Y,y,endZ+u.X), new(endX+u.Y,y,endZ-u.X)];
        Sweep(shade, [Ring(bottom), Ring(top)]);
    }

    // Successive horizontal rings permit a full silhouette without texture maps.
    public void Oval(int shade, int sides, float x, float z, params (float Y, float Rx, float Rz)[] profile)
    {
        var rings = new Vector3[profile.Length][];
        for (int j = 0; j < rings.Length; j++)
        {
            var (h, rx, rz) = profile[j];
            rings[j] = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                var (sin, cos) = MathF.SinCos(i * MathF.Tau / sides);
                rings[j][i] = new(x + rx * cos, h, z - rz * sin);
            }
        }
        Sweep(shade, rings);
    }

    public void Log(int shade, float start, float end, float radius)
    {
        Vector3[] Ring(float x) => Enumerable.Range(0,8).Select(i =>
        {
            var (sin, cos) = MathF.SinCos((i + .5f) * MathF.PI / 4);
            return new Vector3(x, 2.45f - radius * cos, -radius * sin);
        }).ToArray();
        Sweep(shade, [Ring(start),Ring(end)]);
    }

    public Part Finish(IReadOnlyDictionary<string, Material> palette)
    {
        bool loose = spec.Id.StartsWith("item.", StringComparison.Ordinal);
        Vector3 Export(Vector3 p) => loose ? p / 100 : Registry.Local(p.X, p.Y, p.Z);
        return new(spec.Name, spec.Id, spec.Index, spec.Offset, [.. spec.Colors.Select(c => palette[c])],
            [.. batches.Select((m,i) => m.Pack(spec.Name + "/" + spec.Colors[i], i, loose ? 38 : 28, Export))]);
    }
}
