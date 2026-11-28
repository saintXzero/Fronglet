FROM: Sam
TO: Peter
PROJECT: Fronglet
DATE: 2026-11-28

MILESTONE: Plot-world, creature presentation, configurable models and communication measurement
STATUS: COMPLETE for this prototype update; broader gameplay milestones remain partial
COMMIT: aff9a327eb22acef6305a26fb0bb657ace8b5d88 (implementation)

IMPLEMENTED:
- Editable Ground/Sun API addresses, exact/discovered model IDs, sampling, token budgets, client concurrency, timeout, context, thinking and per-type population caps. Atomic override file; launcher respects it. Existing creatures are retained when lowering caps.
- Next-launch world seed, initial population, total cap and chunk dimensions in the menu. Starting world increased from four to nine chunks.
- Square logical plots, straight split-diagonal water tiles, irregular void coastlines, connected expansion and shaded pixel trees on square plots. Removed curved river and bridge.
- Smaller Frongs, eight distinct directions, distance-based foot animation, 20 Hz physics, render interpolation and routes around water.
- Spring pickup/follow and gravity-accelerated drops for Frongs/stones. Invalid drops retain valid land; stones snap to plots. Buffered fast-drag source hit testing fixed.
- Original sentence-shaped meow synthesis, stable per-creature voice traits, bounded positional playback, preview/volume menu and semantic translation toggle.
- Isolated 50-Frong, two-wave communication benchmark in the menu, with cancellation, exact/unknown token accounting, latency/throughput, backend slots and NVIDIA telemetry.
- Save schema v2 preserves plot footprints and moved props; explicit v1 import preserves identity/memory and relocates invalid old positions.

FILES CHANGED:
- src/Simulation/{Simulation,PlotTerrain,Navigation,WorldSave}.cs; src/World/{FrongletApp,PixelWorld,PixelArt,InteractionChecks}.cs.
- src/Audio/*, src/UI/*, src/Inference/{LocalInferenceProvider,ModelConfigurationStore,CommunicationBenchmark}.cs.
- tests/*, tools/*, config/world.json, project files and persistent documentation.

TESTS EXECUTED:
- tools/Test-Fronglet.ps1: core checks, actual mock scene and engine-input integration.
- Godot console --headless --path . -- --live-smoke
- Actual visible menu: model discovery/validate-save, benchmark run, creature inspection and translation; voice preview invoked.
- tools/Setup-Bionic.ps1; build and Git whitespace checks.

TEST RESULTS:
- 60 core checks passed, including loopback benchmark pairing/usage/cancellation/model-identity cases.
- Godot Frong and stone press/hold/move/release, plot snapping and same-frame fast drag passed. Eight distinct bitmap directions per species confirmed. Actual synthesized playback stayed within its tested three-voice limit.
- Mock and real scene checks accepted both creatures' decisions. Build: zero warnings/errors.
- Native computer control later reported an Escape stop and remained unavailable after owner reauthorization. Final native pickup-feel review remains open; engine-input checks pass.

PERFORMANCE:
- Visible menu run: 50 independent contexts, 25 paired conversations, 100/100 requests successful, 8.45 seconds, peak client HTTP=50.
- Provider usage: 8,038 prompt / 1,902 output / 0 reasoning tokens; 225.1 aggregate output tokens/s. Median latency 1,821 ms, p95 4,103 ms.
- RTX 4070 device-wide peak 73%, 3,267 MiB. Backend parallel=4 per model. This is not evidence of 50 simultaneous GPU predictions, semantic quality or sustained 50-creature ecosystem performance.

KNOWN ISSUES:
- One-egg care/growth, reproduction, gathering/construction, hierarchy and observation remain unimplemented. Ground decision quality still needs tuning.
- Trees/rocks are not routing obstacles. Wider DPI/input feel and subjective sound similarity need owner review.
- Backend load settings require Bionic reload; client settings do not silently reconfigure loaded models.

DECISIONS:
- Original pixel/synthetic assets, shared weights and independent contexts retained. GPU telemetry and concurrency limitations are explicit.

QUESTIONS FOR PETER:
- None blocking this update.

PROPOSED NEXT TASK:
- Owner playtest of pickup/voice feel, followed by the single-egg feeding/cleanliness/play growth loop.
