# Coda 2 — Answer-task framing experiment | 2026-12-17

**Status: source candidate only, default off. No live semantic or efficiency acceptance.**
Exact Sam baseline `c931ee09ebd18fad91894edde5f0ebc57ba1c34d`, tree
`7cab78b0da74c0fb9c478cae647ddcfaf61c2baa`, v0.03.6. No new production
registration, inference stage, repair, save field, guidance, model/profile setting,
backend, gameplay or visual change.

## Evidence → bounded hypothesis

The supplied source and sanitized Dec 16 evidence support a comprehension/framing
hypothesis, not a missing self-memory claim.

- The canonical builder filters duplicate turn-fact quotes from its system
  prompt and retains own history as an assistant record; typed retains one
  attributed fact in the compact system prompt and uses GUID-based packet
  history. Sam explicitly verified the actual self-preference prompts contained
  the actor's own mushroom expression AND the partner's fishing statement.
  `dialogue-targeted-sanitized.json` contains 44 selected response rows, including
  16 self/partner/mixed/direct-restatement rows across two species/arms; both
  mushroom and fishing presence booleans are true in all 16. These are presence
  checks, not a complete prompt/profile/contradiction audit.
- Ground self-preference probe: canonical replied about seafood; typed replied
  as if fishing were its own preference. The mixed-question probe also confused
  names/preferences; partner probe typed invented mountain hiking. Sun typed
  retained mushrooms on some self/mixed probes yet attributed a fishing
  experience as witnessed, introduced spores, or accepted an unsupported bridge
  premise. Free pair samples include assistant-style denials of feelings and
  sunflower/petal/leaf framing. These are selected qualitative observations,
  not a scoring rate. Prior statements are evidence of expression, not truth.
- Sam's actual counterbalanced run: 96 POSTs/96 replies, 36 completed initial
  pairs, 94 applied/delivered, 95 provider-validated, one InvalidSpeech; no
  retries/transport errors. Canonical 48 POSTs, 15,333 input / 1,601 output
  tokens, 10,778.9341 ms summed HTTP; typed 48 POSTs, 15,424 input / 1,772
  output, 10,945.95 ms summed HTTP. Reasoning reported zero in both; cached
  input absent. 16,934 vs 17,196 total reported tokens; free histories diverge,
  so this is not a general causal efficiency comparison. Pilot: 40 POSTs,
  39 applied/delivered; 6,110/630 vs 6,174/634 input/output. Counts from the
  supplied prior evidence, **not new measurements of the candidate**.
- Exact prior models Ground qwen2.5-0.5b-instruct / Sun qwen3.5-2b; 2,048
  context, 120 visible maximum, Thinking off, unchanged sampling and profiles.
  Private guidance/raw prompts, actual host seed effectiveness, owner save and
  weights are unavailable. Do not infer omitted guidance or silently load a
  different model. The two short 40-actor cycles in the adjacent supplied
  soak summary are headless application mechanics/device telemetry only,
  not an acceptance test of dialogue or of this candidate.

## Candidate semantics

`TaskCardSpeechForEvaluation` is an internal opt-in, not saved or UI-exposed.
All historical flags take precedence, absent packet falls back exactly as before,
and canonical (both flags false) and typed (only typed true) remain untouched.
An explicitly set card wins if both flags are set. No planner/dispatch/parser
changes. It uses typed labels/recipient ordering, actual delivered question
projection and existing answer-subject state. An addressed open question has
priority over latest contextual speech; a response attempt is not correctness
and does not automatically reopen the question. No question available is not
permission to revive stale string data.

The compact system prompt remains the existing typed prompt (owner guidance,
optional evidence, needs, relationship, action/observation/plan context). In
place of assistant/user history records the candidate uses a single final
user card: bounded whole quoted background records (max 512 UTF-8 bytes),
a relevant prior expression immediately before the question when available,
and a short answer-subject/epistemic goal. A selected quote may deliberately
appear twice (system + focus salience), capped at 180 chars. This is a tradeoff,
not a token-saving claim. In-window newer same-kind expressions can be
prioritized using actual ordinals; no semantic paraphrase or stored fact
insertion. Without an order comparison don't replace an archive quote. The
existing note-kind/subject heuristics are imperfect: a same-kind expression
may concern another topic and some complex questions remain ambiguous. The
card allows changed preferences, natural new feelings/wishes, uncertainty,
relevant direct restatements and offered voluntary closure. No fixed answer.
It distinguishes peer/self speech as claims, reminds about supplied actual
observations and completed actions (kept in original context), and explicitly
does not treat plans/reflections as accomplishments.

Only existing labels `Focus:`, `Known evidence:`, `Heard from:` are used
for the new scaffold, covered by the existing concrete-artifact validator.
It cannot detect all instruction paraphrases or hallucinations. Body/naming/
echo validation remains unchanged (including its limitations with ambiguous
names or legitimate repetition). Recipient authorization and actual delivery
stay in the existing parser/simulation. The original owner cap and context
estimator are authoritative; optional history is bounded, mandatory current
question/quote may cost more than typed. Context-limited allowance and
predispatch failures must be reported, not bypassed.

## Matched evaluation

See tools/typed-dialogue-eval/README.md for exact commands. `--live` remains
the original canonical/typed comparison. New `--live-task-card canonical`
and `--live-task-card typed` modes leave both controls intact, log exact matching
first context hashes, requested seed, runtime binding and snapshot. They add
one explicit preference-change fixture and rotate the late joiner across
species in odd reps. Both arms restore the same actual frozen snapshot;
normal queue/application/delivery remain responsible. Free pair/group runs
are separate trajectories from the same start, never per-turn matched.
Setup exclusions (including limits), unmatched packet/context/binding,
unknown budgets/usage/latency, closure, rejected/discarded responses and
censored delivery stay visible. Full accounting includes all observed attempts,
not just accepted answers. No automatic judge or promotion. Raw logs remain
private.

## Local validation

Executed: exact sparse bootstrap, input manifest/CRC (626 entries), 341 supplied
Git blobs and 2,325 intentionally omitted report/history blobs; offline
Python 3.12.16 accounting suite **14/14 passed** (9 original + 5 new synthetic
tests); `git diff --check`. `dotnet build tools/typed-dialogue-eval/TypedDialogueEval.csproj -c Release`
attempted: exit 127, dotnet absent. Installed Godot 4.8 standard executable
reports its version only; no .NET game run or native checks. C# source fixture,
loopback, actual virtual delivery, control byte equality, budget/Thinking and
shared core tests are authored but **unexecuted here**. No live model calls
were made; no real new latency/tokens/quality/capacity measurements, no owner
configuration access. Sam must compile/run the standalone and full regressions,
then compare both controls against the candidate with the exact current private
setup. Keep default-off if semantic failures or total-cost regressions remain.
