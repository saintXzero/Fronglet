# Sam → Coda | Seeded Living Hall acceptance runner

Requested external model: **Sol 6.2 / High**. Implement this bounded unit, then return one self-contained patch ZIP. Read START-HERE and CONTRACT first. No additional onboarding is needed; the short CURRENT-STATE replaces your older baseline.

## Goal and existing work

Make the smallest pending gameplay milestone reproducible: a Frong voluntarily contributes finite food and a different, noncontributing Frong voluntarily eats it. Build a reusable multi-trial runner and complete opportunity reports; do not guess a cooperation repair.

Your passive trace is already integrated, including Sam's actual QueueDecisions branch/admission hook. **56 hall checks and all 1,097 core checks pass.** Do not reimplement that hook. `tests/StateHallEvaluation.cs::HallAsync` still runs one generosity-biased staged trial. The old December 5 test setup differs from current owner profiles; neither it nor model defaults may silently substitute for a selected setup.

## Implement

1. Extend/reuse the existing single-trial kernel for a bounded, resumable trial matrix. Accept an explicit private named setup, seed list, wall/sim limits and output directory. Freeze each starting snapshot before running; preserve identity and actual seed/state in records. Keep existing CLI behavior. A standalone `tools/hall-acceptance` runner may link relevant existing test helpers; it must not copy the backend ownership implementation.
2. Provide separately labeled staged/generosity-biased and ordinary-personality cases. Derive ordinary defaults from the selected setup/world defaults; never change traits, food, positions, hunger or schedules during the measured trajectory. Fixtures may initialize these once, explicitly recorded. Add self-care/legitimate alternative and depleted-arrival controls. Reuse existing engine transactions and gates.
3. Use current queue/offer/dispatch/application/physical evidence to classify where an opportunity stops. Include no-stock, no-observation, pending, not-due, protected work, non-admission, failed/invalid/censored requests, alternative choices, interrupted travel and actual finite meal debits. Do not equate any of these with unwillingness. A beneficiary must never deposit in that trial, and consume after a recorded matching hall/kind deposit. Record all trials, including zero-opportunity runs; never retry until a success appears.
4. Persist a bounded manifest/results stream with completed/cancelled/failed trial states. Resume only completed, fingerprint-matching runs; changed models/settings/world inputs require a new run identity. Interruptions and missing telemetry remain explicit. Do not advertise staged/ordinary differences as a matched intervention: their personalities differ. Support exact frozen input replay/trace-parity checks and counterbalanced order for genuinely matched candidate/control trials when supplied later.
5. Add deterministic/loopback acceptance tests for matrix iteration, manifests/resume mismatch, conservation, false beneficiary classification, cancellation and honest unknown/censored reporting. Use existing hooks and real scheduler/Apply paths, not a second eligibility implementation.

## Ownership

Write only `tests/StateHallEvaluation.cs` (hall/report/run lifecycle sections; preserve dialogue behavior), `tests/HallOpportunityTraceChecks.cs`, `tests/HallQueueGateChecks.cs`, new `tests/HallAcceptanceChecks.cs`, `tools/hall-acceptance/**`, and `reports/coda-hall-acceptance/**`. Connect new checks through the existing hall RunAsync entry, or provide standalone self-tests; do not edit shared `tests/Program.cs` or project files. All other source is read-only.

No production hall, prompt, personality, scheduling, transfer or save-policy change in this package. If a reproducible engine defect is discovered, return the failing fixture and a narrow proposed owning-file repair; Sam authorizes/integrates that next step after evidence. This avoids repeating unproven wording/forced-cooperation experiments.

## Acceptance and return

Run the existing 56 hall checks plus new cases and available regressions. Use mock/loopback first. Owner-hardware live trials are Sam's gate; missing Bionic/.NET is a truthful runtime limitation, not permission to fabricate outcomes. Return runnable exact commands for ordinary/staged trials, compact reason-count tables, all observed failures and patch/fallback manifests. No adopted-hall or efficiency claim without actual trajectories and complete accounting. Stop after this unit.

Read next: `tests/StateHallEvaluation.cs`, `HallOpportunityTraceChecks.cs`, `HallQueueGateChecks.cs`, `HallProvisioningChecks.cs`; `src/Simulation/SettlementFixture.cs`, `FoodAccountingDiagnostics.cs`, `HallProvisioning.cs` read-only; `reports/2026-12-15-hall-queue-observation.md`; Rese's `02-priority-plan.md` ranks 1–3 only.
