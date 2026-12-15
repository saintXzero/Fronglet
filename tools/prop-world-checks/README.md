# Prop-world neutral checks (.NET 11)

Run from the Fronglet repository root; the tool loads the committed three woodland presets and matte v2 palette. It does not launch Godot or inference, read owner configuration, or write a world save. Use disposable snapshot JSON only. The output directory must be empty.

```powershell
dotnet build src/PropWorld/Fronglet.PropWorld.csproj -c Release
dotnet build tools/prop-world-checks/Fronglet.PropWorld.Checks.csproj -c Release
dotnet run --project tools/prop-world-checks -c Release -- test work/coda3-checks
dotnet run --project tools/prop-world-checks -c Release -- project work/coda3-checks/world/snapshot.json disposable-prop-check-world work/coda3-reload
```

To reconcile a later checkpoint with a prior sidecar, pass the **independently recorded SHA-256 of the prior snapshot file**, not a digest read from the sidecar:

```powershell
$prior = (Get-FileHash work/coda3-checks/world/snapshot.json -Algorithm SHA256).Hash.ToLowerInvariant()
dotnet run --project tools/prop-world-checks -c Release -- project work/later-disposable.json disposable-prop-check-world work/coda3-later work/coda3-checks/world/manifest.json $prior
```

For exact reload of the prior checkpoint itself, use its own snapshot as the input and the same prior hash. The file adapter hashes the raw input bytes. A sidecar is optional; omitting it is an explicit fresh deterministic import, not a way to silently recover a missing expected sidecar. The API also supports caller incarnation tokens; this small CLI intentionally does not import external incarnation tables.

`test` uses actual `SimulationWorld` and `SettlementFixture.CreateLivingHall()` fixtures, captures/serializes/restores snapshots, exercises actual rock pickup/move and expansion, and exercises separately labelled snapshot-only state changes for construction, removals, consumption and occupancy. The test is not a live simulation behavior acceptance run. It exports `world/` and `hall/` snapshots/manifest/instance summaries if given a destination. `timings.json` contains cold-cache, warmed-cache, and frozen-manifest reload totals and current-thread allocation bytes. These are CPU snapshot projection measurements, not FPS, VRAM, scene memory, load time or a per-frame recommendation. The output includes unique kits, cache occupancy, hit/miss/eviction counters. Timing does not include disk I/O or world capture.

Additional baseline regression commands (no Godot needed):

```powershell
dotnet run --project tools/prop-gallery/Tests -c Release
dotnet run --project tools/prop-gallery/Catalogue -c Release -- test
dotnet run --project tools/prop-gallery/Catalogue -c Release -- export work/coda3-catalogue-parity
dotnet run --project tools/prop-gallery/Export -c Release -- work/coda3-v1-parity 1 42 12
```

Compare the export trees against Sam's pinned controls; this return makes no generator/preset/export changes. Runtime acceptance remains pending until these commands are actually executed on a .NET 11 host.
