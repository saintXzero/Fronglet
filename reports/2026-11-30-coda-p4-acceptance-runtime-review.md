# P4 acceptance repair — locally verified prototype unit

2026-11-30, Sam / Codex; `coda/v003-p4-acceptance-repair`.
**All six reported defects are repaired and verified.** P4 prototype functionality
is accepted, not a hardware preset or complete v0.03 release. Main remains v0.02;
no merge, release bump/tag or remote write. P2 semantics and P5/P6 remain open.

## Provenance

Incoming archive SHA256 `6c8bb8cbcc72b65d5d7ee7b5a546da31fc9eeb3f3d82bc6358fcab891689c0e5`.
Two patches replayed on `20d1b535fc61c5ed414d727dbabaf5f75edec55b` using
`git -c core.autocrlf=false -c core.whitespace=cr-at-eol am --keep-cr`.
Actual Coda-authored commits `571fa505da1c35ff0a9f2a5d1e38e785dc979bff` and
`cb831a9d2e5f8dc0543f803335542b20c4b0f98f`; imported tree exactly matches
`8564eb911fcfdbff55566d5ce42e1643d7c07711`.

Sam corrected the native review fixture to await one process frame before reading
SpinBox text. Its first synchronous check saw stale display text despite correct
numeric/request values. All display checks pass after Godot's deferred refresh;
no production behavior was changed for that correction. Repair captures use a
distinct directory; original failed-review screenshots remain intact.

## Executed checks

- Builds before/after instrumentation: **zero warnings/errors**.
- **25 standalone policy probes**, **131 P4 checks** (38 storage/protocol + 25
  policy + 68 lifecycle), **778 ordinary core checks** all pass.
- **25 aggregate suites / 662 assertions pass**, now including P4.
- Actual Godot mock scene, lazy hub, idle lab close, native checkpoint-on-close,
  interaction/render/audio/rollback integration pass. Component commands used the
  adjacent engine because tools/Test-Fronglet.ps1 assumes one inside its checkout.
- Native 1024x768 request (1024x640 scaled viewport) and 1440x900 captures inspected.
  Default speed 1.0, quarter values .25/.5/.75/1/1.25/4, selected setup preservation
  and emitted request values pass. Named setup routine 3.25 / decision 5.75 survive
  Save/Duplicate/Export/Delete/Import in isolated libraries, without a live world.
- Live hub exit during an active permit cancels/drains; retained report records
  actual acceleration **1.0** and verified owned release. Exact borrowed resource,
  instance and full configuration match before/after; no owned alias remains.
- **148 owner configuration/save files** hash-identical before/after. All fixture
  worlds, setup libraries and reports isolated; owner preferences not edited.

Synthetic lifecycle checks execute real preflight, provider parsing, world stepping,
scheduler and lease ledger with private fake HTTP/model control. Partial readiness,
categorical failures/null usage, active/queued cancellation, failed drain/no early
unload, failed release/lock retention, retry, borrowed protection, missing telemetry
and cross-stage cooldown pass. These are functional tests, not hardware evidence.

## Real-model Quick runs

Copied exact tiny profiles: Qwen2.5-0.5B + Qwen3.5-0.8B Artemis; Thinking off,
context 2048, backend slots 4 per model, weighted permits 2, active talkers setting 4.
Borrowed Qwen3.5-4B stays at context 16128 / parallel 4. No owner profiles changed.

| Run / stage | Actual Ground/Sun | Wall seconds | Accepted/received | Valid HTTP/attempts | Peak HTTP | Peak permits | Peak pending |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Small conservative | 1/1 | 20.04 | 5/5 | 5/5 | 1 | 2 | 1 |
| Small selected admission | 1/1 | 20.02 | 6/6 | 6/6 | 1 | 1 | 1 |
| Small selected population | 1/1 | 30.06 | 8/8 | 8/8 | 2 | 2 | 1 |
| Larger conservative | 2/2 | 20.03 | 7/7 | 7/7 | 2 | 2 | 1 |
| Larger selected admission | 2/2 | 20.01 | 13/13 | 13/13 | 2 | 2 | 2 |
| Larger selected population | 10/10 | 30.04 | 130/139 | 154/155 | 2 | 2 | 5 |

Readiness/load separately took 7.42s and 7.71s. All stages complete, no run-level
error, verified owned cleanup. Both Quick reports correctly withhold every preset.
Small total excluding readiness: 19/19 accepted, exact reported **3,649 input /
263 output / 0 reasoning tokens**. Larger total: 150/159 accepted, 175 HTTP attempts;
known **36,214 input / 3,112 output / 0 reasoning tokens on 174/175 attempts**.
The canceled request makes complete token totals **unknown**. HTTP includes extra
review/planning work and drain; it does not equal the logical decision count.

The 10+10 window safely rejects nine decisions and drains one canceled request after
the window. Reaction p95 is 926.6ms (139 received decisions). Workload includes
survival, routine, work, conversation, salient-event, retrieval and 13 meditations.
Its 130/139 engine acceptance is below the 95% candidate threshold. This short
window does not establish reliable twenty-actor capacity or meaningful dialogue.
Permit/HTTP peaks are not simultaneous GPU prediction counts; GPU telemetry is
device-wide. Mixed-stage totals are not homogeneous throughput measurements.

## Limits and next unit

No Extended candidate run, 30-minute Soak, Thinking-on/16K/8K acceptance, long-term
leak conclusion, first-token timing, rendered FPS or general P2 semantic acceptance.
Native actions use engine signals rather than manual pointer QA. Cooldown persists
within a lab run, not arbitrary future sessions; client cancellation does not prove
server cancellation. Existing source-image/export warnings are unchanged.

Private logs/config copies/reports and inventory receipts remain in ignored main
work/, prefixed coda-p4-repair-. Repair screenshots live under
reports/visuals/overhaul/p4-acceptance-repair-2026-11-30-*.
Next external Coda unit: **P5 finite autonomous settlement / town hall first**,
retaining P2 limitations and deferring P6. Pause for the owner's returned delivery.
