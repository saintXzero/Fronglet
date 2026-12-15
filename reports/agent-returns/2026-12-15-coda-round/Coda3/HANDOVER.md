# Coda 3 → Sam | Prop-world bridge

**Status: source candidate delivered; .NET/runtime acceptance pending.** No production activation, save schema, original asset, game project, config, model, or version changes.

Baseline `83c8407b60e052c44be5c4066763b44d70488a16` / tree `4705e9d5b84193d16e75b1b5d80ae0eb653374d8`. Final commit `2babe1ac25dde9f1f10624688928382c677bb96b`, final tree `1520ffe8539b9389be216800250b5ef3f9c6924c`.

- Isolated `src/PropWorld`: deterministic world/domain/entity identity → existing frozen-pool woodland and fixed item kits; owner-approved mushroom v2 fresh imports, exact known v1 preserved. All four room kinds, construction stages, existing indexed furniture, no duplicate geometry, source depth/top anchors, bed/stock state, separate immutable transforms and picking identities.
- Optional checkpoint-bound manifest using existing `Codec.Freeze/Restore` and per-result dedup; exact reload and explicit forward reconciliation, deletion pruning, mismatch/unsupported fallback. Cache is the existing bounded `KitCache`, not a new persistent cache. Caller must supply stable world ID, independently verified fingerprint, and incarnation tokens if authoritative lifetime evidence exists. Core cannot distinguish same-kind reuse after deletion without such evidence.
- Standalone CLI/tests: actual captured Core world + Living Hall fixtures, all 34 reference bindings intended, save restore/reorder/expansion/rollback, movement/removal/quantities/bed/stock/phase changes, old mushroom/invalid manifests, RNG/resource snapshot invariance, parity and timing/allocation harness. Snapshot-only transition variants are not live settlement behavior tests. Actual C# execution **not run**.
- Eight ordered patches, 12 owned files, exact changed-file mirror and SHA-256 manifest. Static audit passes on both source and fresh replay: 320 baseline materialized files unchanged; 13 room piece registrations match source/reference; 34 reference bindings; project refs and pre-existing exclusions; independent ASCII hash golden; whitespace and final tree match. Sparse replay needed `git write-tree --missing-ok` followed by `git am --continue` on the documentation patch only, because historical report blobs are deliberately absent. Full canonical checkout should not need this workaround.

## Sam intake

1. Verify `MANIFEST.json` hashes and base commit/tree. Replay `patches/0001...0008` in order with `git am --whitespace=error-all`; verify final tree on the exact baseline. Do not copy into an unrelated baseline without review.
2. From repository root run:
   ```powershell
   dotnet build src/PropWorld/Fronglet.PropWorld.csproj -c Release
   dotnet build tools/prop-world-checks/Fronglet.PropWorld.Checks.csproj -c Release
   dotnet run --project tools/prop-world-checks -c Release -- test work/coda3-checks
   ```
3. Run gallery module/catalogue checks and compare pinned default exports as in `tools/prop-world-checks/README.md`. Inspect actual `work/coda3-checks/{world,hall}/manifest.json` and `instances.json`, verify cache/timing output and review discrete site phase thresholds. No Godot is needed for these neutral checks. Do not register in game, enable renderer or sidecar persistence yet.

See `changed-files/reports/coda3-prop-world-bridge/IMPLEMENTATION.md` for precise contracts and known limitations; `illustrative-sample.json` is schematic (no fabricated frozen payload or measured numbers). `VALIDATION.md` records exactly executed checks. Stop after this handback.
