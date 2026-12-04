# Coda 2 two-intervention acceptance

2026-12-04. **Review candidates, not a release.** Canonical gameplay source stays at `26f81ddcbc9f809ef4172c730403d25d85885be4` on `feat/state-and-living-hall`. Neither new intervention is merged into that gameplay source or master. Version remains v0.03.5; the current Bionic backend and owner models/preferences are unchanged.

## Replay and mechanical checks

The returned ZIP contains two Coda 2 authored patches (`746e903`, `0497805` in its source-only reconstruction). Sam replayed baseline, dialogue-only, provisioning-only and combined cells in separate worktrees, preserving authorship. All four **full** Git trees match their manifests, including the review images omitted from Coda's lean snapshot. Expected combined Coda tree: `d45f0d415994006caf21cd45f3e99daf3ae870e3`. Whitespace checks honor legitimate CRLF endings.

Local review branches:

- `review/coda2-dialogue-2026-12-04`: `f76b2e62b37a5e48d7b698369f0513f063f01448`.
- `review/coda2-provisioning-2026-12-04`: `1b6ef7deb4eaabc29a49f09ad3e8f42bcd20a4a8`.
- `review/coda2-two-interventions-2026-12-04`: `075064f8deb1678c207d62d0e562c6cca3865fe9`.

The original dialogue patch compiled but stopped the ordinary suite at `compact_prompt_separates_body_speaker_and_complementary_evidence`. Investigation confirmed the complementary fishing-rod memory and latest quotation remained present; the fixture expected the replaced `just said`/grounding wording. Sam's separate one-line test update asserts the new attributed `to you` quotation, actual system/user role sequence, one quotation occurrence, report-versus-proof instruction and all prior evidence/dossier/body exclusions. No production behavior or threshold was relaxed. All 16 focused P2 review probes pass. This fix is a separate Codex (AI) commit, retained above the two original Coda commits.

| Cell | Ordinary core checks | Aggregate assertions, 36 suites | Full Godot checks |
|---|---:|---:|---|
| Baseline | 989 | 867 | Passed |
| Dialogue only, fixture updated | 999 | 877 | Passed |
| Provisioning only | 997 | 875 | Passed |
| Combined, fixture updated | 1,007 | 885 | Passed |

All aggregate suites pass. Separate P5 review/acceptance runs also pass. All four Godot builds report zero warnings/errors; no engine errors in full-check logs. The full script covers the mock scene, lazy hub, close/save, input/render/audio/creation/pause/rollback/exit checks. Deliberately failed-save warnings are expected test stimuli.

Combined native Hall Planning fixtures passed at 1440×900 and 960×640, including finite gathering/deposit, exhaustion pause, reload and no duplicate deposit. Representative completed/paused images were inspected; this is not a manual inspection claim for every captured frame. **111 privately copied owner databases** loaded and round-tripped without failures. Original files were not opened for writing. The final owner/backend preservation receipt is in the measurement file.

## Matched real-model dialogue

All cells used the same private exported setup: Ground `qwen2.5-0.5b-instruct`, Sun `qwen3.5-2b`, context 2,048, configured output 120, Thinking off, Planning off. Exported settings match the preceding acceptance export apart from its newly generated setup ID. No owner guidance or profile was edited. Original six scenarios × three seeds and four additional scenarios × three seeds ran in every cell. All 20 original/free starting fixtures and 12 targeted starting fixtures have matching SHA-256 across cells. Generation seeds do not guarantee runtime determinism.

The table compares the production `state-aware-candidate` arm from the actual baseline checkout with the same arm after intervention. Embedded historical v0.03.5 builder arms are additional controls, not the baseline checkout. All four cells and all arms are retained in the sanitized accounting receipt.

| Fixed probes | Baseline | Dialogue intervention |
|---|---:|---:|
| Original engine-accepted replies | 17/18 | 14/18 |
| Original tokens, all attempts | 6,306 | 7,569 |
| Original tokens per accepted reply | 370.94 | 540.64 |
| Original retry attempts | 0 | 2 |
| Added targeted engine-accepted replies | 12/12 | 10/12 |
| Added targeted tokens, all attempts | 4,360 | 5,215 |
| Added targeted tokens per accepted reply | 363.33 | 521.50 |
| Added targeted retry attempts | 0 | 1 |

Provisioning-only reproduced baseline fixed outputs; combined reproduced dialogue-only fixed outputs. These are checks of isolation, not independent replications of the same findings. Token costs include rejected/repair attempts. No planner-call savings can be claimed with Planning off. Reported reasoning is zero on completed dialogue attempts; cache telemetry is unavailable. Latencies and input/output accounting are in the receipt, without a throughput/capacity claim.

Manual review covered the baseline/combined original and added fixed responses, plus whole candidate-arm free pair/group transcripts. There are narrow successes: the intervention correctly returns mushrooms in some probes and apples after one explicit preference change. However, it still confuses whose preference is being discussed, answers in the wrong domain, narrates prior speech and invents experiences. Examples include attributing the actor's apple preference to its partner, an unsupported dried-sunfruit episode, and repeating `Bii-kru-pi (you) to all` as speech. One fixed self-preference attempt copied `Wop-tik: What food do you prefer?` and correctly failed provider validation as a transcript label. Other scaffolding paraphrases passed narrow guards, demonstrating that provider/engine acceptance does not establish semantic quality.

Free conversations remain unnatural in both cells. The intervention's free pair repeated an assistant-like offer to help and then stalled after repeated replies; its group still narrated other speakers and invented bodily experiences. Free trajectories diverge, so later turns are not paired semantic observations. No blinded/predeclared semantic score or fabricated-experience rate is claimed. **Dialogue naturalness/attribution acceptance is not met, and there is no efficiency improvement in these measurements.**

## Voluntary provisioning

The frozen selection evaluator used seven cases × three seeds × two presentation arms: 42 requests per cell. Exactly the same captured context/typed choices are paired; allowed-action ordering and presentation-arm order are counterbalanced. Both provisioning-only and combined return identical selection results: old wording selected provisioning in **1/12** eligible opportunities; richer wording in **3/12**. All 21 choices per arm were legal. The nine cases per arm without a provision offer are kept separate from refusal. No selected action was applied in this selection-only test.

This is a small positive selection signal, not proof of sustained cooperation. The candidate selected in two beneficial fixtures and one still-eligible self-care fixture, while urgent/selfish/depleted cases remain constrained by unchanged eligibility. Personal food and legitimate alternative choices remain available. No threshold, ranking, resources or transfer code was changed to manufacture donations.

Four unforced physical runs used identical frozen initial world bytes and the original finite two-portion, funded-hall fixture, with generosity-biased staged actors. Each ran for 120 wall seconds (96.25–96.65 simulated seconds). Provisioning-only ran old wording first; combined ran richer wording first. Physical inference did not set a sampling seed, so these are matched initial states, not deterministic replay or a controlled estimate of order effects. No action was substituted or forced.

| Cell | Wording | Offers | Chosen/accepted | Portions deposited | Other beneficiaries | Conserved |
|---|---|---:|---:|---:|---:|---|
| provisioning-only | Old | 3 | 1 | 2 | 0 | True |
| provisioning-only | Richer | 3 | 0 | 0 | 0 | True |
| combined | Richer | 3 | 1 | 2 | 0 | True |
| combined | Old | 3 | 1 | 2 | 0 | True |

All selected provisioning tasks in these trials deposited two actual portions. Correction verified on 2026-12-05 against the raw JSONL: the combined old-wording arm contains two hall meal events (two portions), both eaten by its contributor. The other three arms have no hall meals. There were no distinct other beneficiaries in any arm, and the defined full adoption outcome was false in all four. Old wording selected 2/6 opportunities across physical runs; richer wording 1/6. This small, changing-trajectory sample does not establish a selection-rate improvement despite the frozen-choice signal. It does establish one unforced richer-description gather/deposit completion. Food conservation passed throughout; no duplicated or forced transfers occurred. Contributor consumption and consumption by another resident are separate outcomes; the latter remains unresolved. The original sanitized measurement receipt already records the two meals correctly.

Three in-flight requests were cancelled during the combined richer-arm shutdown/drain; their missing token usage remains unknown. No completed physical decision reports a provider error. All other physical attempts validated. The complete lab accounting includes historical controls, free conversations, refusals, rejected responses and retries; token totals are not treated as complete when cancelled telemetry is absent. All 12 live runs restored their initial empty model-instance inventory and released their own instances. All **238 recorded owner configuration/save files** remain byte-identical.


## Reproduction

Private setup and trace files remain under ignored `work/coda2-two-return-2026-12-04/`. Never publish the owner setup or raw owner guidance. Use fresh output filenames; runners refuse overwrite. One live runner at a time.

```powershell
# In each clean isolated cell, before evaluator overlays:
dotnet run --project tests/Fronglet.Tests.csproj
dotnet run --no-build --project tests/Fronglet.Tests.csproj -- --coda-review
dotnet run --no-build --project tests/Fronglet.Tests.csproj -- --p5-review
dotnet run --no-build --project tests/Fronglet.Tests.csproj -- --p5-acceptance-review
./tools/Test-Fronglet.ps1

# $setup/$out are absolute private paths outside the cell.
# Use prepare-dialogue-evaluator.py from Coda's return on baseline/provisioning-only first.
dotnet run --project tests/Fronglet.Tests.csproj -- --state-dialogue-eval $setup "$out/cell-dialogue.jsonl" 8 "$out/frozen-dialogue"
dotnet run --no-build --project tests/Fronglet.Tests.csproj -- --grounding-dialogue-eval $setup "$out/cell-targeted.jsonl" 8 "$out/frozen-dialogue"

# In provisioning-only and combined:
dotnet run --no-build --project tests/Fronglet.Tests.csproj -- --hall-selection-eval $setup "$out/cell-selection.jsonl" "$out/frozen-hall.json"
dotnet run --no-build --project tests/Fronglet.Tests.csproj -- --living-hall-matched $setup "$out/provisioning-only-physical.jsonl" 120 120 "$out/frozen-hall.json"
# Combined uses candidate-first to counterbalance the preceding baseline-first cell:
dotnet run --no-build --project tests/Fronglet.Tests.csproj -- --living-hall-matched $setup "$out/combined-physical.jsonl" 120 120 "$out/frozen-hall.json" candidate-first

# Actual native capture command, in combined; repeat with 960x640:
& $engine --path . --resolution 1440x900 -- --capture-hall-planning
# Database review uses private copies, never the owner's live library:
dotnet run --no-build --project tests/Fronglet.Tests.csproj -- --release-save-review $copiedDatabases "$out/copied-save-review.json"
```

The test-only dialogue overlay was removed from baseline/provisioning-only after evaluation. Coda's supplied audit tool and exact full-tree manifests are retained with the return. The final sanitized [measurement receipt](measurements/2026-12-04-two-interventions.json) contains usage, failures and preservation results.

## Decision

Keep both candidates available on their local review branches; do not promote them into canonical gameplay or master. Mechanical correctness is verified, while dialogue semantic quality regresses on acceptance/cost and remains unresolved. Provisioning representation merits further investigation but must not be forced into passing. Further experiments must preserve the failed original fixtures and clearly declare longer/changed scenarios in both arms. No model replacement, backend migration, visual implementation or release bump was made.

The owner separately requested three future-facing research assignments: [Rese for gameplay](agent-briefs/2026-12-04/rese-gameplay.md), [Vivi for restrained HD2D](agent-briefs/2026-12-04/vivi-hd2d.md), and [Rese 2 for asset production](agent-briefs/2026-12-04/rese-2-asset-pipeline.md). These are handovers for manual relay, not automatic implementation or agent dispatch.
