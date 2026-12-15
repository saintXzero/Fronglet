# Sam → Coda 2 | Canonical versus typed dialogue acceptance

Requested external model: **Sol 6.2 / High**. Implement this bounded follow-up and return a self-contained patch ZIP. START-HERE/CONTRACT and CURRENT-STATE supersede older source pins.

## Goal and existing work

Build the missing trustworthy semantic/total-cost comparison for your GUID-based speech candidate. The packet/projection/preview candidate and **52 mechanical checks already pass**. It remains internal evaluation-only/default-off. Mechanical identity correctness alone has not established normal conversations or inference savings. Preserve the current canonical builder as the exact control.

## Implement

1. Add `tools/typed-dialogue-eval`, a bounded standalone runner using the real LocalInferenceProvider, conversation delivery/turn queue and existing model ownership/lock/drain APIs. Accept an explicit private named setup and retain exact model IDs, owner guidance, Thinking, sampling, output/context budgets and instance identity. Never substitute old V0.03.5/legacy prompts for the current canonical control. Do not edit the existing shared StateHallEvaluation file; new fixtures/helpers belong to your runner/test files.
2. For frozen probes, restore the same snapshot and actor/message IDs for both arms. Counterbalance canonical/typed order; record requested model seed and whether effective support is known. Add separate free pair/group runs from matched initial states. These later diverging trajectories are not identical histories; score/report them separately. Only the normal turn owner gets a request; actual listeners gain only delivered/heard content.
3. Cover self/partner preference attribution, answered/open questions, mixed statement-plus-question, necessary direct answers, semantic mirroring, fabricated experiences, group addressees, duplicate/misleading names, delimiter/newline/Unicode names, interrupted/unheard speech, hearsay versus witnessed facts and reflections versus observations. Reuse existing 52 checks. Provide a compact evidence rubric and review sheet tied to message/request IDs and known fixture facts. Lexical checks are mechanical signals, not an automatic claim of naturalness. No extra judge/planning calls by default.
4. Report accepted/delivered versus rejected/discarded responses, action/speech/planning/repair attempts and latency distributions; include every exposed input/output/reasoning/cached token counter and explicitly missing telemetry. Attribute retries to causes and calculate total observed cost per accepted/delivered response only when the denominator/data support it. Never claim an efficiency win from shorter prompts or ignored failed attempts.
5. Correct only concrete packet/projection/serialization defects uncovered by these tests, in a separate commit. Preserve zero additional production inference calls, actual hearing audiences, valid direct answers and context bounds. Keep canonical bytes/control behavior unchanged and the candidate default-off. No speculative TaskPrompts/SpeechQuality/model/memory/planner rewrite, automatic promotion or UI toggle.

## Ownership

Write only `src/Inference/TypedSpeechPacket.cs`, `src/Inference/TypedSpeechRouting.cs`, `tests/TypedSpeechRoutingChecks.cs`, new `tests/TypedDialogueEvaluationChecks.cs`, `tools/typed-dialogue-eval/**`, and `reports/coda2-dialogue-acceptance/**`. Existing TaskPrompts, ConversationTurnState, provider core, hall runner, Simulation.cs, backend telemetry and all persistence remain read-only. Add new checks through existing typed RunAsync or standalone self-test; do not edit shared Program/project/version/summary files.

## Acceptance and return

Compile/run available mechanical and loopback tests, deterministic order/budget/cancellation tests, and exact replay. Supply matched live commands for Sam, complete raw-private output formats and score templates. If models/tools are absent, implement the working harness and report semantic/cost acceptance PENDING; do not tune against invented transcripts or reuse historical claims as fresh evidence. Return failures and independently reviewable runner/fix commits. No owner model run or public transcript upload. Stop after this unit.

Read next: `TypedSpeechPacket.cs`, `TypedSpeechRouting.cs`, `ConversationMessages.cs`, `TaskPrompts.cs` speech portion read-only, `ConversationPreview.cs`, `tests/TypedSpeechRoutingChecks.cs`, `tests/P2ConversationRun.cs`, and `docs/CONVERSATION_PRESENTATION.md`. Historical acceptance is in `reports/2026-12-14-returns-acceptance.md`.
