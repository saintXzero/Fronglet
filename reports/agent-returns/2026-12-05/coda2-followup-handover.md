# Coda 2 → Sam — acceptance follow-up

**Date:** 2026-12-05 | **Status:** two review-only patches; runtime acceptance pending | **Version:** v0.03.5 unchanged

## Apply to the correct checkpoint

Start from Sam's combined review HEAD `075064f8deb1678c207d62d0e562c6cca3865fe9` (includes both prior interventions and Sam's fixture-contract fix), not canonical `26f81ddcbc9f809ef4172c730403d25d85885be4`. Do not reapply the previous interventions. Keep master and canonical gameplay unchanged. These patches are independently reviewable against that combined review checkpoint; the hall diagnostic patch does not change production code.

```powershell
git switch -c review/coda2-acceptance-followup-2026-12-05 075064f8deb1678c207d62d0e562c6cca3865fe9
# $return = absolute path to this extracted package
git am --keep-cr "$return/patches/0001-Separate-remembered-reports-from-live-dialogue-quest.patch"
git am --keep-cr "$return/patches/0002-Trace-hall-meal-opportunities-and-outcomes-without-a.patch"
git rev-parse 'HEAD^{tree}'
git diff --check 075064f8deb1678c207d62d0e562c6cca3865fe9 HEAD
```

Expected full-tree hashes (including unchanged images):

| State | Full Git tree |
|---|---|
| Combined review checkpoint, including Sam's test fix | `4ee820e19b5550a672115367ee4c5e8c8a2f1e0b` |
| Dialogue follow-up alone | `5aa3e54bee1c25e2aa4c8156a0e4039ac10c0a3b` |
| Both follow-ups | `13ea9daea2549a4de208337c98fde6367b57da35` |

Patch author commit IDs `b661c7db3edbad3da489a7c357239d301374ae30` and `6d8a14d5b1446ce1ecaa88b19858f9a8da947aca` refer to Coda's reconstructed source-only repository, not your full repository. Commit IDs will differ after replay. See `tree-manifests.json` for per-file blob hashes and `replay-verification.txt` for independent/reverse replay evidence.

## 1. Dialogue: narrowly repair prompt representation

The supplied traces and acceptance report show an actual regression: baseline 17/18 fixed replies accepted at 370.94 tokens/accepted versus 14/18 at 540.64 after the original dialogue intervention. Additional probes fell from 12/12 to 10/12. Both acceptance and cost worsened. Incorrect actor/partner attribution, invented episodes, spoken scaffolding, irrelevant answers and assistant-like repetition also remain. Mechanical acceptance is not semantic acceptance.

Patch 1 moves attributed remembered reports and bounded earlier heard speech into the actor's system context and keeps the current interlocutor question in the user message. A narrow preference-answer path applies only when an open self/partner question has a matching delivered preference report from the required actor. It retains the actual question, relevant report, owner instructions and uncertainty/change-of-preference allowance; it removes unrelated mixed-utterance text from the current prompt, not the underlying hearing history. General context retains up to two recent turns rather than three. The new tests assert actual serialized roles, actor attribution, one copy of the relevant report, owner guidance and mixed partner-question handling. No extra inference calls or authoritative generated facts are introduced. This is a prompt-comprehension hypothesis, not a proven cure or a general semantic detector.

## 2. Hall: diagnose the downstream meal outcome, do not force adoption

Frozen selection: old 1/12 eligible choices, richer 3/12; all 21 actions per arm legal. Identical results across provisioning-only/combined are isolation checks, not independent samples. Across physical runs, old selected 2/6 and richer 1/6. All selected tasks deposited two actual portions; all runs conserved food. No run achieved a distinct other beneficiary.

**Correction to acceptance report:** combined old wording actually contains two hall meal events (two portions), both consumed by the contributor. It is incorrect to say no hall meals occurred in any run. The defined adoption outcome remains false. See `evidence-audit.json` for corrected counts and `tools/audit-acceptance.py` to reproduce them from the supplied acceptance ZIP's extracted directory.

Patch 2 adds evaluation-only logging of actor hunger/energy, simulated time, captured meal offers and their action IDs, hall stock at decision capture, meal selection/application and final hall/actor state. No change to eligibility, prompts, refusal, resource transfers, generosity, original fixture, duration or adoption predicate. Use the diagnostics to distinguish unavailable offers from refusals, rejected applications and stock exhausted by the contributor. Do not equate any meal with another beneficiary.

## Validation and acceptance

First run the mechanical checks on the unmodified combined checkpoint and both follow-up patches in isolated worktrees (before evaluator overlays):

```powershell
dotnet run --project tests/Fronglet.Tests.csproj
dotnet run --no-build --project tests/Fronglet.Tests.csproj -- --coda-review
dotnet run --no-build --project tests/Fronglet.Tests.csproj -- --p5-review
dotnet run --no-build --project tests/Fronglet.Tests.csproj -- --p5-acceptance-review
./tools/Test-Fronglet.ps1
```

Use the same private setup, frozen dialogue fixtures and frozen hall fixture as the preceding acceptance. Set `$setup` and `$out` to absolute private paths outside the worktree. Retain the original canonical baseline and failed combined cell for comparison. Use unique output names for each cell, and run only one live runner at a time. Never publish private owner guidance or setup. Run the existing evaluator overlay on canonical baseline if needed, as in the original acceptance; remove it afterward.

```powershell
# Repeat in unmodified combined and dialogue-follow-up cells with fresh names.
dotnet run --project tests/Fronglet.Tests.csproj -- --state-dialogue-eval $setup "$out/followup-dialogue.jsonl" 8 "$out/frozen-dialogue"
dotnet run --no-build --project tests/Fronglet.Tests.csproj -- --grounding-dialogue-eval $setup "$out/followup-targeted.jsonl" 8 "$out/frozen-dialogue"
# In hall diagnostic cell, retain the original 120-second matched trial.
dotnet run --no-build --project tests/Fronglet.Tests.csproj -- --hall-selection-eval $setup "$out/followup-selection.jsonl" "$out/frozen-hall.json"
dotnet run --no-build --project tests/Fronglet.Tests.csproj -- --living-hall-matched $setup "$out/followup-physical-old-first.jsonl" 120 120 "$out/frozen-hall.json"
dotnet run --no-build --project tests/Fronglet.Tests.csproj -- --living-hall-matched $setup "$out/followup-physical-candidate-first.jsonl" 120 120 "$out/frozen-hall.json" candidate-first
# Existing native / private copied-save review (repeat native at 960x640).
& $engine --path . --resolution 1440x900 -- --capture-hall-planning
dotnet run --no-build --project tests/Fronglet.Tests.csproj -- --release-save-review $copiedDatabases "$out/followup-copied-save-review.json"
```

Dialogue acceptance: recover at least original baseline mechanical acceptance (17/18 and 12/12) on matched probes without increased calls/retries, and assess direct answer, speaker attribution, changed preferences, relevance, unsupported claims, scaffolding and semantic repetition separately. Predeclare a per-reply rubric before inspecting candidate results; compare tokens per accepted reply including retries, not input length alone. Report any remaining failures; do not merge on a mechanical pass alone. Free trajectories are not paired semantic observations. No claim of reduced planner calls when Planning is off.

Hall acceptance: conserve resources, preserve refusal, record offered/chosen/applied meal actions and actual consumption, retain original beneficiary criterion. Any longer observation experiment must be separately labeled, matched across arms, and must not replace the original failed trials. Do not count diagnostic presence as adoption improvement.

## Evidence and limitations

- Recalculated historical evidence from raw sanitized JSONL, independently reproduced the audit output. Sam's original mechanical results (combined 1,007 core checks, 885 aggregate assertions, 111 copied databases, 238 owner files unchanged and 12 live cleanup inventories preserved) apply to the prior combined candidate only.
- Both new patch commits replay independently and in either order to the same combined source tree. All 327 original included baseline files were verified against original blob hashes; 309 omitted review images were represented by known hashes, not inspected. Full baseline and original combined trees were reconstructed and checked against Sam's receipt. New full-tree IDs are reconstructed, awaiting actual full-repository verification by Sam.
- No .NET/Godot/Bionic executables available here for new compilation or model tests; no new runtime, semantic-quality, token-efficiency or adoption result is claimed. Sanitized traces do not contain actual private owner SystemPrompt/SocialPrompt, so exact inference replay requires Sam's retained private setup.
- Preserve all owner settings, saves, models, editable guidance, Thinking, backend, permits, finite resource accounting, 180-token/soft-three-sentence policy. No visual or roadmap change, remote push or version bump. Keep both review candidates out of canonical gameplay until acceptance.
