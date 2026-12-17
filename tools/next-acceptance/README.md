# Next acceptance, deliberately not a preset generator

**Run in a disposable copy of Sam's integrated checkout.** Recommended order: short mechanical smoke → short native mock → Windows save/exit and six-arm proof → a small real mixed scene → only then a separately authorized exact-profile 30–120 minute run. Every run folder must be new. Use Python 3.10+, .NET 11, and the project's matching Godot .NET. Build before running:

```powershell
dotnet build tools/gameplay-soak/GameplaySoak.csproj -c Release
dotnet build tests/Fronglet.Tests.csproj -c Release
dotnet build tools/llama-backend/BackendChecks.csproj -c Release
dotnet build Fronglet.csproj
python -B -m unittest discover -s tests/next/endurance -v
$G = 'C:\path\to\Godot.exe'
python -B tools/next-acceptance/run.py smoke C:\fronglet-private\short-01 --background shared
python -B tools/next-acceptance/run.py native-mock C:\fronglet-private\mock-01 --background shared --godot $G --headless
python -B tools/next-acceptance/run.py host-controls C:\fronglet-private\controls-01 --background idle --godot $G --powershell powershell
```

The smoke is existing partial-load/owned/borrowed/cancellation checks, followed by two moving-world cycles over synthetic HTTP. Native mock invokes the ordinary app, scheduler and SQLite save/hub/reload for each cycle. **Headless means no framebuffer or FPS.** Drop `--headless` on a real graphics device; add `--preview` to require the actual candidate, not an original-view fallback. `host-controls` invokes Unit 01's contract self-test, the existing Windows full save/exit/rollback suite, and the existing six-arm native screenshot audit. Its proof is rendered **mock**, not live or prolonged. It requires a fresh `work/hd2d-world-proof` and the established Windows/PowerShell tools; preserve old evidence rather than overwriting it. Control logs may include expected negative-case warnings. The proof writes generated outputs beneath the disposable checkout; do not share its `work/` wholesale.

## Real: explicit frozen inputs, no discovery-based substitutions

Close other test clients; preserve unrelated pre-existing instances. Make private, offline copies of a **matching** named setup export and checkpointed, closed `.sqlite` database (not a live DB with unapplied WAL). Filled-out examples below require Sam to choose trusted local paths; running a live command contacts the configured model endpoints. New test directories are intended to have a private NTFS ACL. No network downloads by this Python orchestrator. Never import or change the owner's setup.

```powershell
$S = 'C:\fronglet-private\selected-setup.json'
$W = 'C:\fronglet-private\frozen-world.sqlite'
# Bionic only: zero-actor selected-setup readiness, then headless moving, then actual Forward+ alongside inference.
python -B tools/next-acceptance/run.py live C:\fronglet-private\small-live-01 --background idle --setup $S --snapshot $W --godot $G --seed 4317 --ground 1 --sun 1 --seconds 60 --warmup 15 --cycles 2
# Optional extra capacity lab; adds one distinct 30-minute non-rendered selected-preset run.
python -B tools/next-acceptance/run.py live C:\fronglet-private\long-live-01 --background idle --setup $S --snapshot $W --godot $G --seed 4317 --ground 1 --sun 1 --seconds 1800 --warmup 60 --cycles 2 --include-capacity-soak
# Explicit direct llama.cpp lane: does NOT call Bionic preflight/capacity. No silent fallback or borrowed shutdown.
python -B tools/next-acceptance/run.py native-live C:\fronglet-private\direct-01 --background idle --setup $S --snapshot $W --godot $G --ground 1 --sun 1 --seed 4317 --seconds 60 --warmup 15 --cycles 2 --direct-spec C:\fronglet-private\trusted-launch-spec.json
```

With two cycles the 30-minute example measures 60 minutes moving + 60 native + 30 capacity, plus warmup/prepare/drain; it is **not** a single 30-minute command. Actual chosen model files, builds, decoding and capabilities belong in Sam's private manifest; no device/model selection is hardcoded. Copy hashes and effective world/setup digests are recorded; native Bionic and moving lab fingerprints must match. The capacity-lab stage builds its own population at fixed seed 4317; it is NOT the same frozen trajectory. Run separate 2/6/12/20/40 actor frozen fixtures (matching both species/inputs) as justified. Do not silently downgrade types, temperature, allocation, thinking, resolution or the preview to pass. Record display scaling and background processes before and after privately; `--background` is an explicit observation, not a sensor.

## Handling evidence

`stages.json` contains stage exits, wall/UTC clocks, source revision when available and aggregate receipts; `*.summary.json` is numeric/opaque evidence. **Never send `private/`**, console logs, sidecars, prompts or save files. Native copied SQLite, named exports/raw preflight and logs stay under the new private folder. Raw JSONL can be re-audited with `audit-moving` or `audit-native OUT --raw INPUT --background ...`; an isolated native JSONL records the requested backend only. For direct runs, the suite also pairs the integrated adapter's own READY and RELEASE per process and per cycle; one process can serve multiple profiles. Borrowed-untouched is not server-side cancellation. Unknown GPU/usage/generation = null. Do not publish a summary from a live suite with incomplete `stages.json`. Checkpoints/aggregates have no semantic quality verdict.

The five-second sampling and 100 ms short-lived HTTP spot checks can miss events and add overhead; actual net delivery is a sampled **lower bound**. The combined live lane fails conservatively unless it sees HTTP active for both selected profiles and a completed request inside each moving frame window. This does not imply concurrent kernels or exact active generation time. Native per-cycle measured HTTP and completion counts are deltas; cumulative usage/cache at a sample or completion-phase headless histograms are different scopes. Native Godot-frame intervals include scheduling and sync (0.1 ms bins, values ≥1 s may censor a quantile); not GPU time or unconstrained FPS. `outputPixels`, `canvasSize` and `internalPixels` are distinct. Engine-tracked allocation does not include model VRAM; device-wide allocation is unattributed. Cache/heap first/last/max and GC counts do not prove leaks; investigate repeated controlled plateaus.

A canceled run, early window, duplicate/missing receipt, renderer fallback, nonpositive simulation delta, failed original cleanup, changed fingerprint or unresolved model release is **not a pass**. Preserve local partial results. Do not automatically retry, terminate an unrelated model or infer a PC-safe preset. The existing capacity CLI may itself perform one cleanup retry; the suite rejects its original unresolved report even if the CLI subsequently exits 0. No user/machine-wide watchdog kills unrelated work.
