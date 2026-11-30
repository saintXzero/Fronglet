# Proposed direct llama.cpp backend

2026-11-30, Sam / Codex, responding to the owner's architecture question.
The owner assigned this migration to v0.04 after the v0.03 release. This is the
design proposal, not an implemented migration or a v0.03 default-setting change.
Existing saves and Bionic management remain unchanged.

## Recommendation

Aim for a Fronglet-managed, pinned `llama-server` as the default local runtime,
subject to matched acceptance tests; retain Bionic and external compatible APIs
as explicit choices. One worker per loaded model resource, shared by independent
Frong contexts and the existing weighted inference permits. Do not start a model
process for every creature or silently substitute a saved model/backend.

The current native inventory already identifies the borrowed Qwen3.5-4B engine
as llama.cpp. Direct management changes the surrounding lifecycle, version and
configuration control; it does not automatically remove model reasoning loops,
bad JSON/speech, context overflow, excessive concurrency or weak social reasoning.
Stability and performance improvements require measurements.

## Sources checked

- [Official MIT licence](https://github.com/ggml-org/llama.cpp/blob/master/LICENSE):
  permits software use, modification, redistribution and commercial distribution
  while retaining its required notice. Model weights/derivatives and packaged GPU
  dependencies retain separate licensing obligations; the engine licence does not
  relicense them. No claim about Bionic's own licence was established in this review.
- [Official server documentation](https://github.com/ggml-org/llama.cpp/blob/master/tools/server/README.md):
  compatible HTTP routes, schema-constrained output, parallel decoding/continuous
  batching, monitoring and configurable runtime/cache limits are available. APIs
  and options must be checked against the exact pinned build, not assumed from
  moving master documentation. No runtime was downloaded or tested for comparison.

## Proposed implementation boundaries

- Separate model transport from model ownership/process control. Preserve the
  existing Bionic adapter; add a direct managed adapter rather than replacing
  saved endpoints behind the player's back. Old profiles keep their current host;
  switching a world is explicit and uses its normal snapshot/rollback path.
- Record exact binary build/hash, GGUF hash, chat template, effective context and
  slots, requested Thinking/allowances and observed GPU placement. Use compatible
  Qwen templates and validate visible structured responses as today.
- Supervise only Fronglet-created workers with exact identity and a Windows job
  boundary. Drain before normal shutdown; isolate ports, retain startup logs and
  loading/readiness evidence, and handle game crashes without name-based process
  killing. Never kill or unload a player's borrowed Bionic/model process.
- Set explicit cache/checkpoint and context/concurrency memory budgets. Account
  for shared weights, native slots and per-request context separately from Frong
  population and client permits. More VRAM headroom is not proof of safe queueing.
- Keep P3's queue/active deadlines, bounded recovery and cancellation safeguards;
  P4 preflight/capacity tests remain the acceptance gate. Client cancellation alone
  does not prove a server stopped predicting. Preserve unknown telemetry as unknown.
- Keep memories, dialogue, appraisal and persistent individual knowledge in the
  game. Server prompt caches are a replaceable performance aid, not save authority.

## Comparison before making it the default

Start with the exact existing tiny GGUF files and a small disposable cohort. Match
prompt/template, Thinking, allowances, effective contexts/slots and warm/cold state;
record any unavoidable build differences. Compare readiness, model and engine
acceptance, categorized timeouts/truncation/context failures, token coverage,
queue/reaction latency and game/owned-worker memory. Do not silently tune one
candidate to make it look better.

Exercise canceled and partial startup, active/queued cancellation, repeated world
entry/return, rollback/profile changes, native close and forced game termination.
Confirm no owned orphan and exact preservation of borrowed instances. Test larger
mixed loads and a long soak only after small acceptance passes. Keep device-wide
GPU telemetry distinct from per-process evidence and simultaneous predictions.

A reliable managed lifecycle and more reproducible packaging are plausible design
benefits. Fewer errors, lower memory, faster responses and improved dialogue remain
unproven until these comparisons run. P2 quality and longer P5 live completion are
separate work regardless of host choice.
