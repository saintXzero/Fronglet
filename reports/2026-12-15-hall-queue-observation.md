# Hall queue observation acceptance — 2026-12-15

The passive hall trace now records the actual queue branch and admission result for each actor. This closes the missing pre-capture observation path identified in Coda's return. It does not change hall eligibility, choices, prompts, scheduling policy or food transfers. Live-model diagnosis of shared-hall use remains pending.

Reviewed implementation: `24c740e097d30eb063e081793a0b66b3d5ef7566`; integrated source: `971d510a20434cacbf878f51be6a085ee718042f`. All five implementation/test blobs match the tested review exactly. [Integration receipt](validation/2026-12-15-hall-queue/source-integration-receipt.json).

## Observed evidence

`QueueDecisions` records its actual first skip, or the result returned by its one existing `TryEnqueue` call. Records carry actor/pass/revision, mode, actual request/context revision when captured, pending request and current action. Branch ordering and short-circuit evaluation are preserved. No additional Capture, visibility/route probe, inference call, RNG draw, saved field or numeric-state authority is introduced. Logging remains internal, opt-in and within the existing bounded transient trace buffer.

The private per-actor/hall report adds observed admission/rejection counts, skip/mode counts and unobserved queue passes during sampled stocked windows. Historical or truncated rows remain unknown. `not_admitted` means the scheduler returned false; the trace does not infer a full queue, model refusal or the particular scheduler predicate. A queue observation in a stocked window does not itself establish that the actor saw, reached or was eligible to eat at that hall. Existing offer-gate, dispatch, application and physical-meal evidence remains separate.

## Validation

[Validation receipt and artifact hashes](validation/2026-12-15-hall-queue/acceptance.json).

- **56 focused hall checks pass**, including 21 added queue/report checks: ordered skip conditions, hunger boundaries, protected/urgent personal plans, one/two-permit meditation, actual conversation speakers/listeners and delivered-conversation summaries. Saturated-queue fixtures preserve exact request IDs; missing historical observations are not reconstructed. [Focused output](validation/2026-12-15-hall-queue/hall-focused.txt).
- **All 1,097 core checks and tools/Test-Fronglet.ps1 pass.** The Godot engine fixtures exercise mock cognition, lazy hub, close/save, input/render/audio, creation/preview, keyboard/pause/settings, rollback/roll-forward and exit. The two blocked-save warnings are intentional negative fixtures; no unexpected error or failure marker occurs. These were headless engine checks, not a fresh owner playtest. [Full output](validation/2026-12-15-hall-queue/full-regression.txt).
- Frozen scripted trace-off/on comparison preserves normalized full save, actual offer/choice order, targets, event sequence, RNG, route work, request count and finite food balance. Diagnostics remain absent from snapshots/reload. Existing bounded-overflow and sink-failure checks pass. This is mechanical parity, not live semantic/adoption or rendering-performance evidence.
- Review game build and canonical game-folder rebuild pass with **zero warnings/errors**. [Canonical build](validation/2026-12-15-hall-queue/canonical-build.txt).
- All seven owner configuration files remain byte-for-byte unchanged, including the existing uncommitted `config/world.json` edit. No personal save, backend instance, renderer setting, version or remote was changed.

Commands executed from the isolated review checkout with test APPDATA/LOCALAPPDATA and DOTNET_CLI_HOME redirected to the private validation directory:

```powershell
dotnet build tests/Fronglet.Tests.csproj --no-restore
dotnet tests/bin/Debug/net11.0/Fronglet.Tests.dll --hall-opportunity-checks
./tools/Test-Fronglet.ps1 -GodotPath 'C:\Users\GPT-CODEX\Tools\Godot\4.7.2-mono\Godot_v4.7.2-stable_mono_win64_console.exe'
```

## Live preflight and next gate

Bionic's local API is reachable and the exact configured Ground `qwen2.5-0.5b-instruct` / Sun `qwen3.5-2b` IDs are available. They are not the two currently loaded unrelated instances. The read-only sample at 19:48:36 UTC reports an RTX 4070 with **618 MiB free**, 11,395 MiB used and 31% device utilization; utilization varied during earlier reads. [Read-only inventory/telemetry](validation/2026-12-15-hall-queue/read-only-preflight.json). No inference, load, unload or reconfiguration request was made, and no existing instance was borrowed as a substitute.

The old December 5 disposable setup shares model IDs and several headline settings but differs from the current profiles in guidance, reasoning allowance, response mode, presence penalty and backend prediction settings. It was not used. A future live trial must freeze the then-current selected setup privately, retaining editable guidance and Thinking preferences, and preserve existing backend ownership.

When adequate headroom is available, run the existing three-actor staged fixture using that private setup, then diagnose the observed opportunity/dispatch/choice/execution stage before proposing any behavior repair. The staged fixture deliberately favors generosity; it does not establish ordinary-personality adoption. Relevant command shape:

```powershell
dotnet tests/bin/Debug/net11.0/Fronglet.Tests.dll --living-hall-live <private-current-setup.json> <private-output.jsonl> 120 90 --trace-opportunities 65536
```

No live requests, latency, token costs, adoption improvements or capacity results are claimed by this update. Natural dialogue, ordinary voluntary hall use, sustained town progression and the separate live-world prop/HD2D adapter remain open. Fronglet remains **v0.03.6**, Bionic and the existing 2D Compatibility renderer.
