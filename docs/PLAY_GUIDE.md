# Fronglet v0.03

Updates advance as v0.01, v0.02 and onward, with matching annotated Git tags. The version appears in the menu and window title. Public collaboration: https://github.com/saintXzero/Fronglet — see CONTRIBUTING.md for author labels and rollback.

This prototype update adds clearer queued conversations, bounded memory retrieval, coordinated model scheduling/cleanup, reusable model setups, exact-profile preflight, the standalone Benchmark tool, finite autonomous construction and the five-action pause menu. Existing worlds retain their own profiles and additive v3 saves. See [release notes](../reports/2026-11-30-v003-release.md) for validation and limits.

**v0.03 still uses Bionic. The direct llama.cpp switch is planned for v0.04.** Dialogue quality, sustained capacity and longer autonomous town progression remain ongoing work; this is a source release, not a standalone installer.

Godot 4.7.2 .NET / C# artificial-life prototype for Windows x64.

## Run

Keep Bionic's local API running, then double-click **Launch Fronglet.cmd**. The launcher builds and opens the savegame menu before constructing any simulation or contacting models. Create a world or choose Continue. Each world keeps its own seed, population, map size, cognition mode and model profiles. New worlds offer a cared egg opening by default; adult preview is an explicit development option.

Default API: http://127.0.0.1:1244/v1. Ground uses installed Qwen2.5-0.5B Q8_0; Sun uses Qwen3.5-0.8B Artemis Q5_K_M. On world entry, exact IDs are validated. The existing local CLI loads missing exact models for that default endpoint, preserving already loaded and unrelated models. Other endpoints use their server's loading behavior. There is no silent model or mock substitution. Mock development is an explicit new-world choice.

Requirements: Windows x64, Godot 4.7.2 .NET, .NET 11 SDK/runtime, Bionic and the selected local models. Restore uses Godot's bundled packages. Engine, model weights, caches and personal settings/saves are not included in this repository or release.

Keep the complete Godot .NET installation in a shared tools folder and register its console executable once with `tools/Setup-Godot.ps1 -GodotPath <console-exe>`. Launchers share that registration across versions; an adjacent installation and explicit `-GodotPath` also work. See [folder locations](FOLDERS_AND_RUNTIME.md). Use Model Setups and Benchmark before starting a large real-model world. Mock cognition is an explicit new-world choice.

## Saves and rollback

Use **Menu > Save/load > Save checkpoint** for a checkpoint. **Previous saves** lists up to three prior saves for this world, newest first. Restore preserves the exact current, potentially unsaved state and its profiles as the newest backup before replacing the world, and remains paused. This allows returning to the preserved current point from the same menu. Manual saves and autosaves share the three-backup rotation.

Worlds live under `%APPDATA%\Godot\app_userdata\Fronglet\worlds\<world-id>\world.sqlite`. Each has a separate backups folder. Writes are transactional. A corrupt selected backup is validated before touching the current database. The main menu's **Import previous single save** imports the old `saves\world.sqlite` without deleting or modifying it; repeated import finds the existing imported world.

Autosave occurs after 60 simulated seconds, or after important gameplay changes with an eight-second coalescing interval. Menus/pause stop simulated time. Save and return / Save and exit explicitly persist current progress. Closing the native window now waits for a checkpoint, and leaves the world open if saving fails.

### Delete or recover a save

Open **Load Save**, then choose **Delete save** on the world you want to remove. The confirmation names the world and defaults to **Cancel**. Confirming moves that world's complete directory, including its previous saves, into `.deleted-worlds` inside the saves folder. Nothing is permanently erased and no disk space is freed.

To restore it, close Fronglet and move the world's 32-character ID folder out of `.deleted-worlds` back into the parent saves folder. Do not merge or overwrite another folder. Relaunch Fronglet and open **Load Save**.

## Controls

Only Menu remains at the top. Five bottom icons open:

- Hourglass: pause and 1x / 2x / 4x speed; a day lasts six simulated minutes.
- Tools: mark/unmark trees for timber, expand east/south, plots, translation and recenter.
- Finger: hand pickup/drop or knife. Hold or drag a Frong/stone to lift; release falls with gravity. A stone crushes a Frong on actual landing. Knife wounds cause bleeding and distinct stabbed corpses.
- Inventory: resource counts and stocked food offerings: apple, berries, mushroom, bread, raw fish, cooked fish and stew. Initial stock and obtainable meals vary; fishers/cooks supply fish meals.
- Buildings: house, workshop and restaurant. Click a placed building with the hand to assign residents/jobs. Observer placement is unlimited; workshop recipes still consume finite creature/shared resources.

Left-drag empty ground or middle-drag to pan; WASD also pans. Wheel zooms; Home recenters; Space pauses; F toggles food; Escape exits a tool or navigates menus; F3 shows diagnostics only with Developer mode enabled. Clicking outside a Frong deselects it. Select a relationship in Bonds to read personal memories and beliefs; enable Translation to reveal semantic text.

The pause screen has exactly five actions: Return to world, Save/load, Settings, Save and return to main menu, Save and exit game. Settings groups gameplay, interface, audio and models/performance; Developer diagnostics appear only when enabled. Child menus and voice preview keep world speech and simulation paused.

Designated trees can be harvested for timber. Axes improve cutting; workshops craft axes, weapons and fishing rods from actual inventory. Restaurant roles are fisher, cook or both; a combined employee alternates tasks. Assigned residents go home to sleep at night. Jobs and resource actions currently use simple engine rules with model work affordances, not a full emergent city economy. Autonomous angry combat remains planned.

Frongs can also choose locally perceived unmarked trees and settlement goals. Autonomous town halls require 20 actual timber, timed construction, finite food donations and exactly three sleeping places; nearby houses require eight timber. Observer placement remains unlimited and separate. Construction progress, reservations and materials survive saves/rollback. Controlled hall/house completion is verified; longer spontaneous town progression remains unproven. See [settlements](SETTLEMENTS.md).

## World and communication

Original rounded pixel trees, small eight-direction actors and open-roof rooms sit on a square plot island in a corner view. New worlds use varied clipped polygon lakes with matching collision; older saves retain legacy water geography. Terrain caches each chunk independently, rebuilding only changed chunks during expansion. The finite preview supports 64 loaded chunks.

Conversations include approaching, facing, queued alternating turns, audible presentation and comprehension intervals before departing. Each participant saves a subjective summary and relationship changes. Active sessions survive save/load. Original procedural meows use persistent per-world word seeds and individual voice traits; Translation reveals actual text. **Menu > Settings > Audio** controls volume and scoped preview.

**Settings > Models & performance** exposes profiles/prompts, inference permits and named setup copies. Profiles retain endpoint, exact model IDs, sampling, output/reasoning allowances, client limits, timeout, context, Thinking and per-type caps inside each world and rollback snapshot. Named setups are independent reusable copies. Fresh preflight checks exact models before real play. Client settings do not silently reconfigure borrowed server instances or change Thinking preferences.

The main menu's **Benchmark** tests a selected exact setup with disposable actors using Quick, Extended or 30–120-minute Soak workloads. Reports distinguish population, client HTTP, weighted inference permits and actual backend slots, preserve partial/unknown usage, and withhold recommendations when evidence is insufficient. Quick is a short sample, not sustained capacity. Thinking settings stay unchanged. Older paired/current-population probes remain under Developer diagnostics; the old 50-context API is explicit tooling only. See [Benchmark contracts](P4_MODEL_SETUPS_AND_LAB.md).

Matching ground markers identify conversation groups; three dots mark a pending reply. Selected Frongs reveal their four-tile-wide hearing circle and eight-tile, 90-degree forward vision cone. **Bonds** shows each Frong's own alive/dead beliefs, reports, body sightings and witnessed proof. Death can provoke panic, a timid vibrato scream, local warnings and close body examination. Cause conclusions update causal emotions; a corpse alone cannot identify an attacker. These beliefs and investigations save and roll back with the world. See [perception and evidence rules](PERCEPTION_AND_DEATH.md).

## Verification

Run `tools/Test-Fronglet.ps1` for core, mock runtime, hub, input/render/audio, save/rollback and keyboard/menu integration. Supply `-GodotPath` when the engine is outside the checkout. The aggregate runner is `dotnet run --project tests/Fronglet.Tests.csproj -- --coda-review`. Native captures and real backend tests are separate and use disposable worlds. Reproduction, advanced hierarchy, gates and speaking platforms remain future milestones. See [known issues](KNOWN_ISSUES.md) and [latest results](../reports/LATEST.md).

## Extended autonomous update — 2026-11-28

The main menu now follows the owner's illustrated floating-island reference, with original menu art, functional save/continue controls, presets and a tabbed Settings window. Gameplay, camera, observation sensitivity, translation, voice limits/volume and decorative reduced motion apply to the actual world and save with it. Preferences edited before loading become new-world defaults under user data. The default day remains six minutes. Native window close now waits for a checkpoint; a save error leaves the world open and reports the failure.

New worlds offer **one egg** by default. Click the egg to feed, clean, play and warm it. Seventy-five well-cared simulated seconds hatch one Ground juvenile; 180 adequately cared juvenile seconds grow it into an adult. Neglect stalls progress and can lose the egg. The selected egg's status and percentage update while you watch; no repeated clicking is needed.

For a social opening in the same save, check **Allow one Ground visitor** in **New world** (off by default). After the original hatchling becomes an adult, select its **Life** tab and choose **Invite a Ground visitor**. The world and Ground population limits must both allow at least two; put the host down on open ground. Wop-tik arrives once, without forcing a conversation, relationship, or shared inventory. Adult preview remains available. Reproduction and Sun descendants are not implemented.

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

## Conversation testing and friend visits

Open **Conversation Lab.cmd** for real-model pair and group trials with readable transcripts, rejected replies, token usage and cleanup evidence. To use a save's own settings, pass its database to `tools/Test-Conversations.ps1 -World <world.sqlite>`. See [conversation lab](CONVERSATION_LAB.md).

A Frong can choose to seek a remembered friend. In developer mode, select **DEV**, choose another Frong and press **Walk over & talk** to schedule that visit explicitly. The visit walks along a valid route; it does not teleport or generate a scripted greeting.
