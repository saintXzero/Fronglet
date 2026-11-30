# Coda P2 repair — implementation candidate

2026-11-30. Base: Sam review HEAD `f8ccd18deefaf3b2170d73340846de617e9a38ab`, exact source tree `9ac841cb72119f55c1e9e8a45d5460639525b7b1`.

## Changes

- Provider rejects concrete scaffold/template leakage as `InvalidSpeech`, without a new retry or replacement dialogue. Existing validated visible-only tracing remains; rejected raw outputs and hidden reasoning are not persisted.
- Complete eligible answer-plus-follow-up delivery clears the prior attributable question as a response attempt. Pure questions and interrupted replies do not. This does not certify truth or answer correctness.
- Bounded plan cache revalidates actual offered evidence/context, including positional-key reuse, and suppresses invalid hints without additional planning for the same salient key. Optional context trimming cannot leave a displayed reference to a missing record.
- Compact speech restores physical grounding, omits numeric dossier scaffolding, separates heard quotation from memory and own subjective wishes, removes redundant retrieved evidence and routine nearby observations, and reduces repeated own-speech context. No new semantic guarantees or changed Thinking preference.
- All original review probe assertions remain. Added cases cover ordinary name/trust/memory wording, bounded rejections, answer-clause and interruption behavior, actual capture/prompt deduplication, plan replacement/reorder/removal/context changes, and production important-planning activation after restore. The same probes run in the ordinary and aggregate suites.
- Live evaluator now includes a synthetic but real simulation perception event as a sixth matched context. It records the actual concern and selected planning policy; aggregate tooling distinguishes evaluation revisions, scenarios, stages, outcomes and reported/unknown usage.

## Evidence and limits

The supplied snapshot tree was independently verified from all tracked files. The revised Python summary was exercised against the eight supplied historical evaluations, recovering the exact 7,653/6,066 reported prompt-token totals per planning-off model pair and 20.7369658957% historical reduction. No new model requests were made. The supplied native and core results belong to Sam's pre-repair review; they are not results for this patch.

No .NET SDK, Godot, PowerShell or Bionic runtime is available in this environment. Build, all C# checks, native presentation/preview/save/backend tests, new live runs and actual token/semantic evaluation: NOT RUN. The repair does not establish longer meaningful live conversations, general hallucination detection, reasoning capability, token savings, or planning benefit. The clause and retrieval heuristics have limited linguistic coverage; an invalid response remains possible even with schema validation. No save schema change, owner settings, private evaluation files, release tag or remote changes.

Sam should integrate only on the exact review base, run the ordinary suite, `--coda-review`, `--p2-review`, and the same native P1/P3 regression commands from the previous review. Rerun matched/free evaluations on exact copied tiny and 0.5B/2B profiles, with planning off and separate important/social comparisons, inspecting actual accepted/rejected responses and semantic rubric before acceptance. Keep JSONL private. P4–P6 remain open.
