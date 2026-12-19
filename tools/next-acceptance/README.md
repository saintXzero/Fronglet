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
# Optional extra Benchmark workload; adds one distinct 30-minute non-rendered selected-preset run.
python -B tools/next-acceptance/run.py live C:\fronglet-private\long-live-01 --background idle --setup $S --snapshot $W --godot $G --seed 4317 --ground 1 --sun 1 --seconds 1800 --warmup 60 --cycles 2 --include-capacity-soak
# Explicit direct llama.cpp lane: does NOT call Bionic preflight/capacity. No silent fallback or borrowed shutdown.
python -B tools/next-acceptance/run.py native-live C:\fronglet-private\direct-01 --background idle --setup $S --snapshot $W --godot $G --ground 1 --sun 1 --seed 4317 --seconds 60 --warmup 15 --cycles 2 --direct-spec C:\fronglet-private\trusted-launch-spec.json
```

With two cycles the 30-minute example measures 60 minutes moving + 60 native + 30 capacity, plus warmup/prepare/drain; it is **not** a single 30-minute command. Actual chosen model files, builds, decoding and capabilities belong in Sam's private manifest; no device/model selection is hardcoded. Copy hashes and effective world/setup digests are recorded; native Bionic and moving lab fingerprints must match. The capacity-lab stage builds its own population at fixed seed 4317; it is NOT the same frozen trajectory. Run separate 2/6/12/20/40 actor frozen fixtures (matching both species/inputs) as justified. Do not silently downgrade types, temperature, allocation, thinking, resolution or the preview to pass. Record display scaling and background processes before and after privately; `--background` is an explicit observation, not a sensor.

## Handling evidence

`stages.json` contains stage exits, wall/UTC clocks, source revision when available and aggregate receipts; `*.summary.json` is numeric/opaque evidence. **Never send `private/`**, console logs, sidecars, prompts or save files. Native copied SQLite, named exports/raw preflight and logs stay under the new private folder. Raw JSONL can be re-audited with `audit-moving` or `audit-native OUT --raw INPUT --background ...`; an isolated native JSONL records the requested backend only. For direct runs, the suite also verifies the integrated adapter's READY and RELEASE against the full selected process inventory in each cycle; one process can serve multiple profiles. Borrowed-untouched is not server-side cancellation. Unknown GPU/usage/generation = null. Do not publish a summary from a live suite with incomplete `stages.json`. Checkpoints/aggregates have no semantic quality verdict.

The five-second sampling and 100 ms short-lived HTTP spot checks can miss events and add overhead; actual net delivery is a sampled **lower bound**. The combined live lane requires exact per-profile HTTP dispatch and finish events for both selected profiles plus a completed logical decision in each measured window, independently of the spot samples. This does not imply concurrent kernels or exact active generation time. Native per-cycle measured HTTP and completion counts are deltas; cumulative usage/cache at a sample or completion-phase headless histograms are different scopes. Native Godot-frame intervals include scheduling and sync (0.1 ms bins, values ≥1 s may censor a quantile); not GPU time or unconstrained FPS. `outputPixels`, `canvasSize` and `internalPixels` are distinct. Engine-tracked allocation does not include model VRAM; device-wide allocation is unattributed. Cache/heap first/last/max and GC counts do not prove leaks; investigate repeated controlled plateaus.

A canceled run, early window, duplicate/missing receipt, renderer fallback, nonpositive simulation delta, failed original cleanup, changed fingerprint or unresolved model release is **not a pass**. Preserve local partial results. Do not automatically retry, terminate an unrelated model or infer a PC-safe preset. The existing capacity CLI may itself perform one cleanup retry; the suite rejects its original unresolved report even if the CLI subsequently exits 0. No user/machine-wide watchdog kills unrelated work.

### Working revision and lifecycle receipts
A native run now fingerprints effective project/source/asset/acceptance code (including scoped untracked, staged, unstaged and deleted inputs), then checks the identical manifest again at exit. Git history, private setup files, reports and ignored generated caches are not scanned. Public receipts contain only aggregate counts, Git revision and SHA-256. The actual loaded game and core module MVIDs must match the candidate local assemblies before their SHA-256s are recorded. These measures identify bytes, not a hermetic rebuild; build first and retain the receipts with that build. A standalone re-audit's local stages identify the auditor; its summary's effectiveSourceSha256 identifies the producing native run.

Native live gates require the observed backend and actual viewport on every cycle, not just launch flags or the Forward+ renderer. The exact two selected profile digests must have real HTTP starts and finishes. Start/end/after-drain rows count all client POST attempts and retries; a successful logical decision is not an HTTP response count. Snapshot boundaries are atomic across profiles. Per-profile starts-minus-finishes equals the change in client in-flight requests; final drain must reach zero. A 100 ms spot sample counts only the subset actually seen there and never overrides exact events. Context/KV/budget failure invalidates the run. Device-wide, engine-tracked, managed/process-private and unknown external model allocation are separate; zero is not a stand-in for an unavailable sensor. Match READY/RELEASE to the entire selected port/mode inventory; one shared binding is counted once. A failed stage retains a diagnostic partial inventory, never a recovered “pass”. Do not retry or terminate unknown work based on these summaries.

Revision 3 additionally checks that the app itself has released its per-world inference provider on **every ordinary return to the hub**, both after a completed measurement and after deliberate cancellation. A drained scheduler alone is not evidence that the hub released this reference. A v3 receipt missing this observation fails. Re-auditing a v2 receipt reports `hubProviderDetached: null`: unknown, not a pass for this check. Detachment is not proof of garbage collection, GPU memory reclamation or remote model shutdown. See the [reproduction and test record](../../reports/validation/2026-12-18-hub-provider-detach.md).

For direct re-audit, supply the matching private native.log via `--native-log` and sidecar via `--direct-spec` with `audit-native`. Their paths and contents are not shared. The historical v1 live summaries remain evidence only for their original run, not the new capture/ownership/profile-coverage gates.

The following are distinct failure controls in a disposable checkout:
```powershell
dotnet tools/gameplay-soak/bin/Release/net11.0/Fronglet.Tests.dll boundary-self-test
dotnet tools/llama-backend/bin/Release/net11.0/BackendChecks.dll self-test
python -B tools/next-acceptance/run.py native-cancel C:\fronglet-private\cancel-01 --godot $G --headless --cycles 1 --background shared
```
The first checks the real provider's held request, bounded retry and KV failure via an in-process fake HTTP handler and needs the two Dot registration statements. The second runs the existing real child-process lifecycle and fake-server contract, including partial startup and same-port recovery. The third injects cancellation into only the mock benchmark, then takes the ordinary return-to-hub path: the game must exit **3**, reject the original workload and verify that the hub/lock/scheduler cleanup finished. The runner's exit 0 means the *negative control* behaved as specified, never that a canceled workload succeeded. Use the existing host-controls for the Windows ordinary full-exit sequence.

**v0.04:** for explicit direct or legacy native workloads, five-cycle lifecycle, configurable 30/60/120 minute modes and the post-warmup release thresholds, use [the selected-backend runbook](../../docs/v004/a5/STABILITY.md). The optional extra capacity stage now supports explicitly bound direct models; the `live` moving-headless suite itself remains the explicit legacy path. Use `native-live` with `--direct-spec` for direct. Windows/GPU/live gates require actual observations on that candidate.
