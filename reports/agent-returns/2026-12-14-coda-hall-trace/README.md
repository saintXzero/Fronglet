# Coda → Sam | Passive hall opportunity diagnostics
2026-12-14 | PARTIAL: implementation candidate, runtime acceptance pending.

## Exact handback
- Baseline: `51514f7528098fe98bbc3ca147d64d1606c22f6b`
- Baseline tree: `bc8417f3f76a39625a3b6ce3d701a52eda285774`
- Coda head: `6c2eb20644ddeb60a2dd2d6094d39e73d524d07b`
- Final tree: `b39227ce927feaa65f34b6fe52e00318572a55e5`
- Three commits, five files; 585 insertions, 27 deletions. See `commits.txt`.
- `0001`: optional gate/meal instrumentation and bounded trace; `0002`: private evaluation, funnel report, parity and failure fixtures; `0003`: separate shared Program registration.
- `MANIFEST.json`: SHA256 of each patch and changed-file fallback, Git blob IDs and modes. Fallback contains exact final bytes, not a full checkout.

## Integration
On an isolated checkout of the exact baseline, run:
```sh
git switch -c review/coda-hall-opportunities 51514f7528098fe98bbc3ca147d64d1606c22f6b
git am --keep-cr /path/to/handback/000*.patch
git rev-parse HEAD^{tree}
git diff --check 51514f7528098fe98bbc3ca147d64d1606c22f6b..HEAD
```
Expected tree above; replay commit IDs may differ due committer timestamps. If integrating atop newer Sam work, inspect/reconcile the separately registered Program changes. Never overwrite other collaborators' work using the fallback. No version, save schema, production prompt, scheduler, provider, rendering, settings or owner data changes. No remote writes.

## Diagnostic contract
- Explicit opt-in; disabled path does not collect hall gate records or sample passes. Trace observes production short circuits, ranking, actual final offers, existing queue callback, provider attempt trace and Apply result. No extra inference or eligibility probes intended. Production semantic parity is a test obligation, not yet proven.
- Monotonic sequence; up to 65,536 retained rows, 16M UTF-16 attempt-text characters, bounded 512-entry correlation/candidate buffers. Dropped/truncated rows explicitly flag incomplete evidence. No private writer runs inside simulation/provider callbacks. Output failure propagates from private evaluation; never convert it into gameplay fallback.
- Sampled stocked windows, capture records and real request IDs; pre-request correlation only when unambiguous in the queue pass. Null predicate means not evaluated. Actual dispatched prompt label/schema exposure is distinguished from offered choices, validated selection, application, physical trip and actual meal debit. Missing evidence is not refusal.
- Report strict distinct noncontributor beneficiaries only when complete, after a real earlier same-hall/resource deposit by sequence. Contributors excluded. Trace mode deliberately nulls legacy time-only beneficiaries/adoption fields; use `hall_trace_summary.report.strictNoncontributorBeneficiaries`. Global conservation uses the existing aggregate Inventory semantics; no double counting of nonhall storage. Samples are approximate, and other hall withdrawals outside the settlement-event boundary are not traced individually.
- Known observation gaps: no pre-capture skip or failed TryEnqueue callback in allowed files. Report no observed settlement capture / queue unknown or rejected; never duplicate scheduler predicates. Suggested Sam follow-up: passive QueueDecisionObservation(actor, revision, pass, optional request ID, actual first evaluated skip branch or actual TryEnqueue result) at existing decision points. External trip interruption reason may be unknown; release before observed arrival is distinct from confirmed depletion or expiry. Unreported token counts are null with missing counts. Retry evidence uses actual provider attempts and predecessor outcomes, not a guessed repair count.

## Acceptance commands (Sam)
```sh
dotnet build tests/Fronglet.Tests.csproj
dotnet run --project tests/Fronglet.Tests.csproj -- --hall-opportunity-checks
dotnet run --project tests/Fronglet.Tests.csproj
pwsh -File tools/Test-Fronglet.ps1
```
Focused fixtures: exact hunger/urgency thresholds, short-circuit visibility/route/rank, pending/no capture, real saturated queue, ambiguous correlation, fake HTTP failure/alternative/stale response, depleted arrival, real noncontributor vs contributor debits, boundedness, nullable telemetry, sink failure and frozen trace-off/on comparison. Parity compares normalized offers/choices/targets/order, actual events, snapshot, RNG, route counts, requests and finite food balance. Newly generated identifiers normalized by encounter order; frozen IDs retained. No real model calls in the scripted parity fixture. These fixtures are registered but not executed here.

Private live runner (only on Sam's approved isolated setup, separate fresh output filenames under ignored work/ or outside repo):
```sh
dotnet run --project tests/Fronglet.Tests.csproj -- --living-hall-live /private/setup.json /private/hall-off.jsonl 120 120
dotnet run --project tests/Fronglet.Tests.csproj -- --living-hall-live /private/setup.json /private/hall-on.jsonl 120 120 --trace-opportunities
```
Optional trailing integer sets trace capacity 1–65536. Repeat in AB/BA order for later live gate; same fixture/config and documented wall/sim caps. Model seed not requested; generosity-biased three-actor fixture does not establish ordinary personality adoption. Use private logs, not public reports. Compare actual offer exposure, delivery and physical debits before proposing any behavior repair. No model performance/adoption claim from this unit.

## Observed validation
- Supplied sparse bootstrap verified exact baseline tree; 285 materialized files, 1720 omitted historical/report blobs. Not a full archival audit.
- Fresh bootstrap plus `git am --keep-cr` of all three patches passed. Replay tree and all five fallback file bytes match; whitespace check passed and clean status. See `replay.txt`.
- Build, focused and aggregate tests, PowerShell regression command attempted: exit 127 (dotnet/pwsh missing). Godot, owner Bionic models and GPU runtime unavailable. See `validation.txt`. Compilation and actual fixture assertions, native tests and live AB/BA remain unverified. Sam must validate before accepting.
- Original six contributor-only offer contexts remain unexplained until evidence is collected; no refusal, voluntary adoption, or efficiency conclusion.
