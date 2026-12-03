# Coda 2 integration — mechanical acceptance, model behavior still open

2026-12-04. Candidate branch `feat/state-and-living-hall`. **Not released or merged to master; version remains v0.03.5.** No backend switch or broader roadmap work. The owner prefers external Coda 2/Rese/Vivi delegation; no local subagents ran for this acceptance pass.

## Exact integration

Coda's four patches were replayed on checkpoint `dd22b8b54695e4d6c34ab5b80465a8af51bf3b8a` in a clean detached checkout with preserved source bytes. Resulting full tree **3c5bdca17e46653e876e5f4a996af7fa43dd2054** and all 26 returned changed-file bytes match the supplied manifest. Local replay commits are `be9bdaf`, `2979f52`, `e9e9ac4`, `86473d7`, all authored Coda 2 (AI). The source-only synthetic commit IDs in Coda's ZIP are not these local commit IDs.

The initial replay in the normal checkout failed at index/worktree line-ending comparison; no source conflict was resolved by guessing. Isolated replay plus full-tree/blob verification established exact integration, then the feature branch was fast-forwarded. Whitespace validation honors CRLF at end-of-line (`core.whitespace=cr-at-eol`); no substantive whitespace issue was waived.

The integration retains the checkpoint's shared-stock transactions and typed stale-choice validation. It adds committed-goal conflict refusal, survival pause before captured decisions become stale, truthful unheard follow-up closure, delivered-only own speech, group questioner attribution, finite-food diagnostics, matched builder comparisons, a bounded real-model hall runner and isolated native Planning coverage. Save fields remain additive; diagnostic food counters are session-local and are not save authority.

## Local acceptance

- **989 ordinary core checks passed.**
- **36 aggregate suites / 867 assertions, zero failing suites.**
- Godot build: zero warnings/errors. Full `tools/Test-Fronglet.ps1` passed actual mock scene, lazy hub, close/save, input/render/audio/creation/pause/rollback/exit checks. Expected deliberate failed-save warnings are part of the regression fixture.
- Both native Hall Planning runs passed at exact **1440×900** and **960×640**, covering gather, return, exhaustion pause, ordinary rest, deposit, completion, carried/paused/completed reload and no duplicate deposit.
- **102 private copies of owner current/backup SQLite databases** loaded and round-tripped with no failures. Originals were not opened for writing. All **190 recorded owner configuration/save files** remain byte-identical by SHA-256.
- Both live runners cleaned up only their owned instances and reported original inventory preserved; inventory was empty before and after the trials. Exact selected Ground0.5B/Sun2B, 2,048 context, 120 configured output, Thinking off, **Planning off**; no owner model/profile changes.

Sam found a capture-only defect during visual inspection: some first screenshots caught the mock CRT fade over the inspector, despite underlying label checks passing. `HallPlanningCapture.Inspect` now waits for the boot overlay to leave the tree. Rebuilt and repeated both native runs; representative final paused/completed frames were inspected. No production boot/art behavior was changed. The 12 final evidence frames are under `reports/visuals/overhaul/state-hall-acceptance-2026-12-04-*`.

## Actual model measurements and limits

The new runner completed all 18 fixed cases per builder (six scenarios × three seeds), with matching starting snapshots and rotating order. Both builders use current captured state/retrieval, transport, limits and validators: this is **a v0.03.5 builder control, not a reconstruction of the complete historical engine**, and it does not isolate retrieval's separate effect. Free trajectories are reviewed separately.

| Fixed probes | v0.03.5 builders | State-aware candidate |
|---|---:|---:|
| Engine-accepted replies | 18/18 | 17/18 |
| Input tokens | 6,092 | 5,834 |
| Output tokens | 459 | 472 |
| Total tokens, all attempts | 6,551 | 6,306 |
| HTTP requests | 18 | 18 |
| Tokens per accepted reply | 363.9 | 370.9 |
| Social planner requests | 0 | 0 |

Input was 4.2% lower and total tokens 3.7% lower across all fixed attempts, but **cost per accepted reply was higher**. This is not a demonstrated quality/efficiency win. Planning was off, so no live planner-saving claim is possible. Deterministic fixtures prove the optional planner suppression path separately. There is no fresh Thinking-on or capacity result.

Manual transcript review found ignored own preferences, identity/perspective confusion, unsupported experiences, narration and semantic mirroring in both modes. Candidate free group speech paraphrased the same supposed experience; the baseline also invented shared history. Candidate free pair lasted longer without the baseline's exact repeated-line stall, but their trajectories diverged and this is not evidence that semantic quality is solved. The candidate's one fixed engine rejection is recorded separately from provider completion; a provider-valid response need not pass engine admission/quality guards.

**Unforced Living Hall trial:** 120.06 wall seconds / 96.75 simulated seconds, three actors in the deliberately generous staged fixture, actual completed hall, empty storage and one finite two-portion mushroom source. Provisioning was offered **5** times and selected **0** times. All **92** inference requests completed, no retries. Food was consumed directly; no hall delivery or beneficiary adoption occurred. Initial food2, final0, consumption2.00000145, production0, unexplained delta−0.00000145: within the0.001 conservation tolerance. Provider totals13,417 input /1,187 output tokens. This is a failed adoption observation, not a mechanical failure or proof that adoption can never occur. It is not a long settlement/capacity trial.

The scripted ordinary-decision queue tests and native fixture prove that validated selection physically gathers, transports, deposits and feeds another resident without forced intermediate steps. They **do not prove ordinary small models select the goal reliably**. No forced-choice rerun or model substitution was used to manufacture adoption.

[Sanitized measurement receipt](measurements/2026-12-04-state-hall-acceptance.json). Detailed prompts/trace files and copied owner saves stay in ignored work folders.

## Decision and next external assignment

Mechanics, regression compatibility and new tooling are locally verified. Semantic dialogue quality and real-model provisioning adoption remain unaccepted. Keep master/playable release on v0.03.5; retain this candidate for Rese's evidence-led prompt/affordance review. Do not start Phase2 logistics or Vivi's visual implementation in this patch. Rese should use the current failed cases to recommend one bounded intervention and a matched acceptance test, rather than increase penalties, add per-turn critics or claim fewer input tokens alone means improvement.
