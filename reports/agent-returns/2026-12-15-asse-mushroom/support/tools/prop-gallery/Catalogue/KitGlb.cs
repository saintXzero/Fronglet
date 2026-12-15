using System.Text;
using System.Text.Json;
using Fronglet.Props;
using Fronglet.Props.Catalogue;

// Only translates already validated neutral surfaces to glTF. No authored geometry here.
// Buffer layout follows Asse's original v1 gallery writer. Separate entry point.
internal static class KitGlb
{
    internal static byte[] Encode(Kit kit)
    {
        using var buffer = new MemoryStream();
        using var bin = new BinaryWriter(buffer, Encoding.UTF8, true);
        var views = new List<object>();
        var accessors = new List<object>();

        int Store(Surface s, string field)
        {
            while (buffer.Position % 4 != 0) bin.Write((byte)0);
            long start = buffer.Position;
            bool indices = field == "indices";
            var values = field == "POSITION" ? s.Positions : s.Normals;
            if (indices)
            {
                foreach (ushort index in s.Indices) bin.Write(index);
            }
            else
            {
                foreach (var v in values) { bin.Write(v.X); bin.Write(v.Y); bin.Write(v.Z); }
            }
            int id = views.Count;
            views.Add(new { buffer = 0, byteOffset = start, byteLength = buffer.Position - start, target = indices ? 34963 : 34962 });
            if (indices)
                accessors.Add(new { bufferView = id, componentType = 5123, count = s.Indices.Length, type = "SCALAR" });
            else
                accessors.Add(new
                {
                    bufferView = id,
                    componentType = 5126,
                    count = values.Length,
                    type = "VEC3",
                    min = new[] { values.Min(p => p.X), values.Min(p => p.Y), values.Min(p => p.Z) },
                    max = new[] { values.Max(p => p.X), values.Max(p => p.Y), values.Max(p => p.Z) }
                });
            return id;
        }

        static double[] Linear(string hex)
        {
            double LinearChannel(int i)
            {
                double c = Convert.ToInt32(hex.Substring(i, 2), 16) / 255.0;
                return c <= .04045 ? c / 12.92 : Math.Pow((c + .055) / 1.055, 2.4);
            }
            return [LinearChannel(1), LinearChannel(3), LinearChannel(5), 1];
        }
        var paints = kit.Parts.SelectMany(p => p.Materials).Distinct().ToList();
        var nodes = new List<object> { new { name = "PropRoot", children = Enumerable.Range(1, kit.Parts.Length).ToArray() } };
        var meshes = new List<object>();
        var index = new Dictionary<string,int>();
        foreach (var part in kit.Parts)
        {
            string key = Codec.RenderKey(part);
            if (!index.TryGetValue(key,out int mesh))
            {
                mesh = meshes.Count;
                index.Add(key,mesh);
                var primitives = part.Surfaces.Select(s => new
                {
                    attributes = new { POSITION = Store(s,"POSITION"), NORMAL = Store(s,"NORMAL") },
                    indices = Store(s,"indices"), material = paints.IndexOf(part.Materials[s.Material]), mode = 4
                }).ToArray();
                meshes.Add(new { name = "kit_" + key[..16], primitives });
            }
            nodes.Add(new { name = part.Name, mesh, translation = new[] { part.Offset.X, part.Offset.Y, part.Offset.Z } });
        }
        var materials = paints.Select(m => new
        {
            name = m.Id,
            alphaMode = "OPAQUE",
            doubleSided = false,
            pbrMetallicRoughness = new { baseColorFactor = Linear(m.Color), metallicFactor = 0, roughnessFactor = m.RoughnessPermille / 1000.0 }
        });
        var json = JsonSerializer.SerializeToUtf8Bytes(new
        {
            asset = new { version = "2.0", generator = "Fronglet.Props.Catalogue / Asse v2" },
            extensionsUsed = new[] { "GODOT_single_root" },
            scene = 0,
            scenes = new[] { new { nodes = new[] { 0 } } },
            nodes,
            meshes,
            materials,
            accessors,
            bufferViews = views,
            buffers = new[] { new { byteLength = buffer.Length } }
        });
        using var output = new MemoryStream();
        using var w = new BinaryWriter(output);
        int Aligned(int n) => (n + 3) & ~3;
        w.Write(0x46546C67);
        w.Write(2);
        w.Write(28 + Aligned(json.Length) + Aligned((int)buffer.Length));
        w.Write(Aligned(json.Length));
        w.Write(0x4E4F534A);
        w.Write(json);
        while (output.Position % 4 != 0) w.Write((byte)32);
        w.Write(Aligned((int)buffer.Length));
        w.Write(0x004E4942);
        w.Write(buffer.GetBuffer(), 0, (int)buffer.Length);
        while (output.Position % 4 != 0) w.Write((byte)0);
        return output.ToArray();
    }
}
