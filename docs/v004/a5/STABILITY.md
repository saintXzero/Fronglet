# v0.04 selected backend & measurable capacity

No personal save, model discovery or steady-state recommendation is required to run the synthetic controls. For live commands, use only a **disposable real-mode fixture** with a closed SQLite file and a matching setup export. Include one Ground and one Sun, with the exact selected profiles. Do not copy a live SQLite/WAL or use a personal world. Use a short isolated checkout and a disposable Windows account for these source launches. The endurance runner isolates its fixture world and setup stores; it does not set or attest Godot's complete `user://` directory. Redirecting `APPDATA` alone is not isolation.

From the candidate root (Python 3.10+, .NET 11.0.101, matching Godot 4.7.2 .NET):

1. Run the synthetic C# routing/memory/lease probes and Python report controls:

       dotnet run --project tools/v004/a5/Probe.csproj -c Release
       python -B -m unittest discover -s tests/next/v004/a5 -v
       python -B -m unittest discover -s tests/next/endurance -v

2. Build the ordinary game and API test project. Give each run a fresh private output directory. In PowerShell, set the paths and run the five-cycle direct lifecycle on the original view and a separate short HD2D diagnostic. Set `--background` to the observed load condition. Do not send anyone the raw config, prompts, snapshot or private logs.

       $G = 'D:\Fronglet-tools\Godot-4.7.2-dotnet.exe'
       $S = 'D:\private-fixtures\selected-setup.json'
       $W = 'D:\private-fixtures\two-actor-copy.sqlite'
       $D = 'D:\private-fixtures\verified-direct.json'
       dotnet build Fronglet.csproj
       dotnet build tests/Fronglet.Tests.csproj -c Release
       python -B tools/next-acceptance/run.py native-live 'D:\private-results\five-original' --background idle --godot $G --setup $S --snapshot $W --direct-spec $D --ground 1 --sun 1 --seconds 60 --warmup 30 --cycles 5
       python -B tools/next-acceptance/run.py native-live 'D:\private-results\one-mesh' --background idle --godot $G --setup $S --snapshot $W --direct-spec $D --ground 1 --sun 1 --seconds 30 --warmup 10 --cycles 1 --preview --preview-next

   `--preview` alone uses the existing HD2D world with sprite billboards. To request the **new** mesh path, add `--preview-next`; the runner passes both `--hd2d-world-preview` and `--hd2d-world-next` after Godot's user-argument separator (`--`). This is a rendered launch option, not a headless, cancel or re-audit option. The engine's receipt verifies actual `hd2d`, the requested size and Forward+, and fails if the original 2D view is used as fallback. It does not record an actor presenter subtype. In `stages.json`, `nativePresentation` preserves the requested route and exact presentation flags separately from `engineObservedPresentation`; `engineObservedVariant` stays null. Keep `native.summary.json` with the renderer, backend, source and loaded DLL identities. Do not infer rig counts from Forward+ or from the flags alone.

   For a direct rig/pixel witness, close the live run and run the existing rendered mock proof on that same source, in the disposable account. Keep both receipts and their independent scopes:

       powershell -NoProfile -File tools/hd2d-world-proof/Run-ActorProof.ps1 -GodotPath $G -MeshActors

   Require both native client sizes, a matching frozen mock fixture, actual 3D actor rigs with zero sprite fallback, and validated PNGs. See [the actor proof contract](../../../tools/hd2d-world-proof/README.md). On the live run the on-screen `HD2D next preview` label and a locally inspected frame can separately corroborate the route; neither corroborator turns the short inference window into mesh endurance. Do not add `--next-visual-saves` for these presentation diagnostics.

3. After successful cleanup, run the real **30-minute rendered** window (separate readiness/warmup and shutdown). A partial, canceled, short, mock, or headless run is not sustained evidence.

       python -B tools/next-acceptance/run.py native-live 'D:\private-results\direct-soak' --background idle --godot $G --setup $S --snapshot $W --direct-spec $D --ground 1 --sun 1 --seconds 1800 --warmup 60 --cycles 1

   The same command with 3600 or 7200 seconds explicitly requests an Extended measurement. Add `--include-capacity-soak` on a separate new run to additionally do zero-population readiness plus a separate *non-rendered* selected-setup 30–120-minute capacity workload. Omit `--direct-spec` only for intentional Bionic compatibility. Multi-cycle runs repeat the full wall interval; five × 1800 s is 150 measured minutes, not thirty. A successful two-actor sample never authorizes or measures 10/20/40 or concurrent GPU kernels.

4. Direct standalone capacity CLI, still on the same exclusive workload lock:

       dotnet run --no-build -c Release --project tests/Fronglet.Tests.csproj -- --capacity-lab $S quick 1 1 30 1 'D:\private-results\quick-direct.json' "--llama-cpp-spec=$D"

   The positional 30 above is the soak-minutes setting; quick doesn't run for 30 minutes. Use `--backend=bionic` **instead of** the sidecar for explicit legacy mode. Bare real CLI invocation refuses instead of reading personal machine settings or attempting accidental Bionic. Native in-world tools reuse the world's direct fleet; the already-drained game holds the original lease. The hub's disposable tool evaluates the selected configuration only on explicit run under its own lease. Failure does not start a substitute backend.

## Limits fixed before collection

* Safety stop: available RAM <=512 MiB when known; no completion for 90 s while work is outstanding; process private growth above 128 MiB/min from the first post-30s measurement across at least 120 s; confirmed context/KV/budget failure; failed drain/release. Stop, keep evidence, do not continue to a larger population. Missing counters do not manufacture a safety pass.
* In `stages.json` → `v004Stability`, sustained-window gates require 1800 s measured, at least 30 s warm-up, observed start/end and ≥90% five-second bins, private growth ≤16 MiB/min, queue growth ≤0.25 pending actors/min, application error/rejection ≤5%, p95 engine-loop ≤50 ms, both represented profiles having an accepted decision, and available RAM ≥1024 MiB on ≥90% of samples. Timestamp-based OLS slopes on the measured window (not prep); unknown RAM/slope/frame data cannot pass. A finished long run with failed thresholds returns nonzero and keeps the failed manifest. Short diagnostics and pre-v0.04 lifecycle-only re-audits cannot print sustained acceptance; a current live re-audit reapplies the same gates. These thresholds describe an observed workload, not a game-wide stability guarantee or an automatic preset.
* The app counts successful engine applications separately from provider completions and visual speech delivery. Each selected profile's actually accepted speak actions are distinct from other accepted decisions. `eachProfileAcceptedSpeech` must be checked when asserting two-profile visible speech specifically. A direct sustained window must dispatch at least one observed native generation POST; the legacy host's unobserved native count stays null, not zero. Native POSTs are not the same as attempted provider requests, validated output, actual GPU predictions or accepted speech. Admission/provider means report their coverage; they are not device generation time. Release receipts report locally drained borrowed bindings separately from proven owned exit; uncertain borrowed reuse quarantine is retained without claiming remote quiescence. Only validated metrics and opaque profile digests enter the shareable report.
* Known input and output tokens for *all* completed workload divided by actually applied speech is reported only when both boundary counters cover the whole measurement. Reasoning is a subset of output and is not added twice. Inconsistent counts (including contradictions dropped by the provider) fail the usage-consistency gate and cannot produce a known combined cost. Omitted usage is `unknown` or `partial`, not zero or internally inconsistent. The ratio is not causal cost per request. Electricity, local prices and the value of unknown tokens are not assumed: unavailable monetary cost stays null. File-backed synthetic reports do not certify hardware/model or Windows export gates.
* Samples separate process private bytes, managed heap, Godot-tracked graphics, system availability and unknown external model allocation. Device-wide VRAM from headless capacity telemetry is separate, unattributed; a missing sensor does not mean zero. Fast/Normal/Slow still require sustained high-coverage evidence for the tested setup.

## Audit of Sam's supplied Windows evidence (December 19, 2026)

These are historical source-run observations from incoming commit `d529180e8cfff95509385c3b0a2c2685637fcfdf`, tree `19bba4867a219b0bbd5583f46fd462e3836977ae`. The four public `real-*-summary.json` receipts agree on the effective source digest, executing `Fronglet.dll` and core DLL hashes, the frozen setup/world fingerprints, actual direct backend and actual Forward+ renderer. The clean incoming checkout independently reproduces the source digest from 378 materialized inputs. These are not measurements of the new Python runner or of the exported executable.

| Source-run identity | SHA-256 |
| --- | --- |
| Effective source | `707ef16f5bc4def09cf5757c0bffd5295b23acf8db02fac20455bf3c8532b229` |
| Loaded `Fronglet.dll` | `224c29737e085e4c861dab55a8ea1a674bc3d0679ec22a1e989ad099d2ebeaa2` |
| Loaded core DLL | `89e23f1cd7ae0327afadcce44933a9f99e990470471d3e5b90ab9f99cdc6568b` |

* **Owned and borrowed lifecycle:** The five original-view 30-second source cycles recorded 57 started and finished HTTP attempts total with no retries, work starting and finishing for both profiles in each window, and all hub providers detached. Sam confirmed owned exits separately. The borrowed diagnostic records three HTTP attempts (one retry), two provider completions and a sampled lower bound of two delivered lines. Sam independently observed both borrowed fixture-owned services still running after game release. HTTP counts are not inherently applied decisions, spoken lines or proof of remote quiescence.
* **One sustained original-view workload:** After 60 seconds of warmup, a shared-load two-actor run measured 1,800.006 seconds and 361 five-second bins. Each selected profile applied decisions: Ground 393 and Sun 809, 1,202 total. This matches the measured native POST and provider HTTP counts for this run, with zero rejections, cancellations or retries. The supplied aggregate reports OLS private-memory growth 0.316 MiB/min (limit 16), pending-actor growth 0/min (limit 0.25), application error rate 0 (limit 5%), engine-loop p95 8 ms (limit 50), and minimum free RAM 15,941 MiB (floor 1,024). Engine-owned graphics were about 40 MiB; external-model and device-wide GPU allocations were not measured. This corroborates the *reported* sustained-threshold pass for the exact shared-load workload, not leak freedom, parallel GPU predictions or a larger-population preset. The private raw rows were not supplied, so the timestamp/coverage checks and OLS fits were not independently recomputed here.
* **No accepted speech during the soak:** Input 219,058 and combined completion 14,637 tokens were observed; reasoning remains unknown. There were zero accepted speak actions on both profiles, so tokens per applied speech and monetary cost per applied speech are null. The two accepted replies, two personal summaries and observed playback came from a separate audible menu preview with no world/save, not from this soak.
* **Short optional HD2D:** The historical 30-second direct run explicitly requested `--hd2d-world-next` using Sam's temporary orchestration hook without changing tracked runtime source. The raw-derived public summary reports active HD2D, Forward+, nine starts and nine completions and clean hub detachment. It has no rig receipt for that live run, and does not establish per-profile accepted speech or sustained HD2D performance. The repaired runner supplies the same user flags without an external hook.
* **Separate export identity:** The old outer return ZIP SHA-256 is `79d91b00c134bdf8bfc3386e5089c0e3d8d0ce8a1e7cf77fc1273d822e19993d`; its embedded Windows game artifact SHA-256 is `bc2343f112f5b70dc2795936b46b48e93e2e236687d5b8619da0033a60dc1164`. The source Windows run used SDK 11.0.100/runtime 11.0.0 (Godot 4.7.2 .NET); the prior Windows export used bundled runtime 11.0.1. The unchanged old smoke wrapper failed on the official template. Manual settings-based export checks do not certify that wrapper. Do not restamp the old artifact or transfer source-soak results to an untested export.
