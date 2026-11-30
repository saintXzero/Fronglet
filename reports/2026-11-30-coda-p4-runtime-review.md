# P4 review — runtime baseline passes; acceptance repairs required

2026-11-30, Sam / Codex. Local `coda/v003-p4-model-setups` candidate.
The playable main checkout remains v0.02. No merge, release bump, tag or remote write.

## Provenance

Incoming archive SHA256: `49228c39c0ac512383af09592ef1d41b50826d2fde8e40f272582ecf52e4cf66`.
Five Coda-authored patches replayed with `git -c core.autocrlf=false am --keep-cr`
on `2284ff7aa8daca9041ece383185f75405dab5a8c`.
Imported HEAD `595727d2e93a01704108b2329ef30482b07a559b` matches expected tree
`b2870429546043d3329f389e062bf02a16434716`.
Sam adds review fixtures/evidence and retains Coda's authorship/implementation.

## Runtime evidence

- .NET build: zero warnings/errors, before and after review instrumentation.
- All **685 ordinary core checks pass**, including **38 P4 checks**.
- Existing aggregate: **22 suites / 531 checks pass**. This historical aggregate
  does not yet include P4 or the new acceptance probes.
- Actual Godot mock scene, lazy hub, idle P4 hub exit, checkpoint-on-close and
  interaction/render/audio integration pass.
- Native setup Save, Duplicate, Export, Delete and Import handlers ran against an
  isolated setup library; exact profiles/tuning roundtripped into a distinct ID.
  No world/backend workload was created. These are engine button signals, not a
  manual desktop pointer playtest or an HTTP witness for every editor action.
- Actual OpenGL captures inspected at requested 1440x900 and 1024x768. The smaller
  request produces a 1024x640 viewport under fixed aspect scaling. Setup content
  below the fold is scrollable; its bounds are not a clipping defect. Lab action
  and footer buttons fit in both captures.

Real CLI Quick: **one Ground + one Sun**, Qwen2.5-0.5B and Qwen3.5-0.8B Artemis,
copied profiles with Thinking off, context 2048, backend slots 4 per model,
weighted permits 2 and configured active talkers 4. No owner profile was edited.
Six serial production preflight contexts passed; readiness/load took 7.63 seconds.

| Sample | Actual Ground/Sun | Wall seconds | Accepted/received | HTTP attempts | Peak HTTP | Peak permits |
| --- | --- | --- | --- | --- | --- | --- |
| Conservative admission | 1/1 | 20.05 | 6/6 | 6 | 1 | 1 |
| Selected admission comparison | 1/1 | 20.04 | 6/6 | 6 | 2 | 2 |
| Selected short mixed sample | 1/1 | 30.05 | 8/8 | 8 | 1 | 2 |

Sample totals excluding preflight: **20/20 accepted, 20 HTTP attempts**, reported
**3,788 input / 289 output / 0 reasoning tokens**. No retries/received failures.
Quick correctly returned no recommendation. These mixed-stage totals are not a
homogeneous throughput benchmark or evidence of sustained 20/40-actor capacity.

Two native live exits during an active permit retained canceled reports, drained
cognition and released owned aliases. The final native acceptance command exits 1
because it also detects the numeric bug below; `FRONGLET_P4_HUB_EXIT_OK` and the
canceled report separately verify cleanup. Reports record actual acceleration 1.25.
Before/after native inventories match the borrowed `qwen3.5-4b` resource, exact
instance and full config (context 16128, parallel 4); no owned aliases remain.
Personal worlds were never selected by these fixtures.

## Acceptance failures — P4 not accepted

`dotnet run --project tests/Fronglet.Tests.csproj -- --p4-acceptance-review`
reports **five failures and two passing controls**. These synthetic policy fixtures
are not hardware measurements; a complete healthy fixture qualifies.

1. A context overflow in 100 attempts remains eligible at 99% validity.
2. A `ContextBudget` failure similarly remains eligible.
3. Repeated `KvCapacity` failures (2/200 attempts) remain eligible at 99% validity.
4. An empty observed-backend array qualifies because `.All(...)` is vacuously true.
5. A two-species sample with only one profile observation also qualifies.

Add categorical capacity vetoes and complete profile-to-observation checks. Retain
positive controls and exercise the actual escalation path: currently it stops only
at incomplete/empty/<80% logical validity, so known capacity errors can escalate.
Escalation is a source-review concern; the five recommendation failures are executed.

Native acceptance adds a sixth confirmed defect: **default acceleration is 1.25,
not requested 1.0**. SpinBox initializes Value before changing default Step=1 to .25.
Display rounds to 1.3 and the actual lab report uses 1.25. Set bounds/step before
value and preserve exact native values through selection/edit/save.

## Reproduction, evidence and limits

Raw logs, private exported setup, examples/reports and native inventory receipts
remain outside public Git in the main checkout's ignored `work/`, prefixed
`coda-p4-`. The external repair packet includes copies. Representative screenshots:
`reports/visuals/overhaul/p4-review-2026-11-30-*`.

Use the adjacent installed Godot console executable from this candidate checkout:

```powershell
Godot_console.exe --path . --resolution 1024x768 -- --p4-hub-smoke --capture-p4-review
Godot_console.exe --path . --resolution 1440x900 -- --p4-hub-smoke --capture-p4-review --p4-active-exit=C:/private/tiny-setup.json
```

First command is backend-free. Second explicitly contacts exported exact models,
waits for an active permit and requests coordinated hub exit. Both select isolated
library/setup/report directories; both intentionally exit 1 on the numeric defect.

No Extended run, 10+10 result, Thinking-on acceptance, 30-minute Soak, long-term
memory/leak conclusion, TTFT, semantic acceptance or rendered FPS claim. Passing
shutdown does not prove every partial-load/unavailable-telemetry/failed-drain path.
Add deterministic lab-session lifecycle/error tests and integrate P4 ordinary and
aggregate acceptance coverage before broader live runs. Existing source-image/export
warnings are outside this bounded repair.

Next: external Coda P4 repair, then pause for the owner's returned delivery. P2
general dialogue quality, P5 settlement and P6 final interface/release remain open.
