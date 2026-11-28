# Fronglet

A Godot 4.7.2 .NET / C# artificial-life prototype for Windows x64.

## Run

Keep Bionic's API running, then double-click **Launch Fronglet.cmd**. The launcher builds, validates exact assigned model IDs and loads missing local models without unloading unrelated models. Default API: http://127.0.0.1:1244/v1. Ground uses installed Qwen2.5-0.5B Q8_0; Sun uses Qwen3.5-0.8B Artemis Q5_K_M. Model weights are shared across creatures; contexts and memories are independent. There is no silent model or mock substitution.

Installed environment: Godot 4.7.2 .NET, SDK/runtime .NET 11, Git 2.55.0. The existing Godot distribution supplies restore packages and is ignored by Git. The launcher uses a process-local execution-policy override.

## Model and world settings

**Menu > Model configuration** edits each species' API address, discovered/exact model ID, temperature, Top P, token budget, client concurrency, request timeout, context length, thinking and maximum Frong count. Discovery queries the typed address. Validate and save checks exact IDs before applying. One atomic local override file, config/model-settings.json, preserves both profiles; this file is ignored by Git.

Request settings and per-type caps apply live. Existing creatures are retained if a cap is lowered. The total population limit also applies. Context length and the server's actual prediction slots are load-time settings: reload in Bionic to change those. Increasing the client limit alone does not reconfigure the server. Normal actions use compact action-only JSON, capped at 32 output tokens when thinking is off; speech uses the configured output cap.

**Menu > World settings** edits seed, starting population, total cap and initial chunk dimensions for the next launch. Current saves are preserved. The default starting island is now nine chunks rather than four, with 2.25 times the nominal area. The current two-adult clearing is still a model-development fixture; the intended one-egg opening and care/growth loop remain future work.

## Explore and interact

- WASD/arrows or middle drag: pan; wheel: zoom; Home/Recenter: find the Frongs.
- Click a Frong: inspect. Hold briefly or drag to lift a Frong or stone, then release to drop. Pickup eases upward; gravity accelerates the fall. Stones snap to valid square plots. Drops into water/void return to valid original land.
- Space/Pause: pause; speed button: cycle 1x, 2x, 4x. Pickup also works while paused.
- F/Place food: offer food on land; F/Escape: exit the tool.
- Translate: reveal actual semantic speech in bubbles and the inspector; off hides the human sentences.
- Plots: toggle plot outlines. + East land / + South land: expand the island. Save/Load: persist/restore. F3: diagnostics.

The world uses 20x20 square logical plots in an isometric corner view. Straight shoreline cuts include half-water/half-land diagonal tiles, ponds and ragged plot-sized coastlines ending in the void. The old curved river and bridge are removed. Pixel trees stand on square plots with layered shaded canopies. Original Frongs are approximately half their former dimensions and have eight distinct facing views plus walking foot frames. A 20 Hz default physical step and render interpolation replace visibly stepped movement; walk phase uses traveled distance and no vertical walking bob.

Terrain expansion retains existing plots and object positions, fills joining former void edges, and adds connected land. The preview supports 64 loaded chunks, not an infinite streamed world. Route search and line-of-sight smoothing find land around water. Trees and rocks are not yet solid navigation obstacles.

## Creature voices

Actual validated speech triggers an original procedural synthesizer. Sentence rhythm, punctuation and text influence meows/chirps without pronouncing the human words. GUID-derived pitch, formants, tempo and vibrato give stable individual voices. Translation reads the semantic message; it does not enable human TTS. Menu > Creature voices supplies volume and a preview. Synthesis runs off the render thread; a bounded positional voice pool limits noise and clipping. The sound is original, inspired by creature mews, not extracted audio.

## 50-Frong communication test

**Menu > 50-Frong GPU communication test > Run** creates 50 independent test contexts in 25 pairs. Fifty greetings dispatch together; a second wave sends each actual partner message back for a reply. No world state or loaded model configuration changes. It reports exact provider prompt/output/reasoning usage, unknown usage explicitly, latency, throughput, failures, peak client requests, native backend prediction slots and device-wide NVIDIA utilization/VRAM.

The visible menu run completed 100/100 requests in 8.45 seconds: 8,038 prompt, 1,902 output, 0 reasoning tokens; 225.1 output tokens/second, peak client requests 50. RTX 4070 peaked at 73% utilization / 3,267 MiB. Backend instances still had four prediction slots each. This demonstrates serving the 50-context load through those queues, not 50 simultaneous GPU predictions, semantic conversation quality or sustained ecosystem capacity. Detailed JSON is saved under user://benchmarks/.

## Persistence and checks

Version 2 SQLite snapshots preserve exact plot footprints, expansion, relocated props, IDs, implemented needs/actions, semantic memories, relationships and simulation PRNG continuation. Manual save and a 60-simulated-second autosave use %APPDATA%\Godot\app_userdata\Fronglet\saves\world.sqlite. Capture occurs on the simulation thread; transactional database writes run on a worker through Windows winsqlite3.dll. One slot only. Version 1 saves import into the new plot terrain while retaining identity/memory; invalid old locations move to nearby land and the UI reports the import.

```powershell
.\tools\Test-Fronglet.ps1
# Real model evaluation, optional:
dotnet run --project tests/Fronglet.Tests.csproj -- --live
```

The default script runs core checks, an actual mock Godot scene and an engine-input integration check for Frong/stone pickup, fast drag, eight distinct directions and bounded audio playback. Real scene smoke and real 50-context tests were also run. No sustained rendered FPS claim is made. See reports/LATEST.md and docs/KNOWN_ISSUES.md.
