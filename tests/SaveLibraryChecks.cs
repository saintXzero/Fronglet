using System.Security.Cryptography;
using Fronglet.Persistence;
using Fronglet.Inference;
using Fronglet.Simulation;

internal static class SaveLibraryChecks
{
    public static void Run(Action<bool, string> Check)
    {
        string root = Path.Combine(Directory.GetCurrentDirectory(), "work", "checks-save-library-" + Guid.NewGuid().ToString("N"));
        var library = new WorldLibrary(root);
        Check(library.List().Count == 0 && !Directory.Exists(root), "listing an empty library does not create a world or folder");
        ModelProfile[] profiles = [new() { RegistryId = "ground-default", DisplayName = "Test Ground", ApiModelId = "test-ground", MaxFrongs = 40 }, new() { RegistryId = "sun-default", DisplayName = "Test Sun", ApiModelId = "test-sun", MaxFrongs = 40 }];
        var settings = new WorldSettings { Mode = "mock", InitialPopulation = 2 };
        var first = library.Create("Bii's meadow", settings, profiles);
        var otherProfiles = profiles.Select(p => p with { ApiModelId = "other-" + p.ApiModelId, Temperature = .15f }).ToArray();
        var second = library.Create("Another world", settings with { Seed = 4318 }, otherProfiles);
        Check(first.Entry.Id != second.Entry.Id && library.List().Count == 2, "custom worlds have distinct safe IDs and independent metadata");
        Check(library.Load(first.Entry.Id).Profiles[0].ApiModelId == profiles[0].ApiModelId && library.Load(second.Entry.Id).Profiles[0].ApiModelId == otherProfiles[0].ApiModelId, "model assignments are per-world rather than global");
        Check(library.ListBackups(first.Entry.Id).Count == 0, "new world starts without invented rollback points");
        var savedTimes = new List<double>();
        for (int i = 1; i <= 4; i++)
        {
            first.World.Step(i * .1f); savedTimes.Add(first.World.Time);
            library.Save(first.Entry.Id, first.Entry.Name, WorldSnapshots.Capture(first.World), profiles.Select(p => p with { Temperature = i * .1f }).ToArray());
        }
        var backups = library.ListBackups(first.Entry.Id);
        Check(backups.Count == 3 && backups.Select(b => b.BackupId).Distinct().Count() == 3, "four updates retain exactly three distinct previous saves");
        Check(Math.Abs(backups[0].SimulationTime - savedTimes[2]) < .0001 && Math.Abs(backups[2].SimulationTime - savedTimes[0]) < .0001, "rollback list is newest-first and represents actual prior simulation times");
        var oldest = backups.Last();
        first.World.Step(.5f); double unsavedTime = first.World.Time;
        var unsavedProfiles = profiles.Select(p => p with { ApiModelId = "unsaved-" + p.ApiModelId, Temperature = 1.2f }).ToArray();
        var restored = library.RestoreBackup(first.Entry.Id, oldest.BackupId, WorldSnapshots.Capture(first.World), unsavedProfiles);
        Check(Math.Abs(restored.World.Time - oldest.SimulationTime) < .0001 && Math.Abs(restored.Profiles[0].Temperature - .1f) < .0001, "rollback restores selected world state and its model settings");
        var rolling = library.ListBackups(first.Entry.Id);
        Check(rolling.Count == 3 && Math.Abs(rolling[0].SimulationTime - unsavedTime) < .0001, "rollback preserves unsaved current state as newest roll-forward point");
        var forward = library.RestoreBackup(first.Entry.Id, rolling[0].BackupId);
        Check(Math.Abs(forward.World.Time - unsavedTime) < .0001 && forward.Profiles[0].ApiModelId == unsavedProfiles[0].ApiModelId, "roll-forward restores previously unsaved model configuration and world time");
        Check(forward.Entry.CreatedUtc == first.Entry.CreatedUtc && library.Load(second.Entry.Id).Profiles[0].ApiModelId == otherProfiles[0].ApiModelId, "rollback keeps world identity and never alters another world");
        string sentinel = Path.Combine(root, first.Entry.Id, "backups", "unmanaged.sqlite"); File.WriteAllText(sentinel, "Keep this file");
        for (int i = 0; i < 4; i++) library.Save(first.Entry.Id, first.Entry.Name, WorldSnapshots.Capture(forward.World), forward.Profiles);
        Check(File.ReadAllText(sentinel) == "Keep this file" && library.ListBackups(first.Entry.Id).Count == 3, "rotation only deletes validated library-owned backup paths");
        bool badId = false; try { library.Load("../outside"); } catch (ArgumentException) { badId = true; }
        bool badBackup = false; try { library.RestoreBackup(first.Entry.Id, "../outside"); } catch (ArgumentException) { badBackup = true; }
        Check(badId && badBackup, "path traversal IDs are rejected");
        var beforeInvalid = library.Load(first.Entry.Id); bool invalid = false;
        try { library.Save(first.Entry.Id, first.Entry.Name, WorldSnapshots.Capture(forward.World), [profiles[0] with { ApiModelId = "" }, profiles[1]]); } catch (InvalidDataException) { invalid = true; }
        Check(invalid && library.Load(first.Entry.Id).Profiles.SequenceEqual(beforeInvalid.Profiles), "invalid profile writes preserve the previous committed save");
        var legacy = WorldSnapshots.Capture(second.World) with { Version = 2, Gameplay = null, ModelProfiles = null, Props = null, Foods = [], SaveId = null, SaveName = null, CreatedUtc = null, SavedUtc = null, TerrainVersion = 1 };
        string legacyPath = Path.Combine(root, "legacy-world.sqlite"); SqliteWorldStore.Save(legacyPath, legacy);
        byte[] sourceHash = SHA256.HashData(File.ReadAllBytes(legacyPath));
        var imported = library.ImportLegacy(legacyPath, "Imported world", profiles);
        var duplicate = library.ImportLegacy(legacyPath, "Again", otherProfiles);
        Check(imported.Entry.Id == duplicate.Entry.Id && sourceHash.SequenceEqual(SHA256.HashData(File.ReadAllBytes(legacyPath))), "legacy import is idempotent and leaves original database untouched");
        Check(imported.World.Creatures.Select(c => c.Id).SequenceEqual(second.World.Creatures.Select(c => c.Id)) && imported.Profiles[0].ApiModelId == profiles[0].ApiModelId, "legacy import retains creature identities with explicit assigned profiles");
        string brokenId = Guid.NewGuid().ToString("N"), brokenDirectory = Path.Combine(root, brokenId); Directory.CreateDirectory(brokenDirectory); File.WriteAllText(Path.Combine(brokenDirectory, "world.sqlite"), "broken sqlite");
        Check(library.List().Single(e => e.Id == brokenId).IsValid == false && library.Load(second.Entry.Id).Entry.IsValid, "one corrupt world remains visible without preventing other saves from loading");
        var basis = WorldSnapshots.Capture(second.World);
        var alive = basis.Creatures[0]; var corpse = basis.Creatures[1] with { Health = 0, Action = "dead" };
        var friend = alive with { Id = Guid.NewGuid(), Name = "Remembered friend" };
        Guid homeId = Guid.NewGuid(), shopId = Guid.NewGuid(), conversationId = Guid.NewGuid();
        var tree = basis.Props!.First(p => p.Kind == "tree");
        var extras = new GameplaySnapshot(1,
         [new(alive.Id,false,"",2,friend.Id,friend.X,friend.Y,homeId,shopId,"craft","axe",2,null),
          new(corpse.Id,true,"stabbed",0,null,null,null,null,null,"","",0,null),
          new(friend.Id,false,"",0,alive.Id,alive.X,alive.Y,null,null,"","",0,null)],
         [new(homeId,"house",alive.X,alive.Y,alive.Id,[],[],"axe",0),
          new(shopId,"workshop",friend.X,friend.Y,null,[alive.Id],new(){["axe"]=2},"fishing_rod",3)],
         new() { ["timber"] = 17, ["axe"] = 3 }, [tree.Id], [new(corpse.X, corpse.Y, "stabbed", basis.Time)],
         [new(conversationId, alive.Id, friend.Id, basis.Time, "talk", friend.Id, basis.Time + 2, basis.Time + 20, [new(alive.Id, "Hello my friend", basis.Time)], "Hello my friend")], 41);
        var gameFixture = basis with
        {
            Settings = basis.Settings with { PopulationCap = 2, InitialPopulation = 2 },
            Creatures = [alive, corpse, friend],
            Gameplay = extras,
            Economy = null, Awareness = null, Lifecycle = null,
            Foods = [new(991, alive.X, alive.Y, 2, "cooked_fish")]
        };
        library.Save(second.Entry.Id, second.Entry.Name, gameFixture, otherProfiles);
        var persisted = library.Load(second.Entry.Id).World;
        var savedExtras = persisted.CaptureGameplay();
        Check(persisted.Creatures.Count == 3 && persisted.Creatures.Single(c => c.Id == corpse.Id).IsDead && persisted.Creatures.Single(c => c.Id == corpse.Id).DeathCause == "stabbed", "retained corpses persist independently of living population cap");
        Check(savedExtras.Buildings.Count == 2 && savedExtras.Buildings.Single(b => b.Id == shopId).Stock["axe"] == 2 && savedExtras.Inventory["timber"] == 17
         && persisted.Creatures.Single(c => c.Id == alive.Id).HomeId == homeId && persisted.Creatures.Single(c => c.Id == alive.Id).Tool == "axe", "buildings,stock,inventory,home,job and tools round-trip");
        Check(savedExtras.DesignatedTrees.Contains(tree.Id) && savedExtras.BloodMarks.Count == 1 && savedExtras.SaveRevision == 41
         && persisted.Foods.Single().Kind == "cooked_fish", "tree designations,blood,revision and food variants round-trip");
        Check(savedExtras.Conversations.Single().Lines.Single().Text == "Hello my friend" && persisted.Creatures.Single(c => c.Id == alive.Id).ConversationPartnerId == friend.Id
         && savedExtras.Conversations.Single().EndAt == basis.Time + 20, "active conversation participants,lines,timing and facing survive reload");
        Check(persisted.Terrain.AlgorithmVersion == basis.TerrainVersion && persisted.Terrain.Plots.SetEquals(second.World.Terrain.Plots)
         && persisted.Props.Select(p => p.Id).SequenceEqual(second.World.Props.Select(p => p.Id)), "terrain algorithm,exact footprint and prop identities remain stable");
        var invalidLegacy = basis with { Version = 1, Gameplay = null, Plots = null, Props = null, Foods = [], Creatures = [alive with { X = -300, Y = -300, TargetX = -400, TargetY = -400 }] };
        var migrated = WorldSnapshots.Restore(invalidLegacy);
        Check(migrated.CanWalk(migrated.Creatures.Single().Position) && migrated.Terrain.AlgorithmVersion == 1, "legacy v1 invalid positions migrate to old-algorithm land");

        void RejectSnapshot(WorldSave invalidSnapshot, string label)
        {
            bool rejected = false;
            try { WorldSnapshots.Restore(invalidSnapshot); }
            catch (InvalidDataException) { rejected = true; }
            Check(rejected, label);
        }

        RejectSnapshot(basis with { Foods = [basis.Foods[0], basis.Foods[0]] }, "duplicate food identities are rejected");
        RejectSnapshot(basis with { Plots = null }, "current saves require an exact terrain footprint");
        RejectSnapshot(basis with { TerrainVersion = 999 }, "unknown terrain algorithms are rejected");
        RejectSnapshot(basis with { Creatures = [alive with { X = -300, Y = -300 }] }, "current saves reject off-land creature positions");
        RejectSnapshot(basis with { Creatures = [alive with { Health = float.NaN }] }, "nonfinite creature state is rejected");
        RejectSnapshot(basis with { Chunks = [null!] }, "null chunk records fail as invalid data");
        RejectSnapshot(basis with { Foods = null! }, "missing food collections fail as invalid data");
        RejectSnapshot(basis with { ModelProfiles = [profiles[0] with { ApiModelId = null! }, profiles[1]] }, "incomplete model assignments fail as invalid data");

        var rollbackBefore = library.Load(second.Entry.Id);
        var invalidBackup = library.ListBackups(second.Entry.Id).First();
        string backupPath = Path.Combine(root, second.Entry.Id, "backups", invalidBackup.BackupId + ".sqlite");
        var malformed = SqliteWorldStore.Load(backupPath);
        SqliteWorldStore.Save(backupPath, malformed with
        {
            Creatures = malformed.Creatures.Select((creature, index) =>
            index == 0 ? creature with { X = -300, Y = -300 } : creature).ToList()
        });
        byte[] committedBefore = SHA256.HashData(File.ReadAllBytes(Path.Combine(root, second.Entry.Id, "world.sqlite")));
        string[] backupsBefore = library.ListBackups(second.Entry.Id).Select(backup => backup.BackupId).ToArray();
        bool corruptRollbackRejected = false;
        try { library.RestoreBackup(second.Entry.Id, invalidBackup.BackupId); }
        catch (InvalidDataException) { corruptRollbackRejected = true; }
        var rollbackAfter = library.Load(second.Entry.Id);
        Check(corruptRollbackRejected
            && committedBefore.SequenceEqual(SHA256.HashData(File.ReadAllBytes(Path.Combine(root, second.Entry.Id, "world.sqlite"))))
            && backupsBefore.SequenceEqual(library.ListBackups(second.Entry.Id).Select(backup => backup.BackupId))
            && rollbackBefore.Profiles.SequenceEqual(rollbackAfter.Profiles),
            "invalid rollback is validated before changing the current save or rotating backups");

    }
}

