# P2 conversation quality — implementation candidate

Sam's 2026-11-30 runtime review found that existing regressions pass and matched prompt token counts fall, but additional contracts and live conversation quality still require repair. See [the review](../reports/2026-11-30-coda-p2-review.md). The original Coda environment limitations below are historical delivery notes, not Sam's subsequent runtime results. This candidate is not accepted or released.

## Contracts

Acceptance records the speaker's own output. Only completed eligible audible or virtual delivery updates a listener's attributed acquaintance notes and unresolved question. Interruption, late joining and missed range do not confer hearing. Optional acquaintance data is additive to v3: old saves start with empty acquaintance notes, and retain existing speech archives. Capture/restore copy the bounded notes; source IDs and validation prevent unsupported or malformed state. No transient audio/HTTP handles or aliases are persisted. Identity known from perception is not a learned preference or shared experience. Statements about feelings are self-reports, not numeric-state authority.

Ordinary action and speech use task-specific builders, while periodic self-review retains its separate established prompt and two-permit path. Compact speech prioritizes the latest addressed heard question, intention, partner relationship, selected evidence and relevant emotional cause. It preserves editable guidance and the existing parser/recipient contract. Planning is restricted to salient transitions and bounded cached results. No owner thinking or model choice is changed. Estimated context fit removes optional evidence before reducing context; the existing budget policy still determines the effective cap. Exact provider-reported usage is distinct from estimates; absent per-attempt usage is null. Aggregate counters must be interpreted alongside per-attempt coverage.

Continuation uses unresolved questions, delivered personal information, reciprocal engagement, fatigue and urgent needs rather than the old three-output leave option. It is not a minimum-turn requirement. Existing presentation, transcript bounds, hard watchdog, fair responder selection and P3 admission/ownership contracts remain in place. Retrieval uses bounded lexical/partner/topic relevance and diversity penalties, not embeddings or a claim of semantic understanding.

## Live evaluation

Use `--p2-eval <configdir> <private-output.jsonl> <off|important|social>` with the tests project. `--p2-eval-isolated` explicitly requests isolated managed instances; use only with sufficient resources and approval. Use copied configurations, preserving exact model, context, reasoning, sampling, concurrency and guidance for paired runs. The harness selects planning policy for the disposable world only. The tiny pair and 0.6B/2B pair must be evaluated separately. A configuration that cannot load or validate must fail rather than substitute a model. Keep JSONL private: it contains actual outgoing prompts and validated visible outputs. No raw hidden reasoning is recorded.

Five matched contexts compare legacy and compact builders with identical P2 snapshots, alternating order. This isolates prompt-builder changes but is not a replay of the historical world/scheduler. Two free sessions sample subsequent dialogue separately (up to 16 turns each); virtual presentation advances between decisions, not during real inference, so this is not capacity calibration. Repeat runs at least three times per configuration/policy where feasible; report sample counts, exact-usage coverage, prompt and output totals by matched case, latency, failures, retries/planning overhead and accepted outcomes. Do not equate shorter text with measured token savings. Do not infer semantic superiority from valid JSON or scripted tests.

For blind human comparison, rate each applicable criterion 0 (absent/contradicted), 1 (partial), 2 (clear). Mark N/A when not applicable; retain anonymized examples and disagreement rather than imposing a pass score:

| Criterion | Inspectable evidence |
|---|---|
| Answers question | Directly addresses latest heard question before changing topic |
| Grounded partner specificity | Relevant fact or observation attributable to known evidence |
| Meaningful follow-up | Responds to newly expressed feeling/preference, reason or desired help |
| No invented shared past | No unsupported claim of prior experiences, relationships or causes |
| Topic progression | New information or relevant follow-up; separately count repeated topic/identical sentences |
| Natural ending | Justified need, farewell, fatigue or conclusion; backend failure distinguished |
| Progressive exchange | Introduction and familiarity evolve over successive delivered turns |

Compare planning off against important/social using matched configs; include all extra HTTP attempts and reasoning usage. Unknown metrics remain unknown. No real-model or native result has been produced in Coda's environment.
