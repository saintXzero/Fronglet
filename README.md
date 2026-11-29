# Fronglet v0.02

Updates advance as v0.01, v0.02 and onward, with matching annotated Git tags. The version appears in the menu and window title. Public collaboration: https://github.com/saintXzero/Fronglet — see CONTRIBUTING.md for author labels and rollback.

This update adds measured Slow / Normal / Fast presets, inference permits, queued conversations, personal memory retrieval, meditation, an Events journal and each Frong's subjective influence tree in Bonds. See [the cognition guide](docs/COGNITION_AND_CALIBRATION.md). Existing worlds receive additive defaults; calibration settings apply only when selected.

Godot 4.7.2 .NET / C# artificial-life prototype for Windows x64.

## Run

Keep Bionic's local API running, then double-click **Launch Fronglet.cmd**. The launcher builds and opens the savegame menu before constructing any simulation or contacting models. Create a world or choose Play. Each world keeps its own seed, population, map size, cognition mode and model profiles. The six-adult local configuration is a development preview; new worlds offer a cared egg opening by default.

Default API: http://127.0.0.1:1244/v1. Ground uses installed Qwen2.5-0.5B Q8_0; Sun uses Qwen3.5-0.8B Artemis Q5_K_M. On world entry, exact IDs are validated. The existing local CLI loads missing exact models for that default endpoint, preserving already loaded and unrelated models. Other endpoints use their server's loading behavior. There is no silent model or mock substitution. Mock development is an explicit new-world choice.

Installed environment: Godot 4.7.2 .NET and SDK/runtime .NET 11. Restore uses the existing engine's bundled packages. Engine, model weights, caches and local settings are ignored by Git.

## Saves and rollback

Use **Menu > Save game now** for a checkpoint. **Menu > Rollback** lists the three previous successful saves for this world, newest first. Restore preserves the exact current, potentially unsaved state and its profiles as the newest backup before replacing the world. This allows returning to that point from the same menu. Manual saves and autosaves share the three-backup rotation; identical-time manual checkpoints can appear separately.

Worlds live under `%APPDATA%\Godot\app_userdata\Fronglet\worlds\<world-id>\world.sqlite`. Each has a separate backups folder. Writes are transactional. A corrupt selected backup is validated before touching the current database. The main menu's **Import previous single save** imports the old `saves\world.sqlite` without deleting or modifying it; repeated import finds the existing imported world.

Autosave occurs after 60 simulated seconds, or after important gameplay changes with an eight-second coalescing interval. Menus/pause stop simulated time. Save and return / Save and exit explicitly persist current progress. Closing the native window now waits for a checkpoint, and leaves the world open if saving fails.

## Controls

Only Menu remains at the top. Five bottom icons open:

- Hourglass: pause and 1x / 2x / 4x speed; a day lasts six simulated minutes.
- Tools: mark/unmark trees for timber, expand east/south, plots, translation and recenter.
- Finger: hand pickup/drop or knife. Hold or drag a Frong/stone to lift; release falls with gravity. A stone crushes a Frong on actual landing. Knife wounds cause bleeding and distinct stabbed corpses.
- Inventory: resource counts and stocked food offerings: apple, berries, mushroom, bread, raw fish, cooked fish and stew. Initial stock and obtainable meals vary; fishers/cooks supply fish meals.
- Buildings: house, workshop and restaurant. Click a placed building with the hand to assign residents/jobs. Observer placement is unlimited; workshop recipes still consume finite creature/shared resources.

Left-drag empty ground or middle-drag to pan; WASD also pans. Wheel zooms; Home recenters; Space pauses; F toggles food; Escape exits a tool or opens the menu; F3 shows diagnostics. Clicking outside a Frong deselects it. Frong inspectors have overview, relationships and work tabs. Select a relationship to read memories about that individual; enable Translation in Tools to reveal semantic text.

Designated trees can be harvested for timber. Axes improve cutting; workshops craft axes, weapons and fishing rods from actual inventory. Restaurant roles are fisher, cook or both; a combined employee alternates tasks. Assigned residents go home to sleep at night. Jobs and resource actions currently use simple engine rules with model work affordances, not a full emergent city economy. Autonomous angry combat remains planned.

## World and communication

Original rounded pixel trees, small eight-direction actors and open-roof rooms sit on a square plot island in a corner view. New worlds use varied clipped polygon lakes with matching collision; older saves retain legacy water geography. Terrain caches each chunk independently, rebuilding only changed chunks during expansion. The finite preview supports 64 loaded chunks.

Conversations include approaching, facing, alternating replies and departing. Each participant saves a subjective summary and affinity changes; interrupted sessions also produce memories. Active sessions survive save/load. Original procedural meows are shaped by sentences and individual voice traits; Translation reveals actual text. Menu > Creature voices controls volume and preview.

**This world's model settings** edits endpoint, exact/discovered model IDs, temperature, Top P, output budget, client concurrency, timeout, context, thinking and per-type caps. Profiles save inside that world, including rollback snapshots. Global config files only supply new-world defaults. Client settings cannot reconfigure an already-loaded server's context or prediction slots; reload in Bionic when needed. Conversational replies use one direct speech request rather than a redundant action request first.

The menu's **Test current setup** uses this world's actual living population and assigned profiles, respecting configured client limits. Two waves exchange messages in pairs, or a ring for odd populations. One Frong gets a clearly labelled generation probe; an unhatched egg cannot communicate. Reports retain exact/unknown provider token usage, latency, backend settings and device-wide NVIDIA telemetry. Client requests do not prove simultaneous GPU predictions. The older 50-context stress API remains only for explicit tooling/regression checks.

Matching ground markers identify conversation groups; three dots mark a pending reply. Selected Frongs reveal their four-tile-wide hearing circle and eight-tile, 90-degree forward vision cone. **Bonds** shows each Frong's own alive/dead beliefs, reports, body sightings and witnessed proof. Death can provoke panic, a timid vibrato scream, local warnings and close body examination. Cause conclusions update causal emotions; a corpse alone cannot identify an attacker. These beliefs and investigations save and roll back with the world. See [perception and evidence rules](docs/PERCEPTION_AND_DEATH.md).

## Verification

Run `tools/Test-Fronglet.ps1` for core checks, mock runtime, lazy main-menu check, actual Godot input/render/audio and save/rollback integration. `--live-smoke` checks real model decisions separately. Tests use isolated temporary worlds. Reproduction, autonomous construction, hierarchy and speaking platforms are future milestones. See docs/KNOWN_ISSUES.md and reports/LATEST.md for the current count and measured results.

## Extended autonomous update — 2026-11-28

The main menu now follows the owner's illustrated floating-island reference, with original menu art, functional save/continue controls, presets and a tabbed Settings window. Gameplay, camera, observation sensitivity, translation, voice limits/volume and decorative reduced motion apply to the actual world and save with it. Preferences edited before loading become new-world defaults under user data. The default day remains six minutes. Native window close now waits for a checkpoint; a save error leaves the world open and reports the failure.

New worlds offer **one egg** by default. Click the egg to feed, clean, play and warm it. Seventy-five well-cared simulated seconds hatch one Ground juvenile; 180 adequately cared juvenile seconds grow it into an adult. Neglect stalls progress and can lose the egg. Adult preview remains available. Reproduction and introducing Sun descendants through the lifecycle are not implemented.

Names are small and appear within 100 screen pixels of the cursor; selected names may remain visible. Selected creatures have a silhouette outline. Eggs, juveniles, injuries, emotions and current speakers have distinct presentation. Representative actual renders are under reports/visuals/overhaul/.

Emotions now come from persistent **causal appraisal episodes**: threat, loss, injustice, reward, novelty and certainty. Relationship, personality and current vulnerability affect appraisal; different components decay at different rates. Joy, fear, sadness, anger, curiosity and calm are derived views. Remembered risk, local food and visitation history score exploration proposals. Affinity, familiarity, curiosity, fear and travel effort rank social candidates. The LLM still chooses among validated affordances. Mind inspection explains causes and motivations. This is a bounded simulation model, not a claim of consciousness or general intelligence.

Local perception recognizes significant nearby events, deaths, injuries, food, resources, items, conversations and observer interactions. Direct observation stays separate from attributed, uncertain reports. Important event deduplication survives saves. Easily frightened Frongs can scream once on a death discovery/witnessing: an original high-pitched vibrato cry using the existing voice limits and volume.

Each Frong owns a persistent, bounded inventory (six adult slots by default). Tools must be owned before equipping; stacks have category limits. Possessions remain on lootable corpses. Gifts, requests and direct barter validate quantities, range and capacity atomically; offers expire/cancel when participants become unavailable. The observer retains unlimited offerings and placement supplies. Shared stock is separate from personal possessions. Unassigned Frongs choose work through cognition rather than automatically being assigned every marked tree.

Conversations support joining, listening, leaving, approaching a free seat and addressing an individual or the group. Default active group cap is five; one speaker responds per turn, with priority for direct address and bounded selection. New arrivals do not receive pre-arrival dialogue. Sessions, listeners, topics, turns, causal memories and possessions persist through saves and rollback.

Verification includes core, injected-transport and TCP-loopback protocol checks, real HTTP/model runs, native-close persistence, actual Godot input/audio/selection/egg-care/settings/developer integration, and rendered checks at three window sizes. See reports/LATEST.md for measured results and limits. The isolated ecosystem tests are invoked with tests/Fronglet.Tests.csproj -- --soak, --soak-final or --soak-policy; they measure physical simulation and real cognition without rendering/FPS.

The updated interface uses an original generated item/icon atlas, native action glyphs, clear body typography, compact graphical palettes and soft drifting clouds behind the illustrated menu. Reduced motion freezes decorative menu/world movement. Settings > New creatures edits personality means, individual variation and starting hunger, energy and health; these defaults affect future individuals. Enable Developer mode to reveal a small DEV button beside the selected living Frong. It opens explicit trait/need edits and saves them; emotions remain derived from experience.

Model setup exposes editable individual/conversation guidance and a thinking allowance in addition to the visible reply allowance. These are combined into the host's generation limit and constrained by observed context, rather than guaranteed separate hard limits. The fixed response contract and engine validation remain mandatory. The initial calm explanation no longer repeatedly primes safety talk. Leaving a world, changing profiles or exiting stops cognition and releases exact model instances loaded by this game process. Pre-existing Bionic models remain under the owner's control; game-created models also have a ten-minute idle fallback TTL.

Each save now has a persistent word vocabulary: new words get consecutive IDs and unique sound seeds; repeated words reuse the same mew motif across sentences. Speakers keep their own timbre. The dictionary saves inside SQLite and exports to `frong-language.json` beside that world's database, including rollback/roll-forward. All words are voiced, replacing the old seven-syllable cap. Dialogue shows the last three outputs with speaker names, smoothly pushing earlier lines upward; its font scales with the Frongs and camera. See docs/VOCAL_LANGUAGE.md for the format and verified limits.

The local 4B/9B setup passed a two-wave communication check with **Thinking off / Automatic**, using the official closed-thinking Qwen template through raw completions: four successful requests in 7.63 seconds. Thinking-on runs remain limited by the host's reasoning/time budget; old saved settings are not silently changed. See docs/MODEL_COMPATIBILITY.md for the evidence and per-profile setting.

Opening a world now displays a curved green CRT terminal with scanlines, phosphor glow, grain and subtle flicker. It reports real API checks, existing/missing model instances, streamed loader output and gameplay-context readiness. Percentages are shown only when the loader reports them; other operations use a waiting indicator. Reduced motion disables the flicker. Failed startup offers cancellation/retry, model setup, returning to your worlds and an explicit **Use Thinking off and retry** action that saves this world's selected profiles. Restart a running game to load this update.
