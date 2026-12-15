using System.Collections.Immutable;
using System.Numerics;
using System.Text.Json;
using Fronglet.Props;
using Fronglet.Props.Catalogue;
using Fronglet.PropWorld;
using Fronglet.Simulation;

internal static class Checks
{
    private static int assertions;
    private static void Check(bool yes, string why)
    {
        if (!yes) throw new InvalidOperationException(why);
        assertions++;
    }
    private static Instance Find(Projection projection, string domain, Guid id) =>
        projection.Instances.Single(x => x.Identity.Domain == domain && x.Identity.Id == id.ToString("N"));
    private static Instance Find(Projection projection, int food) =>
        projection.Instances.Single(x => x.Identity.Domain == "food" && x.Identity.Id == food.ToString(System.Globalization.CultureInfo.InvariantCulture));
    private static bool Close(Vector3 a, Vector3 b) => Vector3.Distance(a, b) < .00001f;
    private static string RecipeMap(Projection p) => Codec.Json(p.Instances.Select(i => new { i.Identity, i.RecipeHash, i.Fallback }));
    private static PresentationManifest Manifest(Reconciliation r)
    {
        Check(r.Manifest != null, "Expected a manifest");
        return r.Manifest!;
    }
    private static void AllSupported(Projection p)
    {
        Check(p.Issues.IsEmpty, "Unexpected projection issues: " + string.Join(",", p.Issues));
        Check(p.Instances.All(i => i.Supported), "Unexpected unsupported input: " + string.Join(",", p.Instances.Where(i => !i.Supported).Select(i => i.Kind + ":" + i.Fallback)));
        Check(p.Instances.Select(i => i.Identity).Distinct().Count() == p.Instances.Length, "Duplicate projected source identity");
    }
    private static void DirectParity(Projection p, Library library)
    {
        foreach (var group in p.Instances.Where(i => i.Supported).GroupBy(i => i.RecipeHash))
        {
            var first = group.First();
            Check(group.All(i => ReferenceEquals(i.Kit, first.Kit)), "Identical kits must share one immutable reference in the result");
            var direct = Cli.Good(library.Resolve(first.Kit!.Selection));
            var frozen = Cli.Good(Codec.Freeze(direct));
            Check(frozen.Sha256 == first.RecipeHash, "Direct catalogue parity");
            var restored = Cli.Good(Codec.Restore(Codec.Json(frozen)));
            Check(Codec.Key(restored) == frozen.Sha256, "Exact catalogue round trip");
        }
    }
    internal static void Run(Library library, string? dest)
    {
        var bridge = new WorldBridge(library, capacity: 2);
        Check(WorldBridge.WoodlandSeed(new("sample-world", "prop", "12345678123412341234123456789abc"), "fieldstone") == 1UL, "Independent ASCII hash/pool golden");
        var w = new SimulationWorld(new() { Seed = 4317, Mode = "mock", InitialPopulation = 2, AutosaveEnabled = false });
        // Real source entities and stock; no game/model activation. These are disposable fixtures.
        foreach (string kind in SimulationWorld.BuildingKinds)
        {
            var plot = w.Terrain.Plots.OrderBy(p => p.X).ThenBy(p => p.Y).First(p => w.CanPlaceBuilding(kind, p.Center));
            var room = w.PlaceBuilding(kind, plot.Center) ?? throw new InvalidOperationException("Could not place fixture room.");
            if (kind == "house") Check(w.AssignHouse(room.Id, w.Creatures[0].Id), "Fixture house assignment");
            if (kind == "restaurant") room.Stock["bread"] = 2;
            if (kind == "workshop") room.Stock["timber"] = 2;
        }
        foreach (var foodKind in SimulationWorld.FoodTypes) Check(w.PlaceFood(w.Creatures[0].Position, foodKind), "Fixture food " + foodKind);
        foreach (var item in ItemCatalog.Kinds) Check(w.SpawnWorldItem(item, 1, w.Creatures[0].Position) != null, "Fixture loose item " + item);
        var save = WorldSnapshots.Capture(w);
        var stamp = Cli.Stamp(save);
        var before = Cli.Bytes(save);
        var rng = w.RandomState;
        var totals = w.TimberTotals();
        var first = bridge.Reconcile(save, stamp);
        var a = first.Projection;
        var ma = Manifest(first);
        AllSupported(a);
        Check(a.Instances.Length == save.Props!.Count + save.Foods.Count(f => f.Portions > 0) + save.Economy!.DroppedItems.Count + save.Gameplay!.Buildings.Count, "Exactly one per live source, room parts not extra instances");
        Check(a.Instances.Where(x => x.Identity.Domain == "drop").Select(x => x.Kind).Order().SequenceEqual(ItemCatalog.Kinds.Order()), "All 13 dropped-item bindings");
        Check(a.Instances.Where(x => x.Identity.Domain == "food").Select(x => x.Kind).Distinct().Order().SequenceEqual(SimulationWorld.FoodTypes.Order()), "All seven food bindings");
        Check(a.Instances.Where(x => x.Kind == "mushroom").All(x => x.Kit!.Selection.GeneratorVersion == 2), "Owner-approved mushroom v2 on fresh import");
        Check(a.Instances.Where(x => x.Identity.Domain == "prop").All(x => Registry.Seeds.Contains(x.Kit!.Selection.Seed)), "Woodland seed pool only");
        Check(a.Instances.Where(x => x.Identity.Domain is "food" or "drop").All(x => x.Kit!.Selection.Seed == 0), "Fixed kit seed zero");
        Check(a.Instances.Where(x => x.Identity.Domain == "food").All(x => x.Identity.WorldKey == stamp.WorldKey), "Food world namespace");
        DirectParity(a, library);
        Check(before.SequenceEqual(Cli.Bytes(save)) && before.SequenceEqual(Cli.Bytes(WorldSnapshots.Capture(w))), "No snapshot or live-world mutation");
        Check(w.RandomState == rng && w.TimberTotals() == totals, "No RNG or resource changes");
        Check(bridge.CacheStats.Count <= 2 && bridge.CacheStats.Bytes <= bridge.CacheStats.ByteLimit && bridge.CacheStats.Evictions > 0, "Bounded cache eviction");
        Check(new WorldBridge(library, byteLimit: 1).Project(save, stamp).Instances.Length == a.Instances.Length, "Oversize cache entries do not remove presentation");

        Check(ManifestCodec.TryRead(ManifestCodec.Write(ma), out var loaded, out _), "Read manifest");
        var reload = bridge.Reload(JsonSerializer.Deserialize<WorldSave>(before)!, stamp, loaded!);
        Check(ManifestCodec.Write(Manifest(reload)) == ManifestCodec.Write(ma), "Byte-exact manifest checkpoint reload");
        Check(RecipeMap(reload.Projection) == RecipeMap(a), "Recipe reload parity");
        var restoredWorld = WorldSnapshots.Restore(JsonSerializer.Deserialize<WorldSave>(before)!);
        var recaptured = WorldSnapshots.Capture(restoredWorld);
        Check(RecipeMap(bridge.Project(recaptured, Cli.Stamp(recaptured))) == RecipeMap(a), "Core save restore parity");
        var shuffled = save with { Props = save.Props.AsEnumerable().Reverse().ToList(), Foods = save.Foods.AsEnumerable().Reverse().ToList(), RandomState = save.RandomState ^ 0x1234UL,
            Economy = save.Economy with { DroppedItems = save.Economy.DroppedItems.AsEnumerable().Reverse().ToList() },
            Gameplay = save.Gameplay with { Buildings = save.Gameplay.Buildings.AsEnumerable().Reverse().ToList() } };
        Check(RecipeMap(bridge.Project(shuffled, Cli.Stamp(shuffled))) == RecipeMap(a), "Reorder and RNG independence");
        var otherWorld = bridge.Project(save, Cli.Stamp(save, "different-world"));
        Check(!otherWorld.Instances.Select(x => x.Identity).Intersect(a.Instances.Select(x => x.Identity)).Any(), "World namespace separation");

        var rock = save.Props.First(p => p.Kind == "rock");
        var tree = save.Props.First(p => p.Kind == "tree");
        var movedPosition = w.Terrain.Plots.OrderBy(p => p.X).ThenBy(p => p.Y).First(p => w.CanWalk(p.Center) && p.Center != new Vector2(rock.X, rock.Y)).Center;
        Check(w.BeginPickup(rock.Id), "Real rock pickup");
        Check(w.ReleasePickup(rock.Id, movedPosition) == movedPosition, "Real rock move");
        Check(w.Expand(true) != null, "Real world expansion");
        var expanded = WorldSnapshots.Capture(w);
        var b = bridge.Reconcile(expanded, Cli.Stamp(expanded), ma, stamp);
        var mb = Manifest(b);
        Check(Find(b.Projection, "prop", rock.Id).RecipeHash == Find(a, "prop", rock.Id).RecipeHash, "Moved stone recipe unchanged");
        Check(Find(b.Projection, "prop", rock.Id).Origin != Find(a, "prop", rock.Id).Origin, "Moved stone transform changed");
        foreach (var i in a.Instances) Check(b.Projection.Instances.Single(x => x.Identity == i.Identity).RecipeHash == i.RecipeHash, "Expansion preserves prior recipes");
        // Explicit snapshot edits simulate authoritative downstream changes, not a claim that the
        // game has executed harvest/consumption behavior. The bridge never writes them.
        var food = expanded.Foods.First(f => f.Portions > 0);
        var drop = expanded.Economy!.DroppedItems.First(x => x.Kind == "timber");
        var changed = expanded with
        {
            Props = expanded.Props!.Where(p => p.Id != tree.Id).ToList(),
            Foods = expanded.Foods.Select(f => f.Id == food.Id ? f with { Portions = 0 } : f).ToList(),
            Economy = expanded.Economy with { DroppedItems = expanded.Economy.DroppedItems.Select(x => x.Id == drop.Id ? x with { Quantity = 3 } : x).ToList() }
        };
        var c = bridge.Reconcile(changed, Cli.Stamp(changed), mb, mb.Stamp);
        var mc = Manifest(c);
        Check(!c.Projection.Instances.Any(i => i.Identity.Id == tree.Id.ToString("N") && i.Identity.Domain == "prop"), "Tree removal prunes instance");
        Check(!c.Projection.Instances.Any(i => i.Identity == Find(a, food.Id).Identity), "Depleted food pruned");
        Check(!mc.Entries.Any(e => e.Identity == Find(a, food.Id).Identity || e.Identity == Find(a, "prop", tree.Id).Identity), "Deleted identities pruned from manifest");
        Check(Find(c.Projection, "drop", drop.Id).State.Quantity == 3 && Find(c.Projection, "drop", drop.Id).RecipeHash == Find(a, "drop", drop.Id).RecipeHash, "Quantity is state not recipe");
        Check(mc.Recipes.Length == mc.Entries.Where(e => e.RecipeHash != null).Select(e => e.RecipeHash).Distinct().Count(), "No unreferenced frozen kits");
        Check(RecipeMap(bridge.Reload(save, stamp, ma).Projection) == RecipeMap(a), "Rollback uses matching old checkpoint and restores deleted instances");
        Check(bridge.Reload(save, stamp, mc).Manifest == null, "Wrong rollback sidecar fails closed");
        Check(bridge.Reload(changed, stamp, ma).Manifest == null, "Same checkpoint with different authoritative identity set rejected");
        Check(bridge.Reconcile(save, stamp, ma, new(stamp.WorldKey, "wrong")).Projection.Instances.All(x => !x.Supported), "Wrong prior fingerprint fallback");
        Check(bridge.Reload(save, stamp, ma with { SchemaVersion = 2 }).Manifest == null, "Unknown manifest schema fallback");
        Check(bridge.Reload(save, stamp, ma with { LibraryRevision = "wrong" }).Manifest == null, "Library revision fallback");
        Check(bridge.Reload(save, stamp, ma with { ContractRevision = "future" }).Manifest == null, "Generator contract revision fallback");
        Check(bridge.Reload(save, stamp, ma with { Recipes = ma.Recipes.SetItem(0, ma.Recipes[0] with { FrozenJson = "{}" }) }).Manifest == null, "Malformed frozen kit fallback");
        Check(!ManifestCodec.TryRead("{", out _, out _), "Malformed manifest JSON rejected");
        Check(bridge.Reconcile(save, Cli.Stamp(save, "other"), ma, stamp).Manifest == null, "Cross-world sidecar rejected");
        Check(bridge.Reconcile(save, stamp, null, stamp).Manifest == null, "Missing expected sidecar never silently imports");

        var reused = save with { Props = save.Props.Select(p => p.Id == rock.Id ? p with { Kind = "tree" } : p).ToList() };
        var mismatch = bridge.Reconcile(reused, Cli.Stamp(reused), ma, stamp);
        Check(Find(mismatch.Projection, "prop", rock.Id).Fallback == "identity_reuse_or_stage_mismatch", "Changed kind on same ID rejected");
        Check(!Find(bridge.Reload(reused, Cli.Stamp(reused), Manifest(mismatch)).Projection, "prop", rock.Id).Supported, "Fallback persists across checkpoints");
        var rid = Find(a, "prop", rock.Id).Identity;
        var oldTokens = new Dictionary<SourceIdentity, string> { [rid] = "birth-1" };
        var tokenManifest = Manifest(bridge.Reconcile(save, stamp, incarnations: oldTokens));
        var newTokens = new Dictionary<SourceIdentity, string> { [rid] = "birth-2" };
        Check(!Find(bridge.Reload(save, stamp, tokenManifest, newTokens).Projection, "prop", rock.Id).Supported, "Caller-supplied same-kind ID reuse detected");
        var invalid = save with { Props = [.. save.Props, rock, new(Guid.Parse("f3e85c26-faf2-45b0-a915-5bc884d02918"), "unmapped", 10, 10)] };
        var invalidResult = bridge.Project(invalid, Cli.Stamp(invalid));
        Check(Find(invalidResult, "prop", rock.Id).Fallback == "duplicate_identity", "Duplicate ID fails closed");
        Check(invalidResult.Instances.Any(i => i.Fallback == "unmapped_kind"), "Unknown binding fallback");
        Check(bridge.Project(save with { Version = 100 }, stamp).Issues.Contains("unsupported_world_version"), "Unsupported world version");
        Check(bridge.Project(save with { Economy = save.Economy with { Version = 100 } }, stamp).Issues.Contains("unsupported_subsnapshot_version"), "Unsupported subsystem version");
        Check(bridge.Reconcile(save with { Version = 1, Props = null }, stamp).Manifest == null, "Legacy missing identities not invented or frozen");
        LegacyMushroom(library, bridge, save, stamp, ma);
        RoomParts(a);
        var hall = Hall(library, bridge);
        var allBindings = a.Instances.Concat(hall.Result.Projection.Instances).SelectMany(i => i.Parts.Select(p => p.Geometry.Id).Append(i.Kit!.Selection.Id)).Append(hall.SiteBinding).Distinct().Order().ToArray();
        Check(allBindings.SequenceEqual(Registry.All.Select(x => x.Id).Order()), "Every current P0 binding represented by instance or existing assembly part");
        if (dest != null)
        {
            Cli.WriteOutput(Path.Combine(dest, "world"), first, bridge);
            Cli.WriteOutput(Path.Combine(dest, "hall"), hall.Result, bridge);
            File.WriteAllBytes(Path.Combine(dest, "world", "snapshot.json"), before);
            File.WriteAllBytes(Path.Combine(dest, "hall", "snapshot.json"), Cli.Bytes(hall.Save));
            File.WriteAllText(Path.Combine(dest, "timings.json"), Codec.Json(Cli.Measure(library, save, stamp, ma)));
        }
        Console.WriteLine($"PASS {assertions} assertions; base instances={a.Instances.Length}, unique kits={a.UniqueKits}; hall instances={hall.Result.Projection.Instances.Length}, unique kits={hall.Result.Projection.UniqueKits}");
        Console.WriteLine(Codec.Json(Cli.Measure(library, save, stamp, ma)));
    }

    private static void LegacyMushroom(Library library, WorldBridge bridge, WorldSave save, WorldStamp stamp, PresentationManifest manifest)
    {
        var original = Cli.Good(Codec.Freeze(Cli.Good(library.Resolve(Selection.For("item.mushroom")))));
        var approved = Cli.Good(Codec.Freeze(Cli.Good(library.Resolve(Selection.MushroomV2()))));
        Check(original.Sha256 != approved.Sha256, "Legacy and approved mushroom differ");
        var legacy = manifest with
        {
            Entries = [.. manifest.Entries.Select(e => e.RecipeHash == approved.Sha256 ? e with { RecipeHash = original.Sha256 } : e)],
            Recipes = [.. manifest.Recipes.Where(r => r.Hash != approved.Sha256), new ManifestRecipe(original.Sha256, Codec.Json(original))]
        };
        var legacyResult = bridge.Reload(save, stamp, legacy);
        Check(legacyResult.Manifest != null && legacyResult.Projection.Instances.Where(i => i.Kind == "mushroom").All(i => i.RecipeHash == original.Sha256 && i.Kit!.Selection.GeneratorVersion == 1), "Saved v1 mushroom retained, no silent upgrade");
        var extra = save with { Foods = [.. save.Foods, new FoodSave(100000, save.Foods[0].X, save.Foods[0].Y, 1, "mushroom")] };
        var changed = bridge.Reconcile(extra, Cli.Stamp(extra), Manifest(legacyResult), stamp);
        Check(Find(changed.Projection, 100000).RecipeHash == approved.Sha256, "New mushroom uses approved v2 without rewriting legacy recipes");
        Check(changed.Projection.Instances.Where(i => i.Kind == "mushroom" && i.Identity.Id != "100000").All(i => i.RecipeHash == original.Sha256), "Legacy and current recipe coexist");
    }

    private static void RoomParts(Projection p)
    {
        // Independent expected source rectangles/rises from RoomPresentation, not computed from Registry.
        var source = new Dictionary<string, (int X, int Z, int W, int D, int Rise)[]>
        {
            ["house"] = [(8,8,30,17,7),(45,43,10,10,10)],
            ["town_hall"] = [(4,4,25,14,5),(4,22,25,14,5),(4,40,25,14,5),(37,8,17,14,10),(34,33,20,15,8)],
            ["workshop"] = [(7,9,46,13,11),(33,31,12,10,8),(8,42,12,11,7)],
            ["restaurant"] = [(7,8,24,13,13),(31,35,20,17,8),(46,9,8,9,7)]
        };
        foreach (var room in p.Instances.Where(i => i.Stage == "room"))
        {
            var expected = source[room.Kind];
            Check(room.Parts.Length == room.Kit!.Parts.Length && room.Parts.Length == expected.Length + 5, "No room geometry double emission");
            Check(room.LogicalWidth == 60 && room.LogicalDepth == 60 && Close(room.Origin, new((room.LogicalX - 10) / 100, 0, (room.LogicalY - 10) / 100)), "Room footprint and origin");
            Check(!room.CompleteShell && !room.HasRoof && !room.HasDoor && !room.SupportsWallFade && room.HasRegisteredWindowOpenings, "Explicit partial-shell capability");
            Check(room.Parts.Select(x => x.Identity).Distinct().Count() == room.Parts.Length, "Stable part picking identities");
            Check(room.Parts.Single(x => x.Geometry.Name == "floor").Depth == room.LogicalX + room.LogicalY - 21, "Floor depth");
            Check(Math.Abs(room.Parts.Single(x => x.Geometry.Name == "trim").Depth!.Value - (room.LogicalX + room.LogicalY - 20 + 120 + .1f)) < .001f, "Front trim depth");
            for (int i = 0; i < expected.Length; i++)
            {
                var e = expected[i];
                var v = room.Parts.Single(x => x.Geometry.Index == i);
                Check(v.Identity.Parent == room.Identity && v.Identity.Key == "slot/" + i, "Slot picking key");
                Check(v.LogicalRect == new Rect(e.X,e.Z,e.W,e.D), "Room rectangle source parity");
                Check(Close(v.Origin, room.Origin + new Vector3(e.X/100f,0,e.Z/100f)), "Furniture offset applied once");
                Check(Close(v.VisualTop!.Value, room.Origin + new Vector3((e.X + e.W/2f)/100f, (float)(e.Rise/1.045083728703112/100), (e.Z + e.D/2f)/100f)), "Top anchor source parity");
                Check(v.Depth == room.LogicalX + room.LogicalY - 20 + e.X + e.Z + e.W + e.D, "Room depth source parity");
            }
        }
    }
    private static (WorldSave Save, Reconciliation Result, string SiteBinding) Hall(Library library, WorldBridge bridge)
    {
        var world = SettlementFixture.CreateLivingHall();
        var hall = world.Buildings.Single(b => b.Kind == "town_hall");
        var save = WorldSnapshots.Capture(world);
        var stamp = Cli.Stamp(save, "disposable-hall-check-world");
        var before = Cli.Bytes(save);
        var completed = bridge.Reconcile(save, stamp);
        AllSupported(completed.Projection);
        RoomParts(completed.Projection);
        var full = Find(completed.Projection, "building", hall.Id);
        Check(full.Kit!.Selection.State.BedMask == 7, "Actual hall full assignment mask");
        for (int i = 0; i < 3; i++)
        {
            var bed = full.Parts.Single(x => x.Geometry.Index == i);
            Check(bed.AssignedSleeper == hall.SleepingSlots[i] && bed.AssignedSleeperDepth == bed.Depth + .1f, "Actual sleeper slot/depth");
            Check(bed.Geometry.Materials.Any(x => x.Id == "teal"), "Assigned blanket visual");
        }
        var site = save.Settlements!.Sites.Single(s => s.Id == hall.Id);
        Check(site.Status == "completed", "Actual completed settlement fixture");
        // Replay explicit presentation-only checkpoint variants from the real completed site's ID.
        // They are not passed back into the simulation or treated as live settlement acceptance.
        WorldSave Site(ConstructionSite variant) => save with
        {
            Gameplay = save.Gameplay! with { Buildings = save.Gameplay.Buildings.Where(x => x.Id != hall.Id).ToList() },
            Settlements = save.Settlements with { Sites = save.Settlements.Sites.Select(x => x.Id == hall.Id ? variant : x).ToList() }
        };
        WorldStamp HStamp(WorldSave s) => Cli.Stamp(s, stamp.WorldKey);
        var posts = Site(site with { Status = "active", Delivered = 0, Work = 0 });
        var frame = Site(site with { Status = "active", Delivered = site.Required, Work = 0 });
        var planks = Site(site with { Status = "active", Delivered = site.Required, Work = site.RequiredWork / 2 });
        var p = bridge.Reconcile(posts, HStamp(posts));
        var f = bridge.Reconcile(frame, HStamp(frame), Manifest(p), HStamp(posts));
        var l = bridge.Reconcile(planks, HStamp(planks), Manifest(f), HStamp(frame));
        var r = bridge.Reconcile(save, stamp, Manifest(l), HStamp(planks));
        var stages = new[] { (p,"posts",1), (f,"frame",2), (l,"planks",3) };
        foreach (var (result, phase, count) in stages)
        {
            AllSupported(result.Projection);
            var x = Find(result.Projection, "building", hall.Id);
            Check(x.Identity == full.Identity && x.Kit!.Selection.State.Phase == phase && x.Parts.Length == count, "Site phase and stable ID " + phase);
            Check(x.State.Required == site.Required && x.State.RequiredWork == site.RequiredWork, "Exact finite site totals");
        }
        Check(Find(l.Projection, "building", hall.Id).State.Work == site.RequiredWork / 2, "Exact progress separate from recipe");
        Check(Find(r.Projection, "building", hall.Id).RecipeHash == full.RecipeHash && r.Projection.Instances.Count(x => x.Identity == full.Identity) == 1, "Completion replaces site, retains picking ID");
        Check(RecipeMap(bridge.Reload(posts, HStamp(posts), Manifest(p)).Projection) == RecipeMap(p.Projection), "Rollback to site checkpoint");
        var canceled = Site(site with { Status = "canceled", Delivered = 0, Work = 0 });
        Check(!bridge.Reconcile(canceled, HStamp(canceled), Manifest(p), HStamp(posts)).Projection.Instances.Any(x => x.Identity == full.Identity), "Canceled site omitted");
        var vacated = save with { Gameplay = save.Gameplay! with { Buildings = save.Gameplay.Buildings.Select(b => b.Id == hall.Id ? b with { SleepingSlots = [null, hall.SleepingSlots[1], null], Stock = new() { ["bread"] = 1 } } : b).ToList() } };
        var changed = bridge.Reconcile(vacated, HStamp(vacated), Manifest(completed), stamp);
        var next = Find(changed.Projection, "building", hall.Id);
        Check(next.Kit!.Selection.State.BedMask == 2 && next.Kit.Selection.State.Stock, "Bed and food stock variant");
        Check(bridge.Reload(vacated, stamp, Manifest(completed)).Manifest == null, "Same checkpoint with changed fixture state rejected");
        Check(next.Parts.Select(v => v.Identity).SequenceEqual(full.Parts.Select(v => v.Identity)), "Slot identities stable across state changes");
        Check(next.Parts.Single(v => v.Geometry.Index == 0).AssignedSleeper == null && next.Parts.Single(v => v.Geometry.Index == 0).Geometry.Materials.Any(m => m.Id == "faded"), "Unassigned bed variant");
        Check(next.Parts.Single(v => v.Geometry.Index == 4).Geometry.Materials.Any(m => m.Id == "soup"), "Meal stock variant");
        Check(before.SequenceEqual(Cli.Bytes(WorldSnapshots.Capture(world))), "Hall world snapshot unchanged");
        DirectParity(completed.Projection, library);
        return (save, completed, Find(p.Projection, "building", hall.Id).Kit!.Selection.Id);
    }
}
