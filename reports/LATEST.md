FROM: Sam
TO: Peter
PROJECT: Fronglet
DATE: 2026-11-28

MILESTONE: Per-world saves, rollback and basic settlement gameplay
STATUS: Implemented and tested for the prototype scope
IMPLEMENTATION COMMIT: 0f7d771

IMPLEMENTED:
- Savegame hub before simulation/model initialization; custom new-world settings and independent per-save model profiles. Exact local model preparation occurs after selecting a world, preserving existing loaded instances.
- Transactional SQLite v3, non-destructive legacy import, three prior saves per world. Rollback validates first and preserves the unsaved live state/profiles for roll-forward. Manual/automatic saves share rotation.
- Compact five-icon bottom toolbar, only Menu at top; empty-ground drag panning, non-Frong deselection, relationship/memory and work inspectors.
- Rounded original pixel trees, varied polygon lakes with shared collision geometry, legacy geography retained, cached affected-chunk expansion.
- Tree designation/timber, axes, workshops crafting tools/weapons/rods, open-roof houses with residents/night sleep, restaurants with fisher/cook/both jobs, seven food types and stocked offerings. Combined workers alternate tasks.
- Knife injury/bleeding and prone stabbed corpses; stones crush at actual gravity landing, with flattened corpses/pixel blood. No autonomous angry attacks yet.
- Six-minute day, day/night tint. Conversation approach/facing, alternating direct speech, departure, subjective memories and relationship updates. Active sessions persist.

VALIDATION:
- tools/Test-Fronglet.ps1: ALL 117 CORE CHECKS PASSED; build zero warnings/errors; actual mock scene, lazy hub and Godot input/render/audio/UI integration passed.
- Real Bionic --live-smoke passed with current six-adult local development settings. No new sustained capacity/throughput claim.
- Renderer integration checked 640 shared-edge samples, 9,160 legacy samples, expansion rebuilding 2/10 chunks, delayed impacts and re-picking stones over corpses.
- Godot UI integration checked inspector, deselection, ground drag, manual save, rollback and unsaved roll-forward preservation.
- Native visible playtest: custom real-model world, toolbar/building placement, three backup entries, oldest rollback then return to preserved current point, save and return to hub. Final hub opens with no world loaded.
- Optional OpenGL renderer harness: initial 9-chunk CPU canvas-command generation 28.38 ms; expansion affected 2/10 chunks, 4.54 ms command generation +0.33 ms cache refresh, core expansion 1.78 ms. These are local CPU harness timings, not whole-frame/GPU/FPS measurements or a matched old/new benchmark.

FILES:
- Simulation/gameplay/snapshots, WorldLibrary/SQLite, terrain/rendering/art/input, lazy root/UI/save menus, local setup/inference, durable tests, launch/test tools and project documentation.
- Owner's existing config/world.json changes were preserved separately, not committed as implementation edits.

LIMITS / NEXT:
- Single-egg care/growth/reproduction, autonomous building planning, hierarchy/gates/speaking platforms and angry combat remain future milestones.
- Buildings currently appear immediately when placed. Prop/wall routing collision remains incomplete. Native window close can lose changes after the latest checkpoint; Save and exit persists explicitly.
- Small-model behavior and subjective input/audio similarity need continued owner playtesting. Direct conversation removes a redundant request, but matched latency improvement was not measured.
- Existing 50-context benchmark remains available; client requests/device-wide telemetry do not prove 50 simultaneous GPU predictions.

QUESTIONS FOR PETER: None blocking.
NEXT TASK: Owner playtest, then one-egg care/growth loop and autonomous construction affordances.
