# Sam P2 review — changes required

Date: 2026-11-30. P2 compiles and preserves the existing regressions, but **conversation-quality acceptance remains open**. Three additional review probes fail and live replies still copy context, invent details and repeat. The isolated branch is `coda/v003-p2-conversation`; playable master remains v0.02. No release bump, merge or remote push.

## Provenance

Input: `Fronglet-Coda-v003-P2-conversation-quality.zip`, SHA256 `fcd09b2c40551912d3b0846f4f8e92281e4743aa89508e0df2d7d92dd2a9ba4c`. Reviewed the supplied README, notes and two patches; no bundled applicator was executed. Imported with `git -c core.autocrlf=false am --keep-cr` above Sam baseline `bff6ad43a2b6be1d8aac1c5fe5f4e1c35511fc97`.

The imported tree exactly matches Coda's expected `27f745293be593aa690b09da1447a70312b2b9c8`. Actual commits preserve Coda (AI) authorship:

- `ba61c50ee8230539c4b3d0a2927ffddd1722de26`: delivered acquaintance and adaptive intentions.
- `64585cbbef03d0464e57bc1ac3dce23a1f04944e`: compact prompts and live evaluator.

Sam added isolated review probes, an offline evaluation summarizer, evidence and a separate mock capture directory. No P2 production repair was applied during this review; the failing behavior is retained for Coda to reproduce.

## Executed regression and native checks

- `dotnet build Fronglet.csproj`: passed, zero warnings/errors; final review build also clean.
- `dotnet run --project tests/Fronglet.Tests.csproj`: all **637 standard core checks passed**.
- `--coda-review`: **21/21 existing aggregate suites**, 521 individual assertions, zero failed suites. This excludes Program-level checks and the three new separate review probes; it is not an all-tests acceptance claim.
- Actual Godot 4.7.2 Mono `--hub-smoke`, `--exit-smoke`, `--interaction-smoke`, and `--interaction-smoke --coda-preview-smoke`: passed lazy hub, checkpoint, input/render/audio/UI/rollback and paused preview coverage.
- Headless `--backend-review-smoke --backend-drain-review`: passed exclusive tool navigation, genuine failed mandatory save retention, noncooperative failed-drain recovery, five mock return/re-entry cycles and final close.
- Native `--capture-conversation-repair --p2-review` at requested 1440x900 and 1024x768: passed current-speaker/comprehension checks; inspected actual renders in `reports/visuals/overhaul/p2-review-2026-11-30-*`. Smaller actual viewport is 1024x640. These are muted mock presentation captures, not live semantic evidence. Existing export warnings remain.
- `dotnet run --project tests/Fronglet.Tests.csproj -- --p2-review`: **3/3 new acceptance probes failed**, without fixture exceptions. See `tests/P2ReviewChecks.cs` and `reports/measurements/2026-11-30-coda-p2-review-probes.json`.

Godot executable: `C:/Users/GPT-CODEX/Documents/Fronglet/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe`; worktree: `C:/Users/GPT-CODEX/Documents/Fronglet-coda-v003`. The regression script's components use this external engine explicitly because its automatic discovery assumes an engine inside the checkout.

## Matched live evaluation

Executed eight complete evaluations, sequentially, through the production P3 binding/admission/cleanup APIs:

| Configuration copied for disposable evaluation | Planning | Runs | Matched contexts per builder | Reported legacy prompt tokens | Reported compact prompt tokens |
| --- | --- | --- | --- | --- | --- |
| Qwen2.5-0.5B / Qwen3.5-0.8B Artemis | off | 3 | 5 fixed contexts repeated 3 times | 7,653 | 6,066 |
| Latest saved Qwen2.5-0.5B / Qwen3.5-2B profiles | off | 3 | 5 fixed contexts repeated 3 times | 7,653 | 6,066 |
| Tiny pair | important | 1 | 5 | 2,551 | 2,022 |
| Tiny pair | social | 1 | 5 | 3,491 | 2,930 |

Planning-off compact requests used **20.7% fewer reported prompt tokens** in these fixed contexts, with complete provider usage coverage. This is prompt-construction evidence on the same P2 snapshots, not comparison with the full historical simulation, total game token savings, speed improvement or semantic superiority. Repeated fixed contexts are not fifteen independent scenarios. Shared tokenizer behavior gives identical input totals for these two configurations; answers differ.

All HTTP stages, including social-focus planning, are included in the table. The important fixture generated no extra planning calls, so it does not exercise an actual important-event trigger. Social planning made three additional matched calls per builder and did not establish a quality benefit. One important/social run each is a small sample, not a replicated policy conclusion.

Across all eight evaluations: **193 HTTP attempts produced schema/parser-validated replies**, all 193 with reported input/output/reasoning usage; **184 decisions, 137 accepted by the simulation, zero provider-error decisions**. These are different counts: a valid JSON reply can still repeat and be rejected by the world. Additional planning explains HTTP versus decision counts. No server cancellation, capacity or sustained-memory conclusion follows.

The latest profiles were extracted through read-only SQLite access; only the two model-profile objects were copied. No personal world was instantiated, advanced or saved for evaluation. Both actual copies used Thinking off, 2,048 context and their original sampling/budgets/concurrency. No preference was silently changed. The currently saved pair is 0.5B/2B; this review does not claim testing a distinct 0.6B model or a 16K/8K Thinking configuration.

Native inventory before/after all evaluations matched exact loaded IDs, resource keys and full configuration. Only the borrowed `qwen3.5-4b` remained. Every evaluation reported preserved pre-existing evidence and cleanup of its owned aliases. Owner configuration and saves remain unchanged.

## Live quality findings

These are unblinded qualitative observations, not an automatic intelligence score:

- A compact preference reply copied `Wop-tik: I enjoy fishing by the pond.` followed by `About Wop-tik (perceived identity): affinity 51/100; trust 50` into its speech. JSON validity and the 100-character cap did not reject prompt scaffolding.
- A compact 2B introduction invented a shiny shell. A feeling response invented wings fluttering earlier that morning. Other replies invented prior repeated visits/activities absent from the disposable context. The compact prompt removed the former explicit furry-biped/paws/ears body reminder.
- A lonely self-report often received a generic question or invented observation instead of a grounded follow-up. Preference replies repeatedly echoed the other speaker's statement as their own response.
- In the three tiny planning-off free samples, compact generated **1, 1, 1** accepted new speech outputs before repetition endings, versus legacy **5, 10, 2**. With copied 0.5B/2B profiles, compact produced **1, 1, 5**, versus legacy **11, 9, 6**. Counts exclude scripted setup speech and rejected proposals. These unpaired stochastic free sessions are not matched token/performance comparisons; longer legacy sessions are not proof of meaningful conversation either. They do not substantiate the requested progressive compact conversations.

Full prompts/visible replies remain in ignored private JSONL, outside committed reports. The local repair packet includes those disposable evaluation traces for owner-mediated Coda review. No hidden reasoning or personal world memories were exported. The committed [summary](measurements/2026-11-30-coda-p2-evaluation-summary.json) contains only aggregate measurements. Reproduce it with `python tools/Summarize-P2Review.py <private-evaluation-directory> <output.json>`.

## Three reproducible repair contracts

1. **Spoken scaffolding:** the actual provider accepts an otherwise valid completion containing perceived-identity/affinity metadata. Add a bounded, inspectable speech-quality boundary and improve prompt separation; do not merely replace bad model outputs with canned dialogue or increase budgets. The fixture checks rejection of a concrete observed failure shape, not general semantic understanding.
2. **Answer plus follow-up:** after a delivered `My name is Wop. What do you enjoy?` response to `What is your name?`, the old question remains open. `MarkQuestionResponseAttempt` returns immediately if any part of the reply is a question. Preserve the new follow-up for the other creature while recording the attempted answer to the prior question, only after eligible delivery. This is an attempted-response heuristic, not proof that every answer is correct.
3. **Stale plan evidence:** two requests with one planning key but changed supplied evidence (`m0` replaced by `m1`) reuse a cached plan referring to absent `m0`. Invalidate, revalidate or discard stale references using appropriate context/evidence revisions. Do not force an extra planning call on every turn.

Also revisit redundant retrieval: one prompt repeats the same preference as latest speech, a self-report note and a greeting memory, plus a routine nearby observation. Remove unnecessary numeric relationship scaffolding from tiny-model speech context and restore essential physical/knowledge grounding. Preserve editable guidance, delivered-only knowledge, uncertainty, presentation, save/rollback and P3 lifecycle contracts. Do not weaken duplicate rejection to manufacture longer transcripts.

Return this coherent P2 repair before moving to P4. P4 setup/capacity lab, P5 finite-resource settlement and P6 final UI/release remain open.
