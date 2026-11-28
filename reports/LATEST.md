FROM: Sam
TO: Peter
PROJECT: Fronglet
DATE: 2026-11-28

MILESTONE: M0 foundation; M1 and early cognition/persistence extensions
STATUS: PARTIAL — M0 complete; subsequent milestones remain incomplete
COMMIT: c679c09511f82b8252ea6b51aebc5e1b9b837dbd (implementation)

IMPLEMENTED:
- Runnable Godot C# application in C:\Users\GPT-CODEX\Documents\Fronglet, with launcher, menu, camera, selection, needs inspector, food placement, pause and speed controls.
- Original revised pixel sprites, isometric corner projection, upright scenery and decorative open-roof shelter.
- Seeded 560x380 terrain chunks; adjacent east/south expansion preserves existing land and entities. Preview limit: 64 chunks.
- Fixed-step physical movement, finite food, hunger/energy, sleep, independent immutable IDs and model profiles.
- Real Bionic API cognition, shared exact assigned models, independent contexts, bounded async scheduling, cancellation, stale-response/action validation and per-model concurrency limits. Mock remains explicit development mode.
- Local speech actions, participant-only memories and bounded relationship changes with cooldowns.
- Versioned transactional SQLite snapshot, manual save/load and autosave; preserves chunks, seed, identities, implemented state and PRNG continuation.
- Owner's updated creative direction documented, including eventual single-egg opening and emergent tool-driven societies.

FILES CHANGED:
- project.godot, Main.tscn, Fronglet.csproj, src/Simulation/*, src/Inference/*, src/World/*, src/Persistence/*.
- config/*, tests/*, tools/*, AGENTS.md, README.md and docs/*.

TESTS EXECUTED:
- dotnet run --project tests/Fronglet.Tests.csproj -- --live
- tools/Setup-Bionic.ps1
- tools/Run-Fronglet.ps1 -HeadlessSmoke
- Godot console --headless --path . -- --live-smoke
- dotnet build Fronglet.csproj --no-restore; git diff --cached --check

TEST RESULTS:
- 32 core checks passed: physical state, action safety, queue/cancellation, local social memory, expansion and SQLite roundtrip/random continuation.
- Final evaluation: 18 real decisions parsed, zero provider failures; client batches at 1/2/4 per model.
- Both mock and live Godot scene checks accepted decisions for both creatures over 35 physical ticks. Build: zero warnings/errors.
- Earlier flat-view UI checks passed start/select/pause/zoom/food. Final revised isometric visual verification was stopped by the owner with Escape and remains open.

PERFORMANCE:
- Short final batch wall times at concurrency 1/2/4: Ground 56/99/170 ms; Sun 91/171/232 ms, both models loaded. These are smoke samples, not sustained benchmarks.
- Idle physics bounds checked at 2/10/20/40 creatures for 6,000 ticks. No rendered FPS or ecosystem scaling claim. Parallel=8 was not tested; loaded instances use parallel=4.

KNOWN ISSUES:
- Ground sometimes sleeps despite severe hunger; valid output does not establish good survival. Sun chose food in the final hunger sample and produced a social utterance in an earlier sample.
- Straight-line paths stop at water. Full care, egg hatching/reproduction, gathering/construction, hierarchy, observer mechanics and procedural sound remain absent.
- Current scene is a two-adult development fixture, not the desired eventual single-egg opening.

DECISIONS:
- Verified Godot 4.7.2 .NET, SDK/runtime 11, Git 2.55.0.
- Bionic API is port 1244. Loaded Qwen2.5-0.5B Q8_0 (installed; preferred Q6_K_L absent) and Artemis Q5_K_M, context 2048, parallel 4. Unrelated loaded models preserved.
- Action-only schema plus optional separate speech request; explicit no-thinking flags resolved the tested Sun reasoning-budget issue.

QUESTIONS FOR PETER:
- Which care/reproduction rules should introduce Sun descendants after the revised one-egg opening?

PROPOSED NEXT TASK:
- Visually verify the corner view, improve Ground decision quality and routing, then implement the single-egg care/growth loop before construction or hierarchy.
