# v0.04 acceptance and evidence

Declare gates and thresholds before measuring. Report PASS / FAIL / NOT RUN separately, with source commit/tree, actual DLL/export identity, platform/tool/runtime versions and exact commands. An implementation can be delivered PARTIAL; missing native, real-model or export gates cannot become release acceptance.

| Gate | Required observations |
|---|---|
| G0 — baseline/scope | Exact offline bootstrap, clean baseline, twelve distinct requested Astra6.2 Max roles, exclusive ownership, no unrequested source/art/config/default changes. Protected seven config files unchanged. |
| G1 — regression | tools/Test-Fronglet.ps1 and relevant delivered focused suites; retain all baseline assertions and save/GUI/audio routes. Real source/DLL identity, no stale instrumented assembly. Record counts separately rather than adding overlapping suites. |
| G2 — selection/migration | Fresh direct setup; no Bionic installed; missing runtime/model; reviewed exact binding; duplicate/shared weights; explicit legacy Bionic; deliberate migration; bad pin/model/context/slots; incompatible native build/template; corrupt machine store; CLI precedence. No silent fallback or profile/Thinking rewrite. |
| G3 — ownership/errors | At least 100 automated synthetic start/cancel/partial-failure/hub/exit cycles; same-weight sharing, competing workload refusal, late result rejection, bounded queues/retries, context/KV failures and failed cleanup. Exact owned exit verified; borrowed/ambiguous processes untouched. No health/model-list-only proof of inference. |
| G4 — actual inference | At least one real accepted response from EACH represented exact profile; five bounded two-profile enter/save/hub/reload/exit cycles where hardware permits. Include owned, borrowed and partial startup/cancel paths. Observed result and release receipts; no process-list inference from names alone. Test original view and a short optional new-mesh view. |
| G5 — stability/capacity | Run at least a 30-minute real-model/native soak at the intended supported setup when available; offer 60–120-minute Extended mode. Collect post-warmup samples and comparable checkpoints. Establish/report tolerances for memory slope, queue growth, error rate and frame pacing before testing. Larger 10/20/40 actor runs are conditional capacity probes, never an unconditional 40-concurrent-prediction promise. A short two-actor sample is not a sustained preset. |
| G6 — copied saves | Legacy/public synthetic fixtures, both profiles unchanged, named setup import/export, no machine trust data in saves, conversation preview and summaries, manual/autosave, three backups, rollback + unsaved roll-forward, close/save-failure recovery. Terrain-v1/v2 geography preserved; no terrain-v3 downgrade claim. |
| G7 — actual exported package | On a fresh Windows extraction, launch without source tree/editor/development SDK/Bionic for direct mode. Verify prerequisites or self-contained runtime honestly. Native new-world/setup/replies/save/hub/reload/exit, 960×640 and1440×900, font/77 icons/audio/resources/SQLite, paths with spaces/non-ASCII, offline restart, clear missing-dependency/model messages. No cache/editor-only resource success substituted for export success. |
| G8 — distribution/readiness | Exact build/runtime/library/model identifiers and digests, dependency manifest/notices, no weights/personal data, reproducible artifact hashes, final source/tree and version0.04 consistency, remaining blockers. No public release/tag/remote writes by Dot. |

Use the existing test entry points; do not delete/rewrite tests to make counts green. Discover exact flags from the supplied source/tool READMEs. Useful existing commands:

```powershell
powershell -NoProfile -File tools/Test-Fronglet.ps1
dotnet run -c Release --project tools/llama-backend/BackendChecks.csproj -- self-test
python -B tools/pixel-icon-kit/bake.py --check
python -B tools/pixel-icon-kit/inventory.py --check
```

Add one documented v0.04 orchestrator for synthetic checks, focused native checks, real soak and exported-package smoke with explicit flags/paths and safe cancellation. Provide a small ordered Sam runbook; never require editing private settings by hand to reproduce an automated test. Use isolated output/profile/cache directories, copied fixtures and a shared workload lease; never open personal worlds. Include deliberate missing-runtime, cancelled-load, post-dispatch timeout and missing-exported-resource controls to prove the validators reject failures.

Inference accounting: record request counts, first attempts, retries/repairs, accepted/delivered replies, input/output/reasoning tokens where exposed, queue/admitted/accepted-response latency and total cost per accepted reply. Preserve unknown/cache-unavailable states. A lower prompt-token count alone is not efficiency. Report actual model dispatches separately from GUI population, permits and backend slots. Do not infer simultaneous GPU execution from HTTP concurrency or device utilization.

Current baseline evidence is supplied under source/reports and summarized in CURRENT-STATE.md. It does not certify candidate changes. The icon/font/PNG gates are already closed; rerun relevant checks for package resources, without commissioning new art. No new dialogue/hall adoption experiment is required by this release-focused assignment.
