# HD2D world return — Windows technical acceptance

2026-12-18. Incoming source `a2eb4054eb609216d1fafd65f695d237053e54d4`, exact tree `63906e38a3ba764d22b66492f3af9193dafe0157`, based on `7e0dbf0`. Clean merge `b7d718869ea460a6db3843c5bb36f33fc6958cef` includes the separately accepted gameplay/backend return at `92bf05a`. Original six agent authors and Dot integration are preserved; Sam changed no feature code. This is a technically accepted **opt-in prototype**, not a release or final visual approval. Bionic/original view and the v0.03.7 tag remain unchanged.

## Result and boundary

The next preview now has genuine opaque mesh Ground/Sun Frongs with eight cosmetic variants and animated body parts, deterministic batched grass, four worked room shells/furniture, camera-facing cutaways with physical shadow geometry, three lighting tiers, actual-aperture window light and additive neutral visual registration schema 2. Projection, gameplay/navigation, simulation RNG and all model/Thinking preferences remain intact. Construction can retain the original renderer fallback; a fixed legacy camera is not an implemented player orbit camera. Old schema-1 registration is preserved rather than silently upgraded. Do not downgrade registered pilot worlds in place.

Ordinary launch uses the existing controls. The previous sprite preview uses `--hd2d-world-preview`. For the new mesh preview explicitly add `--hd2d-world-next`, use Forward+ and retain F8 to return to the original view. `--hd2d-light-quality=simple|balanced|enhanced` selects a tier (balanced is the candidate default); `--hd2d-light-disable=contact,window,shafts,depth` is for diagnosis. New neutral registration is deliberately gated by `--next-visual-saves` for disposable pilot worlds; existing registered saves are always validated. No automatic owner-save migration or production activation occurred.

## Executed locally

- All 252 ZIP payload hashes, six independent patch trees, seven combined replay trees and all 87 changed blobs verified. Incoming bundle identity and exclusive ownership verified. No source conflicts or integration repairs.
- `tools/Test-Fronglet.ps1`: all **1,100 core checks**, actual mock scene, input/audio/UI, save/rollback/roll-forward, lazy hub and native save-exit pass. Build zero warnings/errors.
- Focused .NET: 434 rig, 72 ground, 759 previous + 424 worked-room, 724 previous + 47 aperture/reveal, and 33 previous + 27 new SQLite/visual registration checks pass with real library wiring.
- Python: five world-audit tests and all seven lighting-audit tests pass. Initial missing Pillow caused three optical unit skips; a private test-only Pillow installation enabled all seven without skips. No product dependency changed.
- Actual Vulkan Forward+ / RTX 4070 original, sprite-control and mesh-candidate triples: population 6 at **960×640 and1440×900**, plus populations 1/40 and night-6 at960×640. **15 native arms /165 fresh PNGs**, real pickup/drop, eight-direction rigs, occupied interiors, expansion/reload, rollback/unsaved roll-forward and return-to-hub paths. Actual mock cognition throughout, **zero model calls**. Staged buildings/occupants do not establish voluntary town adoption.
- Independent optical scene at both native sizes: **28 assertions each /24 PNGs**. Pixel auditor verifies actual open-window effect and zero sealed-shutter leakage. Not merely an allocated light-patch count.

The frozen-reload candidate is pixel-identical for day-6 at both sizes, day-1 and night-6. The 40-actor candidate changes one pixel above12/255 among614,400 (fraction0.0000016276, mean absolute channel delta0.00008572/255), within the predeclared tolerance. Receipt hashes, live geometry identity, projection alignment, motion/picking, expansion and appearance persistence pass. Sam inspected actual candidate native renders: geometry and room interiors are recognizable; a large close-up dialogue bubble still hides furniture. No final owner/art approval is inferred.

## Measurements and limits

See [all native receipts](measurements/2026-12-18-hd2d-world/index.json), [Windows results and raw-log hashes](validation/2026-12-18-hd2d-world/windows-results.json), [optical pixels](measurements/2026-12-18-hd2d-world/optical-audit.json) and [selected native images](visuals/overhaul/2026-12-18-hd2d-world/CAPTURES.json).

At960×640 day-6, candidate engine graphics allocations were145,243,616 bytes first-world and145,387,488 after reload (about138.5/138.7MiB). The1440×900 pair was174,009,056/174,152,928 bytes (about166MiB). These are Godot counters, **not device-wide VRAM or external-model usage**. Nine chunks had no steady-state rebuilds; six actors use66 rig parts, grass1089 instances/12 batches, rooms33 parts/24 shadow casters, balanced light five window patches/five shafts/three batches. At960×640 last sync was0.313/0.295ms with1792 bytes allocated. These are isolated samples, not zero-allocation claims.

Each timing interval has only10 measured frames after3 warm-up. Day-6 p95 wall intervals were8.23/11.57ms at960×640 and6.13/9.35ms at1440×900. Night reload includes39.88ms p95. This small, staged, timer-limited fixture does not establish an FPS improvement, sustained40-actor ecosystem capacity, leak absence or model headroom. Three return-to-hub samples released the view/provider and held graphics counters stable, which is not an endurance proof. New mesh presentation plus real models together has not been revalidated this round; earlier actual-model checks used the prior presenter.

Native logs retain existing `Image.LoadFromFile` branding/export warnings and intentional failed-save fixture warnings; the rendered arms and auditors pass. No new runtime ERROR/exception was found. The requested GUI replacement must eliminate the old raw-menu-image path and use export-safe resources. Generated editor `.uid`/`.import` files and all private databases/log profile dumps are excluded from this evidence commit.

## Next owner-authorized handoff

The owner now requests a new aesthetic, manually built pixel-art GUI and complete item/action icons, with **no Imagegen**. Replace the generated-picture main menu with a lightweight native island/house/scenery and two Frongs using premade conversations and bounded sound, **no LLM or saved world initialization**. A task-specific exception requests2–4 agents: [the bounded four-Astra-6.2 handover](agent-briefs/2026-12-18/dot-four-agent-pixel-gui.md) divides theme/HUD, native menu, all icons, and forms/captions/acceptance. The same four workers self-review, cross-review and return one integrated package; no extra/local team. Sam integrates and measures. Dialogue semantics, voluntary hall/town adoption, sustained capacity, roof/orbit gameplay and v0.04 backend-default migration remain separate gates.

Seven canonical owner config files verified byte-for-byte unchanged; no personal world opened. All new coding/repairs remain delegated to external Dot. No version bump, default flip or tag movement.

## Reproduction

Use the shared Godot4.7.2 .NET installation and .NET11 SDK from the repository runtime documentation. Follow `tools/hd2d-world-acceptance/README.md` for exact isolated mock fixture commands. On Windows select unique run tokens, do not overwrite existing arms, and keep private test databases out of reports.

```powershell
powershell -NoProfile -File tools/Test-Fronglet.ps1
dotnet run -c Release --project tools/frong3d-kit/FrongKit.csproj -- self-test
dotnet run -c Release --project tools/hd2d-ground-cover/GroundCoverChecks.csproj
dotnet run -c Release --project tools/hd2d-building-proof/BuildingGeometry.csproj
dotnet run -c Release --project tools/hd2d-light-budget/LightingChecks.csproj
dotnet run -c Release --project tools/visual-save-proof/VisualSaveProof.csproj -- --require-wiring
python -B -m unittest discover -s tests/next/hd2d-world-acceptance -v
python -B -m unittest discover -s tests/next/lighting -v
python -B tools/hd2d-world-acceptance/run.py --godot $G --token fresh_day6 --population 6 --size both
# Repeat unique tokens for --population 1, --population 40, and --night --population 6.
# Optical native two-size commands are documented in tools/hd2d-light-budget/README.md.
```
