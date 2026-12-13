# In-game tracked graphics-memory readout

Implementation `9e8a5c28898c70e3557db35e122bfe915691f2c8`, tested as `c175dcc46cdfc847e83fea40f931d39a4f023a10` on `feat/graphics-memory-stat`.

2026-12-13. Added an optional readout to the playable game, independent of the isolated HD2D art experiment. Enable **Menu → Settings → Graphics & interface → Show graphics memory in the world**, then Apply & save world. It is also available as a default for new worlds. No developer mode is required.

## Behavior and scope

The compact, input-transparent top-left panel shows current and peak Godot-tracked graphics allocations, plus texture and buffer breakdown, in MiB. It refreshes once per second while visible; hidden/off panels do not query renderer counters. Peak resets on enabling or opening a world. It is the largest sampled value; sub-second spikes can be missed. The label explicitly says “Godot estimate · external LLM excluded.”

Counters are Godot `RenderingServer.GetRenderingInfo` video/texture/buffer bytes, across this engine's viewports. In Compatibility the reported video total is textures + buffers; Forward+/Mobile can include other allocations. See [Godot's counter definition](https://docs.godotengine.org/en/stable/classes/class_renderingserver.html#enum-renderingserver-renderinginfo). Values are engine accounting, not exact process residency, device-wide usage or available/free VRAM. Driver allocations can be absent, and the external Bionic/LLM process is outside these counters. No device sampler, subprocess, model call, GPU readback, forced GC or inference-policy change is added.

Use the readout to compare graphics changes at matching scenes/resolutions; use combined setup/capacity measurements for LLM headroom. It does not derive a safe context, permit count or model population from the displayed number.

The boolean preference is an additive WorldSettings field with default false, preserved in world/default settings through the existing JSON/SQLite mechanisms. No schema migration, model-profile edit, saved telemetry stream or production renderer change is introduced. Existing F3 diagnostics are moved lower to avoid overlay overlap.

## Validation

- Clean build: zero warnings/errors.
- Full `tools/Test-Fronglet.ps1`: 989 core checks and actual mock, lazy-hub, native-close/save, input/render/audio and P6 settings/rollback/exit checks passed.
- Aggregate review: 36 suites / 867 assertions, zero failing suites.
- Actual 1440×900 and 960×640 `--graphics-memory-check` routes verify the ordinary Settings checkbox/apply path, per-world SQLite load, disabling/persistence, old absent-field default and no samples while hidden.
- A real 1024×1024 RGBA8 texture increases tracked texture bytes by at least 4,194,304, then disposal returns current values to the observed baseline. Peak remains higher. Both receipts/screenshots are included. These prove this counter reacts to that resource, not that every driver allocation is captured.
- Native baseline/released totals were 36,103,514 bytes at 1440 and 30,473,880 at 960 in the disposable two-Frong fixture. The different render sizes/resource state are separate observations, not a graphics optimization comparison.

Native warnings about the existing raw branding image loader's export behavior are unchanged. No new script/runtime errors occurred. The full suite includes deliberate failure fixtures; their expected warnings are not unexpected telemetry failures. Editor-generated untracked sidecars are removed only from the newly created test checkout; no owner files or build caches are deleted.

![Actual in-game graphics-memory overlay](visuals/overhaul/graphics-memory-2026-12-13/1440x900.png)

## Reproduce

Build with `tools/Run-Fronglet.ps1 -BuildOnly -GodotPath $engine`. For isolated checks, set APPDATA/LOCALAPPDATA to disposable directories, then run `& $engine --path . --resolution 960x640 -- --graphics-memory-check` (repeat at 1440×900). The route prints its disposable p6-interface folder containing PNG and JSON receipt. It uses mock cognition and never opens personal worlds.

No new release/version bump is made for this working feature. Vivi's lighting finish, real gameplay-size framing, valid continuous actor path and production HD2D promotion remain separate; this change adds measurement only. The original owner config/profile file hashes are checked during application.
