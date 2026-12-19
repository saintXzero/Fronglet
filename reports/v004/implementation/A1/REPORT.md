# A1: direct native process lifecycle

**Result: synthetic lifecycle checks PASS. Windows, actual GGUF inference, a native GUI close, GPU and a 30-minute real-model soak were NOT RUN by A1.** This is not a release or native-capacity certification.

Exact input: `8e5d3a0181dc700a4d41854fe554d1b38ebd53d9`. Tested A1 source head `6f585ab2005599fc943b193366d0d9c3049e8c4b`, tree `97d4d9b89326d6025f9405fd3376ba8d8d00911f`. Code commits `0fbdfc4` (reservations and positive release evidence) and `d44d486` (bounded envelope classification); `6f585ab` added actual regressions, repeatable scenarios, and docs. No package binary or version change here.

## What changed

- Refuse a second in-process binding while the original is live, checking files, or awaiting retry of a failed drain. Coordinate that port hold with the preexisting host workload lock; this is not a claim about unrelated programs on the machine. Only the exact original retained `Process` is waited/killed. Do not follow a port to a new process or terminate descendants.
- Cancel at final readiness no longer exposes a live fleet. Release seals admission before waiting for its serializer; asynchronous cancellation callbacks and outstanding request leases must drain. Add explicit local-drained/owned-exited/prior-uncertainty/borrowed-hold flags while preserving the original outcome names. A failed drain remains visible with the exact handle and reservation intact.
- A borrowed completion that might still be running is not equivalent to a stopped server. Refuse immediate borrowed reopen on its port inside this Fronglet process, even on a new fleet. Verify/drain the external server or explicitly restart it before starting Fronglet again; a new application process cannot attest a prior daemon's identity.
- Preserve safe context, KV and unsupported-Thinking classifications without emitting private upstream details. Invalid/oversize responses do not lead to an extra generation; abandoning an unread oversized reply quarantines the binding. Use a typed (and backward-compatible) binding-unavailable exception for A2's per-instance cooldown.

## Self-review and receipts

Reviewed Open / final-ready cancellation, send / seal / callback / release ordering, repeated release, rejected competitor cleanup, uncertainty after dispatch, and mode-specific evidence gates. Kept the gate source compatible, retained every previous contract/setup assertion, and made `CancelAsync` mark the token while avoiding running HTTP callbacks under a lock. No write to settings, saves, models, world or engine.

Linux x64 with .NET SDK 11.0.101. Clean single-process Release build: zero warnings and errors. Test start/end below include building and running the local suites, not external agent wall time. DLL hashes identify this particular test build (not a Windows export).

| Evidence | Actual result |
|---|---|
| A1 suite window | 2026-12-19 03:53:45–03:54:14 UTC |
| Fronglet.Core.dll | `043079da095829905997e95c2b70ca6db3caf375550b1754f220fd26b5e5bfea` |
| BackendChecks.dll | `7b91d56c78ea6d185ea7605d69870f2025f1407d1fad87cb98b21ef38cb4aca9` |
| Direct contract assertions | `FRONGLET_LLAMA_BACKEND_CONTRACT_OK checks=58` |
| Separate setup assertions, on the pre-A3 interface | `FRONGLET_DIRECT_SETUP_OK checks=30`; do not combine this count with later runs |
| 100 synthetic adapter lifecycle attempts (inside 58 assertions) | 20 owned releases + 20 borrowed detaches + 20 owned cancellations after verification + 20 borrowed cancellations after verification + 20 missing-second-file rollbacks after first child verified |
| Negative controls | Exact already-exited child handle released across foreign port reuse; foreign accepts a new connection. Delayed local request blocks release, status becomes cleanup-pending, competing hold refused, retry succeeds. Borrowed dispatch uncertainty persists after local release; listener remains alive. Replacing pinned GGUF bytes fails and restoring exact bytes works. Three malformed envelope forms, oversize unread reply, wrong alias, context/KV/Thinking and generic error redaction have distinct checks. |

Repeat with `dotnet build tools/llama-backend/BackendChecks.csproj -c Release` followed by `dotnet tools/llama-backend/bin/Release/net11.0/BackendChecks.dll self-test`. Isolation: the harness creates unique temporary files/loopback listeners and its own test apphosts. No real weights, user worlds, prompt traces or user tokens.

## Reciprocal A2 review

A2 flagged malformed JSON/non-object envelopes escaping the direct gateway as untyped failures. A1 repaired these, then tested malformed JSON, array, wrong model type and oversize; A2 verified independently with a separate borrowed listener. Healthy readiness alone was never counted as a model response.

A1 reviewed A2 code in `LocalInferenceProvider`, `CognitionScheduler`, `ModelAdmissionGate` and direct transport; tested A2 on a separate assembly over the exact A1 gateway production changes. At A2 `2d65ff8`, an independent fake HTTP 200 response carrying a nonstandard synthetic finish label induced `InvalidResponse`, 1 attempt, 0 retries, and echoed the synthetic marker into `LastFailure`. A2 normalized unrecognized finish labels at `46b378f`. On the same public provider probe, the rejected category and attempt count were unchanged but the marker no longer appeared. A2's first 34 independent regression checks passed; the follow-up 35 passed. Provider attempt counters include locally refused gateway sends; real transport dispatch attempts come from the binding receipts and do **not** prove remote acceptance or GPU concurrency.

At A2 `65b3211cc4ac3c490733fe97047083cff43d0619`, independently rebuilt and reran the expanded provider/scheduler suite (37/37), plus the separate synthetic borrowed loopback suite (8/8). The impossible two-permit request is rejected without charging a single permit. The loopback suite confirms two accepted **synthetic** decisions through a verified shared binding, and that malformed completions were not retried. Commands: build `tools/v004/a2/A2Checks.csproj` in Release, run its `Fronglet.Tests.dll` with no arguments, then separately with `--direct-loopback`. No Windows device, GPU or model inference evidence was available.
