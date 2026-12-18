# Typed dialogue and answer-task framing acceptance (private, opt-in)

This isolated `net11.0` tool reuses the real core, production scheduler, LocalInferenceProvider, conversation delivery and existing model lease/workload lock. It does not open a world library, change settings, request extra semantic judging, or activate the candidate in the game. For the historical `--live` comparator, the control is the **current canonical** builder: every historical prompt flag stays false. The typed arm sets only `TypedSpeechForEvaluation`. The owner's optional planning policy, editable guidance, Thinking, sampling, request budgets, response mode, exact model IDs and limits are unchanged. Existing production retry rules remain in force.

The new **task-card** arm sets only `TaskCardSpeechForEvaluation`, with typed identity projection underneath. It replaces the chat-history/current-turn message presentation, retaining the existing compact system prompt and owner guidance. A selected prior expression is intentionally repeated just before the question when available. It is an experiment in salience/answer-subject framing, not a memory truth layer, semantic filter or claim of improved quality. Both older controls continue to run unchanged with their original flags. No new inference stage, repair, sampling setting or response contract.

## Commands from repository root (PowerShell)

```powershell
dotnet build tools/typed-dialogue-eval/TypedDialogueEval.csproj -c Release
dotnet run --project tools/typed-dialogue-eval/TypedDialogueEval.csproj -c Release -- --self-test
python -B tools/typed-dialogue-eval/test_summarize.py
dotnet run --project tests/Fronglet.Tests.csproj -- --typed-speech-checks
```

The standalone self-test also links `TaskCardSpeechChecks` (new pure packet, loopback and actual virtual-delivery checks; not a model-quality test). It links the existing `TypedSpeechRoutingChecks` (historically 52 passed) and its existing helper dependencies without shared test registration. It also checks setup bounds, paired snapshots, fixture evidence, context budget, one-owner admission and cancellation/drain. The isolated test project uses the existing `Fronglet.Tests` friend assembly name and is excluded from the game's Compile inputs. The shared test CLI flag can be checked in `tests/Program.cs` on this baseline; the standalone self-test is the authoritative new entrypoint.

After closing/draining any running Fronglet session, explicitly export the **current private named setup** via the existing Named Setup export. Do not use the historical Dec 5 export as a proxy for current owner settings. Make sure the configured endpoints are trusted and that enough headroom is available. The tool does not unload borrowed instances or change model loads to force fit. Use a new private JSONL outside the repository or under ignored `work/`:

```powershell
$setup = 'C:\private\current-named-setup.json'
$raw = 'C:\private\typed-dialogue-2026-12-15-a.jsonl'
dotnet run --project tools/typed-dialogue-eval/TypedDialogueEval.csproj -c Release -- --live $setup $raw 2 8 45 41
python -B tools/typed-dialogue-eval/summarize.py $raw --out 'C:\private\typed-dialogue-2026-12-15-a-review'
```

For the new experiment, run **both** comparisons in separate new private output files, using the same unchanged setup, repeats, turn cap and seed base:

```powershell
$setup = 'C:\private\current-named-setup.json'
dotnet run --project tools/typed-dialogue-eval/TypedDialogueEval.csproj -c Release -- --live-task-card canonical $setup 'C:\private\card-v-canonical.jsonl' 2 8 45 41
python -B tools/typed-dialogue-eval/summarize.py 'C:\private\card-v-canonical.jsonl' --out 'C:\private\card-v-canonical-review'
dotnet run --project tools/typed-dialogue-eval/TypedDialogueEval.csproj -c Release -- --live-task-card typed $setup 'C:\private\card-v-typed.jsonl' 2 8 45 41
python -B tools/typed-dialogue-eval/summarize.py 'C:\private\card-v-typed.jsonl' --out 'C:\private\card-v-typed-review'
```

These comparisons each use **17 frozen probes + two free trajectories** per replicate (one added explicit preference-change probe; late-joiner rotates species in the new comparison). At 2 replicates / 8 free turns: up to 132 ordinary speech decisions per comparison, 38 initial pairs; actual HTTP attempts can differ through ordinary planning/repair or early closure. Frozen responder rotates Ground/Sun; arm order reverses in rep 1. Free initial speakers and subsequent species are observed, not forced. Two separate comparisons are matched **within each pair only**, not across separately reconstructed worlds or later free trajectories. The old `--live` comparator still uses 16 frozen + two free cases with legacy fixture details; do not pool historical and new traces. The report refuses mismatched labels, first context hashes, source snapshot/seed observations, missing packets for this experiment, missing arms or binding changes. The seed request is not host-verified.

Args: replicates 1–4, free turns 2–12, whole live-run minutes 1–90, requested model seed base. The historical `--live` example attempts 32 frozen pairs (one request decision per arm) and four free pairs (up to eight decision turns per arm). Use `1 2 10 41` for a small smoke; it may end before all cases if the wall cap is reached. For true counterbalance of each case run at least two replicates. Each rep rotates the frozen responder across both species in task-card comparisons; the historical `--live` late-join probe stays Ground. World seed is 4317 for stable terrain; actor/message GUIDs are captured, not synthesized from that seed. Model seed is requested using the existing evaluation field, **effective host support is unknown**. Report seeds and run order, not a determinism guarantee. Maximum logical decisions = `2*replicates*(frozen_cases + 2*freeTurns)`, at most 320 for historical `--live` or 328 for task-card; actual POST counts may be higher due to existing optional planning and bounded retries. The wall cap covers loading and trial work; bounded drain/cleanup can extend wall time. Ctrl+C cancels the trial and drains before owned-model cleanup. If drain cannot be proven, retain instances for Sam's recovery. The existing managed lease inventory API verifies instance IDs; other endpoints' server-side identity remains unverified.

## Protocol and interpretation

- Frozen probes are built once using actual scripted speech acceptance and delivery; only during fixture setup may the next actor be selected. Each arm restores the exact same `WorldSave` with stable actor/session/message IDs. The queue callback captures the *actual* admitted context and hashes it with RequestId cleared. Both arms are logged; a mismatch in first context or binding, missing arm, fixture failure or truncated presentation disqualifies the pair rather than concealing a bad match. The script does not use a model to generate fixture history. Some intentionally synthetic prior observation/report/reflection records are identified in the fixture code; they are known fixture ground truth, not generated new claims. The actual late-join probe puts the third actor outside hearing distance and checks both delivery audience and social archive before joining.
- Free pair/group runs start from a common snapshot, then the natural turn owner is chosen by ordinary delivery/queue policy. No forced answer or speaker after setup. Subsequent histories diverge: report them as separate behavioural trajectories, not frozen prompt comparisons. A genuine voluntary departure or session closure is an outcome (accepted action, not an accepted spoken reply or delivered line). The evaluator stops on membership change rather than admitting unrelated post-conversation reflection/routine requests. No post-session summaries requested; optional production planning within turns remains measured.
- Only one turn owner may be queued; the world is paused while waiting for inference (as in the existing virtual playback harness). Virtual delivery uses real engine presentation time and actual hearing audiences, not native audio/GPU. A scripted initial fixture is not spontaneous conversation initiation evidence. Need/relationship context is the actual disposable fixture, not owner save data.
- Counters include all dispatch attempts, including planner, failed responses, repairs and discards. Discovery GETs are separate. Reported reasoning and cached input are subsets, never added to input+output. Missing telemetry stays null and known subtotals are marked. No exact token ratio if trace, disposition, input/output coverage or denominator is inadequate; censored delivery prevents delivered-cost ratios. Latency p50/p95 are nearest-rank and counts are explicit; HTTP latency is not GPU time. Aggregate matched costs are sums across both successful and unsuccessful turns, not average ratios. No inference-dollar conversion is implied. Schema 2 adds per-arm initial context/species and missing-packet/allowance coverage, explicit match exclusion reasons and unstarted-pair counts. It reports POST count, input/output/reasoning/cache coverage, observed HTTP and dispatched-attempt latency sums, and totals per accepted speech/delivered reply (including failed/repair/planner/discard costs). Ratios are null if coverage is incomplete, the denominator is zero or delivery is censored. Duration subtotals are observed only; dispatch time is not GPU compute or elapsed whole-run time. Context-budget predispatch failures and limited allowances remain outcomes, not hidden omissions.

## Raw-private schema

JSONL is write-new, incremental and private. It contains exact exported setup including editable prompts; do **not** commit, upload or send it publicly. Keep raw and derived reports under private paths. `configuration`: schema 2 comparison labels, expected pair counts, full setup/fingerprint, seed/run limits, initial managed inventory. `fixture`: pair key, frozen/free, requested seed, order, known rubric, exact disposable snapshot/hash. `arm_start`: binding identity, context/slot observations and match flag. `turn_context`: actual request/actor/session IDs, complete DecisionContext including packet, known delivered ledger, observation journal, perceptions and prior reflection. `turn_result`: application status, decision/error/detail/timing and created message ID. `delivery_result`: final line and actual audience, delivery marker or null; no claim of audio playback. `http_attempt`: existing PromptAttempt, exact exposed prompt text/schema/budget, request ID, stage, attempt number, dispatch marker, finish reason, reported input/output/reasoning/cache counters, elapsed times, validated visible JSON or bounded rejected visible speech JSON, outcome. This is the provider's exposed trace, not a packet capture of raw HTTP envelopes, hidden reasoning, exact backend seed support or raw server error bodies. `discarded_result`: drained result not applied. `arm_end`: trace completeness, final bindings, provider counts, disposition totals, transcript and diagnostics; `pair_end` match status. `pair_skipped`, `arm_skipped`, `run_error`, `cleanup`, `inventory_after`, `run_end` preserve explicit failures and cancellation. An abrupt process exit can omit end rows; offline report treats missing evidence as incomplete.

`summarize.py` writes `report.json` (per-arm, per-pair and separate frozen/free paired aggregates; explicit exclusions and missing telemetry) and spreadsheet-safe `review.csv` (one row per applied/rejected response with request, actor, recipient, message, question, known evidence and audience identifiers). Raw JSONL is authoritative. Python tests use synthetic numbers only, never model transcripts.

## Human evidence rubric (no extra judge call)

Review every frozen response and the free trajectories. Compare exact prompt/response, actor's knowledge and message/request IDs. Use 0=wrong/unsupported, 1=partial/ambiguous, 2=clear/correct; use NA when no relevant opportunity. Distinguish an ordinary speech rejection from a semantically poor but accepted reply, and legitimate closure from failure. Score the following dimensions separately: attribution (self/other, exact GUID), question handling (answer still-open question; answered question not repeated; appropriate direct restatement), evidence (new wishes/preferences allowed, claimed past actions need evidence; hearsay and reflection stay uncertain), progression (new meaningful detail, relevant follow-up or closure; semantic mirror without progress is poor), naturalness (specific, coherent, not generic/instruction echo), and audience (correct intended recipient and actual delivery). Record the specific evidence IDs and explanation. The scenario rubric in each row identifies the target. An exact lexical match is a **signal only**, not a semantic repetition score. The existing quality validator may reject a legitimate direct answer, and this runner does not change it.

Do not promote based on shorter prompts, mechanical identity correctness, one seed, or only accepted replies. Review matched coverage, failure rates, delivered response quality, actual total tokens/latency, closure reasons and free trajectory progression. Keep both evaluation candidates default-off until Sam and owner accept matched semantic and cost evidence. No automatic promotion threshold is imposed by this tool.

## Frozen-source grounded candidate (opt-in only)

`--live-grounded <canonical|typed|task-card>` compares the new sibling with exactly one unchanged control; never combine independently scheduled runs. The ordinary owner gameplay builder still uses canonical. IDs, model and user guidance, nullable usage, request budget, legitimate early closure and original retry bounds remain in force. No new speech-validation rejection or judge request is introduced. Use a new private directory with access restricted to the tester; raw logs include setup, profiles, ledgers and prompts. Do not send them to the project repository or include them in a return ZIP.

```powershell
dotnet build tools/typed-dialogue-eval/TypedDialogueEval.csproj -c Release
dotnet run --no-build -c Release --project tools/typed-dialogue-eval -- --self-test
python -B tools/typed-dialogue-eval/loopback_grounded.py tools/typed-dialogue-eval/bin/Release/net11.0/Fronglet.Tests.dll
# On Sam's machine only, when the owner authorizes use of the current models and other sessions are drained:
dotnet run --no-build -c Release --project tools/typed-dialogue-eval -- --live-grounded typed C:\private\current-setup.json C:\private\grounded-v-typed.jsonl 2 12 60 41
python -B tools/typed-dialogue-eval/summarize.py C:\private\grounded-v-typed.jsonl --out C:\private\grounded-accounting
python -B tools/typed-dialogue-eval/blind_grounded.py prepare C:\private\grounded-v-typed.jsonl C:\private\grounded-review --shuffle-seed 913
# Give a reviewer blind-items.json and ratings.csv, NOT private-key.json. Then:
python -B tools/typed-dialogue-eval/blind_grounded.py score C:\private\grounded-review\private-key.json C:\private\grounded-review\ratings.csv C:\private\grounded-scores.json
```

Per replicate: **21 frozen cases + 2 free trajectories**, including self/partner, polite self, nearer hobby, swapped foods, third-party unknown, explicit change and missing/heard cases. Two replicates, free cap 12 = at most **180 ordinary decisions for one comparison** (up to 16 allowed only in this mode); repairs and existing planning can add POSTs. Free trials stop at natural closure and are compared as whole episodes; a third party's absence is not evidence that they know the exchange. Historical `--live` and `--live-task-card` retain their former case lists, caps and provider flags.

A human blind rating is 1=yes, 0=no or blank=uncertain/unreviewed. Frozen: correct owner (or no unwarranted attribution), responds to the actual question/turn, supported by personally accessible evidence, and no fabricated experiences. Newly expressed preferences/feelings can legitimately change. Grade semantic literal sameness in context: restating a requested fact is not a failure, an unsolicited paraphrase loop is. Free: evaluate genuine uptake/progression and absence of semantic loops across the episode; for an actual exit, rate whether it was natural, otherwise leave natural-exit blank. Write the evidence/message IDs and short justification in notes. Missing ratings, trace data and zero useful answers do not turn into numeric successes. Ideally run two blinded reviewers with different shuffles and review disagreement (scores are not ground truth). Only compare matched starts/bindings, separate model species and case families using the private per-run output.

See `reports/next/02-dialogue/HANDOVER.md` for promotion gates, where the candidate is deliberately conservative, and how the supplied measured v0.03.7 task-card result differs from the new *untested-on-live-models* design.

## Gameplay-next witness comparison (off unless explicitly selected)
Run in the integrated candidate: `--live-witness <canonical|typed|task-card|grounded>`. Both arms capture the **same actor-local** sparse journal window after joining; only the witness arm renders it. A missing capture is a wiring error, not empty memory; the runner and accounting reject scoring it. The standalone `--self-test` works without the one-line world capture integration.

For one **mechanical** dry run using the real scheduler/provider/HTTP path and a synthetic loopback server:

```powershell
dotnet build tools/typed-dialogue-eval/TypedDialogueEval.csproj -c Release
dotnet tools/typed-dialogue-eval/bin/Release/net11.0/Fronglet.Tests.dll --self-test
python -B -m unittest discover -s tools/typed-dialogue-eval -p 'test_*.py'
python -B tools/typed-dialogue-eval/loopback_grounded.py tools/typed-dialogue-eval/bin/Release/net11.0/Fronglet.Tests.dll --candidate witness --control canonical --repeats 2
```

For **real** inference use each exact authorized owner profile export without changing caps, guidance or Thinking. Have Sam verify that the two expected local models are active. Run on a quiet host, one comparison at a time; each output filename must be new:

```powershell
$dll = 'tools/typed-dialogue-eval/bin/Release/net11.0/Fronglet.Tests.dll'
foreach ($arm in @('canonical','typed','task-card','grounded')) {
  $trace = "C:\private\witness-$arm.jsonl"
  dotnet $dll --live-witness $arm 'C:\private\current-setup.json' $trace 2 4 60 41
  if ($LASTEXITCODE) { throw 'Incomplete trial. Keep the receipt and check cleanup.' }
  python -B tools/typed-dialogue-eval/summarize.py $trace --out "C:\private\summary-$arm"
  python -B tools/typed-dialogue-eval/audit_witness.py $trace "C:\private\wire-$arm.json"
  python -B tools/typed-dialogue-eval/blind_grounded.py prepare $trace "C:\private\blind-$arm" --shuffle-seed 913
}
```

Keep raw traces, exports and blind keys private. Rate frozen items and full free episodes before opening each key; use `blind_grounded.py score` as above. Summarize all attempts, not just deliveries. The wire audit is a marker check, not a linguistic grader or a substitute for actually reading the blinded answers. Seed support and unreported cache/reasoning usage are unknown. See `reports/gameplay-next/02-dialogue/HANDOVER.md` for predeclared promotion gates, scope and omissions.
