# Fronglet

Godot 4.7.2 .NET / C# artificial-life prototype for Windows x64.

## Run

Keep Bionic's local API running, then double-click **Launch Fronglet.cmd**. The launcher builds and opens the savegame menu before constructing any simulation or contacting models. Create a world or choose Play. Each world keeps its own seed, population, map size, cognition mode and model profiles. The six-adult local configuration is a development fixture; the intended one-egg care/growth opening remains planned.

Default API: http://127.0.0.1:1244/v1. Ground uses installed Qwen2.5-0.5B Q8_0; Sun uses Qwen3.5-0.8B Artemis Q5_K_M. On world entry, exact IDs are validated. The existing local CLI loads missing exact models for that default endpoint, preserving already loaded and unrelated models. Other endpoints use their server's loading behavior. There is no silent model or mock substitution. Mock development is an explicit new-world choice.

Installed environment: Godot 4.7.2 .NET and SDK/runtime .NET 11. Restore uses the existing engine's bundled packages. Engine, model weights, caches and local settings are ignored by Git.

## Saves and rollback

Use **Menu > Save game now** for a checkpoint. **Menu > Rollback** lists the three previous successful saves for this world, newest first. Restore preserves the exact current, potentially unsaved state and its profiles as the newest backup before replacing the world. This allows returning to that point from the same menu. Manual saves and autosaves share the three-backup rotation; identical-time manual checkpoints can appear separately.

Worlds live under `%APPDATA%\Godot\app_userdata\Fronglet\worlds\<world-id>\world.sqlite`. Each has a separate backups folder. Writes are transactional. A corrupt selected backup is validated before touching the current database. The main menu's **Import previous single save** imports the old `saves\world.sqlite` without deleting or modifying it; repeated import finds the existing imported world.

Autosave occurs after 60 simulated seconds, or after important gameplay changes with an eight-second coalescing interval. Menus/pause stop simulated time. Save and return / Save and exit explicitly persist current progress. Closing the native window directly can lose changes since the last checkpoint.

## Controls

Only Menu remains at the top. Five bottom icons open:

- Hourglass: pause and 1x / 2x / 4x speed; a day lasts six simulated minutes.
- Tools: mark/unmark trees for timber, expand east/south, plots, translation and recenter.
- Finger: hand pickup/drop or knife. Hold or drag a Frong/stone to lift; release falls with gravity. A stone crushes a Frong on actual landing. Knife wounds cause bleeding and distinct stabbed corpses.
- Inventory: resource counts and stocked food offerings: apple, berries, mushroom, bread, raw fish, cooked fish and stew. Initial stock and obtainable meals vary; fishers/cooks supply fish meals.
- Buildings: house, workshop and restaurant. Click a placed building with the hand to assign residents/jobs. Houses cost 8 timber, workshops 12, restaurants 10.

Left-drag empty ground or middle-drag to pan; WASD also pans. Wheel zooms; Home recenters; Space pauses; F toggles food; Escape exits a tool or opens the menu; F3 shows diagnostics. Clicking outside a Frong deselects it. Frong inspectors have overview, relationships and work tabs. Select a relationship to read memories about that individual; enable Translation in Tools to reveal semantic text.

Designated trees can be harvested for timber. Axes improve cutting; workshops craft axes, weapons and fishing rods from actual inventory. Restaurant roles are fisher, cook or both; a combined employee alternates tasks. Assigned residents go home to sleep at night. Jobs and resource actions currently use simple engine rules with model work affordances, not a full emergent city economy. Autonomous angry combat remains planned.

## World and communication

Original rounded pixel trees, small eight-direction actors and open-roof rooms sit on a square plot island in a corner view. New worlds use varied clipped polygon lakes with matching collision; older saves retain legacy water geography. Terrain caches each chunk independently, rebuilding only changed chunks during expansion. The finite preview supports 64 loaded chunks.

Conversations include approaching, facing, alternating replies and departing. Each participant saves a subjective summary and affinity changes; interrupted sessions also produce memories. Active sessions survive save/load. Original procedural meows are shaped by sentences and individual voice traits; Translation reveals actual text. Menu > Creature voices controls volume and preview.

**This world's model settings** edits endpoint, exact/discovered model IDs, temperature, Top P, output budget, client concurrency, timeout, context, thinking and per-type caps. Profiles save inside that world, including rollback snapshots. Global config files only supply new-world defaults. Client settings cannot reconfigure an already-loaded server's context or prediction slots; reload in Bionic when needed. Conversational replies use one direct speech request rather than a redundant action request first.

The menu's isolated 50-Frong GPU communication test measures two paired waves, provider token usage, HTTP concurrency, backend load settings and device-wide NVIDIA telemetry. Peak client requests are not proof of 50 simultaneous GPU predictions. Previous measured results are retained in the earlier dated report; this gameplay update does not claim new throughput gains.

## Verification

Run `tools/Test-Fronglet.ps1`: 117 core checks, mock runtime, lazy main-menu check, actual Godot input/render/audio and save/rollback integration. `--live-smoke` checks real model decisions separately. Tests use isolated temporary worlds. Full care/growth, reproduction, autonomous construction, hierarchy and speaking platforms are future milestones. See docs/KNOWN_ISSUES.md and reports/LATEST.md.
