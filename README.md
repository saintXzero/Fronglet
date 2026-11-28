# Fronglet

A living-world prototype for Windows x64, built with Godot 4.7.2 .NET and C#.

**M0 complete; M1 and early M2/M3 foundations implemented. Default cognition uses the owner's running Bionic local API.** This is an early prototype, not a complete artificial-life game.

## Run

Keep Bionic open with its local API enabled on **http://127.0.0.1:1244/v1**, then double-click **Launch Fronglet.cmd**. The launcher builds the project, checks the API, and loads the assigned models if they are not already loaded. It preserves other loaded models and shares each model across its creatures.

The installed environment is Godot 4.7.2 .NET, .NET SDK/runtime 11.0.100/11.0.0, Git 2.55.0. Godot's bundled NuGet packages are used for restore. The launcher uses a process-local PowerShell execution-policy override; it does not change system policy.

Ground uses **qwen2.5-0.5b-instruct**, installed Q8_0. The handover's preferred Q6_K_L is not installed. Sun uses **qwen3.5-0.8b-artemis**, Q5_K_M. Both were loaded and tested through the local API. No silent model substitutions or mock fallback occur. If Bionic is unavailable, startup offers a retry. During an outage, existing physical actions continue and failed cognition is reported.

```powershell
.\tools\Setup-Bionic.ps1
.\tools\Run-Fronglet.ps1
.\tools\Test-Fronglet.ps1
# Optional tests that actually query the assigned models:
dotnet run --project tests/Fronglet.Tests.csproj -- --live
```

Import project.godot in the .NET Godot editor as an alternative. Pass -GodotPath to Run-Fronglet.ps1 if the engine moves. A standalone Windows export is not yet packaged.

## Current prototype

The current development clearing starts with one adult Ground and one adult Sun so both models can be tested. **The owner revised the eventual canonical opening to one egg; egg hatching and population growth are planned, not yet implemented.**

The world uses an isometric corner projection with upright pixel sprites, depth sorting, trees, bushes, rocks, a stream, a bridge, and a decorative roofless shelter. Frongs choose wait, explore, eat, sleep, or local speech. The engine validates and executes choices; nearby participants remember speech and develop a small relationship change. No rank, king, settlement outcome or political hierarchy is assigned.

- WASD/arrows: pan; middle drag: pan; scroll: smooth zoom; Home/Recenter: find the initial clearing.
- Click a Frong: inspect needs, action and recent local memory.
- Space/Pause: pause; speed button: cycle 1x, 2x, 4x.
- F/Place food: toggle, then click open ground; F/Escape: finish.
- + East land / + South land: generate an adjacent chunk and move the camera there.
- Save/Load: persist or restore the current world; F3: runtime diagnostics; Escape/Menu: menu.

The map starts as four 560x380 chunks. Seed and global coordinates determine terrain; scenery has a per-chunk random seed. Expansion preserves existing chunks, positions and identities. This preview caps active chunks at 64; it does not stream an infinite world. Change config/world.json before launch for another seed or initial population. Default population cap: 40. Explicit mode=mock is available for development.

## Saves

Manual save and an autosave every 60 simulated seconds write a versioned SQLite snapshot to:

%APPDATA%\Godot\app_userdata\Fronglet\saves\world.sqlite

The snapshot includes the seed, active chunks, simulation time and random state, creature IDs, species/model profiles, implemented needs/actions, food, local memories and relationships. Terrain regenerates from seed; modified objects are stored. Capture occurs on the main thread, database work on a worker. Transactions, WAL and synchronous=FULL protect the previous committed snapshot. This Windows-only adapter uses the SQLite library supplied with Windows. One save slot is available; no save browser yet.

## Limits and validation

Small models can produce valid but poor decisions. In the latest small sample, Ground slept while hungry, while Sun chose food and produced a social utterance. Parsing reliability is not evidence of good autonomous survival. Full survival balancing, route search, rich personality, observation awareness, procedural sound, construction and reproduction remain unimplemented.

32 core checks passed, covering action safety, food/rest, scheduling/cancellation, local social memory, chunk expansion and SQLite roundtrips. Idle physics bounds were checked at 2/10/20/40 creatures for 6,000 ticks. 18 live decisions parsed successfully in the final provider evaluation; batches used client concurrency 1/2/4. These are short smoke samples, not sustained FPS or LLM benchmarks.

Earlier flat-view UI checks covered start, selection, pause, zoom and food placement. The revised isometric build passed headless mock and live Godot smoke tests. Its final visual inspection was stopped by the owner with Escape and remains outstanding.

See docs/OWNER_DIRECTION.md, docs/KNOWN_ISSUES.md and reports/LATEST.md. The original scope is archived in docs/PRIMARY_HANDOVER_v1.4.txt; later owner directions take precedence.
