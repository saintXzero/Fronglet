# B1 independent runtime ownership / selection review

Reviewed integrated source `f2e7dfdfe133ac83c282204df4ff03cda55c7d8a`, tree `0a1fafca8a42d2756fa23e1a6890107ed09c45a9`. Native Linux x86_64, .NET SDK 11.0.101/runtime 11.0.1. No gameplay, configuration, or production source changes. The test only creates synthetic files and its own two loopback fixtures, and removes them on normal/exceptional exit.

Before the independent run the criteria were: no model/request or store mutation while resolving a missing binding; no POST after a changed context is observed; an otherwise valid second service may complete despite cancellation on the first; releases must neither stop a borrowed listener nor assert remote quiescence. Proof of genuine cancellation requires the synthetic service itself to see POST before cancellation is requested. Both service processes are independent of any owner setup (the two reviewer listeners run within the test process).

| Reproduced | Observed |
|---|---|
| `dotnet run -c Release --project tools/llama-backend/BackendChecks.csproj -- self-test` | 58 backend checks including the five-by-twenty synthetic process/listener lifecycle matrix; 50 setup checks separately. Actual synthetic process handles and HTTP, no GGUF inference. |
| `dotnet run -c Release --project tools/v004/review-b1/B1Checks.csproj` | 19/19 checks; two distinct borrowed local services, portable state preserved, wrong binding refused, unaffected sibling completed, two same-fleet concurrent releases agreed, uncertain remote work never claimed stopped, both borrowed listeners survived. No external API or system process management. |

The independent runner is built from its own synthetic service, not A1's fake response implementation. Its two checking projects were restored offline, built Release (zero warnings/errors), then run directly with the corresponding DLL. Cumulative assertion counts are **not additive** across suites. DLL SHA-256 stamps of the tested builds are recorded in `RECEIPT.json`.

A1 correctly retains and waits on the original owned child handle; no name or port lookup is used to terminate another process. A3's explicit mapping overrides compatibility without persisting a selection change. Its failure path does not try the other backend. The test did not simulate an OS hard crash during cleanup; a future process cannot prove that a previously borrowed inference stopped simply by restarting Fronglet. The native trace on this source only emitted the legacy remote-quiescence flag, omitting the new local-drain/owned-exit/uncertainty/reuse-blocked details: a **low-severity observability finding**, sent to the owner; enforcement and typed receipts already passed.

**NOT RUN by B1:** real Ground or Sun inference; GPU/model residency, long-duration real-model stability; real Windows process behavior, packaged-launch verification; independent owner data/art signoff. No claim of release acceptance.

**Integrated native first run.** After a clean Debug build and Godot 4.7.2 .NET resource import, `godot --headless --path . -- --direct-setup-ui-smoke` on a new isolated profile emitted both required markers. Opening the editor activated nothing; first real-mode invocation surfaced setup with no provider or lease; explicitly selecting Bionic did not change saved profiles. This is native Linux headless, not a packaged Windows test.

**Reciprocal B4 review.** B4 reran B1's independent executable in a fresh process: 19/19. B1 on B4's exact packaging source `cfdb593bf664b0da590015e80f9c5efb542ab489` reran `python -B tools/v004/review-b4/probe.py`: nine of ten independent criteria passed. Removing only mandatory `project.binary` was wrongly accepted by that revision's PCK verifier. Confirmed and referred to A4, with final retest to be recorded by the packaging reviewers. Original 14 A4 controls passed but did not cover this case. No Windows-native claim.
