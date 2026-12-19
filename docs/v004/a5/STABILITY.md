# v0.04 selected backend & measurable capacity

No personal save, model discovery or steady-state recommendation is required to run the synthetic controls. For live commands, use only a **disposable real-mode fixture** with a closed SQLite file and a matching setup export. Include one Ground and one Sun, with the exact selected profiles. Do not copy a live SQLite/WAL or use a personal world.

From the candidate root (Python 3.10+, .NET 11.0.101, matching Godot 4.7.2 .NET):

1. Run the synthetic C# routing/memory/lease probes and Python report controls:

       dotnet run --project tools/v004/a5/Probe.csproj -c Release
       python -B -m unittest discover -s tests/next/v004/a5 -v
       python -B -m unittest discover -s tests/next/endurance -v

2. Build the ordinary game and API test project. Give each run a fresh private output directory. In PowerShell, set the paths and run the five-cycle direct lifecycle on the original renderer and a separate short optional-view check. Do not send anyone the raw config, prompts, snapshot or private logs.

       $G = 'D:\Fronglet-tools\Godot-4.7.2-dotnet.exe'
       $S = 'D:\private-fixtures\selected-setup.json'
       $W = 'D:\private-fixtures\two-actor-copy.sqlite'
       $D = 'D:\private-fixtures\verified-direct.json'
       dotnet build Fronglet.csproj
       dotnet build tests/Fronglet.Tests.csproj -c Release
       python -B tools/next-acceptance/run.py native-live 'D:\private-results\five-original' --background idle --godot $G --setup $S --snapshot $W --direct-spec $D --ground 1 --sun 1 --seconds 60 --warmup 30 --cycles 5
       python -B tools/next-acceptance/run.py native-live 'D:\private-results\one-mesh' --background idle --godot $G --setup $S --snapshot $W --direct-spec $D --ground 1 --sun 1 --seconds 60 --warmup 30 --cycles 1 --preview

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
