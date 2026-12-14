# Sam: fresh typed-only evaluation

## Switch and executable mechanical suite

```
dotnet run --project tests/Fronglet.Tests.csproj -- --typed-speech-checks
dotnet run --project tests/Fronglet.Tests.csproj
```

Both commands are **unexecuted here** (missing .NET 11 runtime/SDK). New isolated suite uses actual loopback HTTP and synthetic scripted replies; no Bionic/model loads. Run it before live trials. It verifies request content/roles, actual schema and recipient parsing, legacy/default/historical parity, existing optional planner parity, no extra scripted calls, real world presentation/join/leave/snapshot path, ordinary scheduling and pair/group preview with existing summary requests. It is not a semantic evaluator.

## Exact opt-in for the private matched runner

Do not change production settings or the existing shared `StateHallEvaluation` runner. Add a private same-assembly test runner if needed; the flag is internal and available to `Fronglet.Tests` via existing InternalsVisibleTo. Both arms use the CURRENT compact builder, all historical switches false:

```csharp
LocalInferenceProvider Provider(bool typed, int seed, Action<PromptAttempt> trace) =>
    new(profiles) {
        TypedSpeechForEvaluation = typed,
        LegacyPromptsForEvaluation = false,
        PreviousSpeechForEvaluation = false,
        V034SpeechForEvaluation = false,
        V035SpeechForEvaluation = false,
        EvaluationSeed = seed,
        CaptureRejectedSpeechForEvaluation = true,
        RequireFullAllowance = true,
        EvaluationTrace = trace
    };
// Same captured immutable input and profiles; distinct request IDs only.
var frozen = world.Capture(actor);
if (frozen.SpeechPacket == null) throw new InvalidOperationException("Not a typed fixture");
var control = Provider(false, seed, controlTrace);
var candidate = Provider(true, seed, candidateTrace);
// ValidateAsync for each arm after the approved isolated load; apply AB or BA order.
// await provider.DecideAsync(frozen with { RequestId = Guid.NewGuid() }, token);
```

`profiles`, `seed`, `controlTrace`, `candidateTrace`, `world`, `actor` and `token` refer to Sam's private runner locals. `PromptAttempt` is the existing type in `PromptEvaluation.cs`. The excerpt is the actual switch, not a new CLI. The `--state-dialogue-eval` existing command compares historical builders and does not exercise this flag. No broad live evaluator was added; record the actual command when Sam integrates one. For free pair/group create separate providers with corresponding switches, scheduler and identical starting snapshots; use engine `Apply`, do not force utterances/recipients. For text-only preview pass the provider through the existing `ConversationPreviewRuntime.Provider` (same-assembly fixture) and preserve summaries. Capture actual per-arm transport traces and true delivered/accepted status.

## Fixtures to reuse

`tests/TypedSpeechRoutingChecks.cs::Fixture` accepts real `ConversationLine[]` records and `PerceivedFrong[]`; it derives state via existing `BuildPreviewTurnState` and projects through the same preview packet helper. Default three deterministic identities all named Moss (self, peer, third). Test cases in `RunAsync` freeze these exact semantic inputs, with GUID identity and local ordinal persisted in fixture evidence. For live frozen cases explicitly select the appropriate current model profile/species of the actor rather than substituting a model. Construct counterpart cases for each type; use real `Capture` on restored delivered snapshots for production cases.

| Case | Input (in order) | Required mechanical interpretation |
|---|---|---|
| Same names + delimiters | self: `I marked a path.` to peer; peer: `The sign reads: "blue \| gold".` to self; third: same text to all; peer: `Clouds look different today.` to self | One own assistant history record, two independent peer user rows, p1 = third. |
| Earlier question + third-party fact | peer: `I prefer berries.`; peer: `Do you remember my favorite food?`; third: `I prefer berries.` | Questioner and prior attributed report remain peer; latest from third. No ID or text conflation. |
| Competing questions | peer: `I prefer berries.` then `Do you remember my favorite food?`; third: `What is your name?` | Existing optional planner gets same input/call count; no new planner. |
| Null legacy IDs | repeat a delivered ID, add two equal `A yellow leaf.` rows with null IDs, third `The wind is cool.` with null ID | Dedup true duplicate ID; different local ordinals stay independent, no fabricated persistent IDs. |
| Addressing/privacy | peer private-to-third `What food do you prefer?`; unheard, pending, interrupted rows | No current addressed question; no excluded text. Audible private-to-other history remains audible, not a turn obligation. |
| Older question | peer `What would you make?` to self followed by six other-directed side notes | Exact earlier selected line retained outside last-six window. |
| Tight context | lengthy actual delivered history, earlier peer question, latest third statement | Whole-record history eviction, exact open question preserved, existing budget enforced. |
| Real world/preview | `WorldChecks`, `PreviewChecks` in new suite | Real join cutoff, pending/interrupted playback, departure, v3 round-trip; pair/group accepted turns, explicit summaries, recipient mapping and one request per turn. |

Use existing `P2ConversationRun.MakeWorld` scenarios `introduction`, `preference`, `feeling`, `followup`, `repeated-topic`, `salient-event` and real pair/group fixtures for original strata. Derive questions/memories from delivered lines, never force a favorable `TurnState` or mark unheard as delivered. For preference change, uncertain past, matched identity and question competition, stage actual delivered dialogue and capture it. Freeze and hash semantic input (including actor identity, actual audience, delivery, recipient, local order, exact state refs and editable guidance), excluding volatile request IDs. Preserve configured Thinking/Planning, model IDs/quantization, context and backend. Keep the synthetic mechanics separate from live semantic cases.

## Matched acceptance (Sam-owned; not run)

- Minimum original 18 probes (6 scenarios × 41/73/109), 12 added targeted cases, both types, free pair/group 10–12 turns each, three matched seeds as feasible. AB/BA ordering. Report skipped cases and full reasons. Do not use previous 17/18 or 12/12 as the current control. Keep Thinking-on a separately approved matched cell rather than silently changing it.
- Use private disposable config/worlds and output paths; existing `BackendWorkloadLock`, `RequireFullAllowance`, attempt tracing and owner inventory/cleanup pattern from `StateHallEvaluation`. Preserve borrowed instances; drain before cleanup; no hidden model substitution. Hash owner files and inventory before/after.
- Mechanical gate: actual roles, identities, delivery privacy and recipient mapping, no new schema/scheduler/repair policy, native/core regressions clear. Semantic gate separately blinded: relevance/direct answer, correct self/partner/recipient, attribution/grounded uncertainty vs invented events, no scaffold/narration, non-echo or natural closure, topic progression. Mark ambiguous and failures, ideally two reviewers. Report engine admissions separately from semantic passes; mechanical pass is not semantic promotion.
- Sum actual reported input+combined output including failed/repair/retry/planning/summary attempts; reasoning already included in combined output must not be added twice. Count unknown usage, canceled/stale, discovery/cleanup and missing denominators explicitly. Per accepted and semantic-accepted totals (undefined if zero), p50/p95 wall and HTTP, queue wait; no claim of savings on incomplete telemetry. Summaries separately scored only if actually generated. Gate: no new privacy/identity violations; at least canonical admissions/semantic passes in both fixed strata and improved targeted attribution without worse grounding/repetition; matched complete cost no worse. Mixed evidence remains review-only. No production activation/version bump.
