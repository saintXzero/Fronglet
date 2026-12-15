using System.Diagnostics;
using System.Security.Cryptography;
using Fronglet.Props;
using Fronglet.Props.Catalogue;
using static Review;

internal static class Export
{
    internal static IEnumerable<(string Name, Selection Request)> Samples()
    {
        foreach (var b in Registry.All)
        {
            if (b.Family == "woodland")
                foreach (var seed in Registry.Seeds) yield return (b.Id+"-"+seed,Selection.For(b.Id,seed));
            else if (b.Family == "site")
                foreach (var phase in new[] {"posts","frame","planks"})
                    yield return (b.Id+"-"+phase, Selection.For(b.Id,0,new(0,false,phase)));
            else yield return (b.Id,Selection.For(b.Id));
        }
        foreach (var id in new[] {"furniture.bed.house","furniture.bed.hall","building.house"})
            yield return (id+"-assigned",Selection.For(id,0,new(1,false,"none")));
        foreach (var id in new[] {"furniture.table.hall","furniture.table.restaurant","building.restaurant"})
            yield return (id+"-stock",Selection.For(id,0,new(0,true,"none")));
        yield return ("building.town_hall-mixed",Selection.For("building.town_hall",0,new(5,true,"none")));
        yield return ("building.town_hall-full",Selection.For("building.town_hall",0,new(7,true,"none")));
    }

    internal static object Layer(Part p) => new
    {
        p.Name, p.Id, p.Index, p.Offset, p.Materials, cost = Codec.Measure([p]),
        shape = Codec.ShapeKey(p), render = Codec.RenderKey(p),
        paint = p.Surfaces.Select(s => Codec.PaintKey(p.Materials[s.Material]))
    };

    internal static void Write(Library lib, string dest)
    {
        Directory.CreateDirectory(dest);
        var rows = new List<object>();
        var all = new List<Part>();
        var cache = new KitCache();
        foreach (var (name,request) in Samples())
        {
            var generated = Good(cache.Get(lib,request));
            string descriptor = name + ".kit.json";
            var frozen = Good(Codec.Freeze(generated));
            string snapshot = Codec.Json(frozen);
            File.WriteAllText(Path.Combine(dest,descriptor),snapshot);
            // The exporter uses the saved snapshot. No second procedural resolve.
            var kit = Good(Codec.Restore(File.ReadAllText(Path.Combine(dest,descriptor))));
            string file = name + ".glb";
            byte[] binary = KitGlb.Encode(kit);
            File.WriteAllBytes(Path.Combine(dest,file),binary);
            all.AddRange(kit.Parts);
            rows.Add(new
            {
                name, file, descriptor, kit.Binding, kit.Selection, kit.Bounds, kit.Sockets,
                contentSha256 = frozen.Sha256, glbSha256 = Convert.ToHexStringLower(SHA256.HashData(binary)),
                glbBytes = binary.Length, cost = Codec.Measure(kit.Parts),
                shell = kit.Binding.Family == "room" ? (Cost?)Codec.Measure(kit.Parts.Where(p => p.Index == null)) : null,
                parts = kit.Parts.Select(Layer).ToArray()
            });
        }
        foreach (var (_,request) in Samples()) Good(cache.Get(lib,request));
        var report = new
        {
            schemaVersion = 2, library = lib.RevisionKey, source = "Asse / original P0 visual kits",
            units = "0.01 XZ ground +Y up", projectedRiseDivisor = Registry.H, physicalActionApproach = (string?)null,
            cache = new {cache.Capacity,cache.ByteLimit,cache.Count,cache.Bytes,cache.Hits,cache.Misses,cache.Evictions},
            parts = all.Count, shapes = all.Select(Codec.ShapeKey).Distinct().Count(),
            renders = all.Select(Codec.RenderKey).Distinct().Count(), paints = all.SelectMany(p => p.Materials).Select(Codec.PaintKey).Distinct().Count(),
            expanded = Codec.Measure(all), perRender = Codec.Measure(all.DistinctBy(Codec.RenderKey)),
            perShape = Codec.Measure(all.DistinctBy(Codec.ShapeKey)), rows
        };
        File.WriteAllText(Path.Combine(dest,"catalogue.json"),Codec.Json(report));
        Console.WriteLine($"PASS {rows.Count} GLBs from restored snapshots, {Registry.All.Length} bindings, {report.shapes} shapes, {report.renders} renders, {report.paints} paints");
        Console.WriteLine($"Neutral bytes {report.expanded.Bytes} expanded, {report.perRender.Bytes} by render. Snapshot cache {cache.Hits}/{cache.Misses}/{cache.Evictions} hits/misses/evictions.");
    }

    internal static void Time(Library lib, string path)
    {
        var requests = Samples().Select(x => x.Request).ToList();
        var rows = new List<object>();
        foreach (var request in requests)
        {
            var cache = new KitCache();
            var kit = Good(cache.Get(lib,request));
            var frozen = Codec.Json(Good(Codec.Freeze(kit)));
            object Measure(Func<object> action)
            {
                const int warm = 4, runs = 32;
                for (int i = 0; i < warm; i++) GC.KeepAlive(action());
                var times = new double[runs];
                long start = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < runs; i++)
                {
                    long ticks = Stopwatch.GetTimestamp();
                    var result = action();
                    times[i] = Stopwatch.GetElapsedTime(ticks).TotalMilliseconds;
                    GC.KeepAlive(result);
                }
                long bytes = GC.GetAllocatedBytesForCurrentThread()-start;
                Array.Sort(times);
                return new { warm, runs, p50Ms = times[15], p95Ms = times[30], maxMs = times[^1], meanAllocatedBytes = bytes / runs };
            }
            rows.Add(new
            {
                request, resolve = Measure(() => Good(lib.Resolve(request))),
                restore = Measure(() => Good(Codec.Restore(frozen))),
                hit = Measure(() => Good(cache.Get(lib,request))), glb = Measure(() => KitGlb.Encode(kit))
            });
        }
        File.WriteAllText(path,Codec.Json(new { runtime = Environment.Version.ToString(), unit = "single thread, in memory, no upload or IO", rows }));
        Console.WriteLine($"PASS timing of {rows.Count} selections");
    }
}
