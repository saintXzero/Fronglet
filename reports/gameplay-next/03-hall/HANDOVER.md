# 03 | A Frong can remember seeing a real deposit without claiming the hall is still stocked

**Independent gameplay-next source:** `7e0dbf0f12b9b16808c670f59fb5e9898d290cf5`, tree `f624fc13e4ca041d9e5799558a87b483b736bdcc`. Independent and assembled commit/tree IDs live in the enclosing return manifests. Version stays v0.03.7. Candidate is **off by default**; not a new profession/cooperation policy.

## What the actual evidence says

Sam’s supplied `evidence/live-results.json` (`dailyLife.trials`), `ACCEPTANCE.md`, the current `GetSettlementOffers` → `CompactActionPrompt` → `AcceptSettlementOffer` → `StepKnownHallCheck` path, and the post-transfer `DepositItem` event are the primary sources. The question is specific to this engine’s measured trace and source; no external statistic or model benchmark is used.

| Frozen seed 4317; 60 simulated s each | Deposited portions | Remembered check requests queued | Visible meal requests queued | Observed meal choices applied / actual meals |
|---|---:|---:|---:|---:|
| Ordinary, previous daily-control | 2 | 34 | 0 | 0 / 0 |
| Ordinary, previous daily-candidate | 2 | 36 | 0 | 0 / 0 |
| Staged carried surplus, previous daily-control | 0 | 13 | 0 | 0 / 0 |
| Staged carried surplus, previous daily-candidate | 1 | 15 | 5 | 0 / 0 |

All four conserved food. No meal trip was selected in these runs; they do **not** show food being lost on a selected route. In the ordinary candidate 35 remembered opportunities ended in applied alternatives, one was censored at shutdown. In the carried control eight alternatives applied, four alternatives were rejected and one result was stale. Counts are different stages, not hunger/adoption rates. Old data does **not** tell us how often another creature actually saw a deposit or why it chose an alternative. No claim that phrasing alone fixes this.

## Implementation and limits

The runtime already publishes a genuine positive hall deposit after debiting personal inventory; before this change an eyewitness could remember the hall’s location, not the transfer. Now a donor who can see or is actually at the hall, or an awake bystander who can **see both ends at transfer time**, may retain one dated food-kind cue per personally known hall. A bystander hearing a donor behind it, seeing the building alone, or learning a rumor acquires no such cue. No new resource, magically transmitted fact, stock quantity, donor roster or live-stock lookup.

For up to 45 simulated seconds a fresh cue can qualify **only the unchanged conditional remembered-hall action**; for example, “I saw someone leave mushroom there recently. Food now unknown”. Actor and donor choices remain voluntary. There is no new inference, ranking adjustment, altered expiry on a trip, hidden reward, forced hunger, vision increase, route override, reservation or change to the original visible-stock meal. The cue does not add a second option. Even a hidden **empty** hall gives the same remembered offer. At the real destination check health, target, hunger and finite stock; the old engine performs the debit. The existing eight-hall cap, cooldown and 120 s location lifetime remain. Valid additive v3 evidence survives save/load; never transplant a cue to a relocated hall, discard it on an observed empty visit, and do not accept malformed kinds/timestamps. A historical cue is not unique portion provenance.

Wiring is deliberately minimal and Dot-owned: in `Settlements.TraceSettlement`, after enqueuing the real event, call `if(kind=="hall_food_deposited") ObserveHallMealDeposit(actor,target,resource,quantity);`. In the app at active/restored session binding, assign `_world.HallMealWitnessEnabled` from explicit `--hall-meal-witness`; keep the original parcel flag independent. No central file is part of the worker commit. The matched harness enables the existing parcel in **both** arms, records the same observations and varies only exposure of the new cue. No global migration.

The trace separates observed transfer, bystander sight, options before competing commitments, retained candidates, actual queued/dispatched/validated offers, applied alternative/selection, joined arrival and actual different-consumer debit. Unknowns stay unknown. A choice alone proves no transfer, and a witness record proves no choice.

## Executed on disposable Linux, .NET 11.0.101

See `checks.txt` and `scripted-funnel.json` here. Existing core: **1,100/1,100** passed. Focused suite: 237 checks, 32 added over supplied 205. Production-hook proof in a separate disposable copy with the exact one-line post-transaction simulation hook: 40 checks (overlaps focused tests; do not sum). The mandatory hook is exercised by a **real finite parcel followed by a remembered meal**: actual scheduler/provider serialization, scripted model-selection responses, game state transitions, arrival, post-transfer sight and a single noncontributor debit. An independent wait was accepted; real SQLite rollback/unsaved roll-forward, late depletion, missing destination, real navigation failure, survival gating, competing plan and malformed cue saves were also checked. The donor retains a portion. Disabled route does not create food observations. All game decisions in these mechanical proofs are explicitly scripted; no GPU or LLM result is claimed.

## Sam’s unexecuted live gate

Use the complete commands, frozen-case definitions and stop rules in `tools/hall-acceptance/README.md`, section “Gameplay-next: a personally witnessed deposit”. From the integrated checkout, first run `dotnet build tools/hall-acceptance/HallAcceptance.csproj -c Release`, then `dotnet tools/hall-acceptance/bin/Release/net11.0/Fronglet.Tests.dll self-test` and `witness-wiring-test`. Use a fresh private directory and the existing matched-evaluator transport with a verified selected setup. Do not silently substitute a backend. Preserve Ground/Sun, exact profiles, context, permits, guidance, Thinking, sampling, initial resources and schedule. Predeclare two seeds × ordinary/staged-surplus × control/candidate; do not tune seeds, top up or script an actor to create a meal. Examine `reasonCounts.witnessFunnel`, strict beneficiary/chain, full attempt/token/usage and cleanup records. Raw prompts, exports and snapshots stay private.

No installed, owner-approved game model endpoint/weights were supplied to this worker. Uncontrolled new-arm model-choice trials, Windows acceptance, and natural noncontributor adoption therefore remain **unmeasured**, not a pass. Excellent scripted results should not promote this candidate. No nested agent, remote, push, owner edit, version change, unreported allowlist exception or extra runtime dependency.
