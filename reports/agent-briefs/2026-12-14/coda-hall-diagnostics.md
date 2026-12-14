# Sam → Coda: passive shared-hall opportunity diagnostics

2026-12-14. Implement this bounded **diagnostic-only** unit. Read IMPLEMENTATION-CONTRACT.md and SOURCE-SNAPSHOT.md, then Rese's `03-light-work-candidates.md` section A. Both research returns are now reconciled; do not wait for them again.

## Goal

Explain why the recorded hall meals benefited only the contributor. Existing evidence captured six meal-offer contexts, all for that contributor; it did not demonstrate another Frong refusing a known meal. Trace the existing funnel without changing discovery, eligibility, generosity, scheduling, movement, prompts or transfers. Leave the behavior correction for a later evidence-based unit.

## Ownership

- `src/Simulation/Settlements.cs`: optional records at the actual `GetSettlementOffers` gates and existing settlement-event boundary.
- `src/Simulation/FoodAccountingDiagnostics.cs`: bounded session-local diagnostic types/sink/counters.
- `tests/StateHallEvaluation.cs`: opt-in trace output and existing CLI-compatible runner accounting.
- New `tests/HallOpportunityTraceChecks.cs` and a separate test-registration commit if necessary.

Do not edit `Simulation.cs`, `Cognition.cs`, `TaskPrompts.cs`, provider, hall-provisioning behavior, persistence, rendering or props. Coda 2 owns Capture/speech transport. If a queue hook is missing, record that stage as unknown and document a tiny proposed Sam follow-up; do not duplicate scheduler predicates and report them as observed reasons.

## Implementation

1. Make diagnostics explicitly opt-in and absent from world saves/model input. When disabled, preserve the current gate path and avoid per-offer trace scans/record allocations. In the trace path observe booleans/results where production evaluates them, without another CanSee, Reachable, Capture, RNG draw or eligibility calculation. Preserve short-circuit order, stable offer/ranking order and final Take(5). Unvisited predicates are **not evaluated**, not false.
2. Record stocked windows and actual offer-gate/capture records with actor/hall/time/revision and bounded correlation IDs. Join existing successful `DecisionQueued` callback, provider `EvaluationTrace`, selected action, Apply/diagnostic outcome and physical meal events using actual request IDs. Ambiguous pre-request joins remain unknown. Distinguish no capture, captured-no-offer, queue unknown/rejected, dispatch failure, delivered alternative choice, stale/rejected application, travel, interrupted/expired/depleted arrival and actual meal debit. Never label an unoffered or failed request a refusal.
3. Use streamed/bounded complete events with monotonic sequence or explicit truncation/overflow flags. A 256-event ring is not a complete trial log. Preserve old CLI; add trace options without silently enabling extra model calls. Diagnostic I/O overhead is not a gameplay performance result. Sink failure aborts the private evaluation explicitly; it must not create production fallback behavior.
4. Report per-actor/hall opportunity funnel, unknown/censored stages, contributors, strict distinct noncontributor beneficiaries, real deposits/meals and finite food balance. Keep shared aggregate Inventory semantics: do not count nonhall storage twice. Report actual wall/sim caps, requests/retries/repairs and nullable usage. Private raw prompts/logs stay outside Git.

## Acceptance

Use Rese A's fixtures: hunger 35 versus >35; invisibility/route/rank; active commitment below 85 versus urgent >=85; pending/no capture; queue/dispatch failure; valid other action; stale revision; stock gone before arrival; successful noncontributor meal; contributor meal is not adoption; trace truncation. Test actual gates, not a parallel eligibility implementation.

Mandatory scripted trace-off/on comparison from the same frozen fixture: normalized offered/chosen actions and order, targets, event sequence, final state and food balance match; no extra Capture/requests/transfers/save fields. Separately test disabled overhead/boundedness. New tests must execute through a test-registration commit when a runtime is available. Preserve existing tests and CLI.

Live AB/BA opportunity diagnostics, ordinary personalities and any behavior repair are **Sam's subsequent gate**, not required model runs in your environment. Return one diagnostic implementation commit plus tests/runner commit as useful, separate shared registration, exact replay/tests/results and remaining observability gaps. No adoption or efficiency claim. Stop after this unit.
