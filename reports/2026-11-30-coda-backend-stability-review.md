# Sam review: backend stability

Date: 2026-11-30. Status: **accepted for the isolated prototype candidate after one integration correction**. The complete v0.03 release remains unfinished; playable master remains v0.02. P2 conversation quality, P4 setups/capacity lab, P5 settlement and P6 final UI/release remain open.

## Provenance and correction

Input: `Fronglet-Coda-v003-backend-stability.zip`, SHA256 `812a1fb667f1c8ad9ac5823b99c3023244025c095977361c1e451d2098ea1d48`. Reviewed the README, validation notes and both patches; no bundled executable was run. Applied with `git -c core.autocrlf=false am --keep-cr` above `0ea7a5b7c35b82c75aca2d502dabec25262cfd72` in the existing isolated worktree, on new branch `coda/v003-backend-stability`.

The imported tree **exactly matches** Coda's expected `9fdbd9943929972ded8b27dbca66cc6288f2a56c`. Imported commits retain Coda (AI) authorship:

- `85fb1d0b2ddb10ab8861369c005293da31a85e13`: bounded model-aware dispatch.
- `f5d6c14e80c354f52133b7c5f0001ba72c355bef`: bindings, persistent leases, shutdown and tests.

Sam's additional engine fixture found an exit recovery bug: when a noncooperative provider exceeded the ten-second shutdown drain, `_modelReady` remained true even though the scheduler had stopped accepting work. Return to world could therefore resume simulation with a closed scheduler. The readiness flag now clears before attempting the drain, after a successful mandatory checkpoint. A failed drain retains the scheduler/reservation, prevents resume and permits explicit retry. The error heading now says `Exit incomplete` instead of incorrectly classifying every shutdown failure as a save failure. The deliberately failing original probe log is retained; the repaired probe passes. A failed mandatory checkpoint still keeps the current usable world and scheduler intact.

No other runtime feature changes were needed for this integration. The opt-in backend review fixture, captures and documentation are Sam-authored.

## Executed checks

Windows, .NET 11, Godot 4.7.2 Mono. Worktree: `C:/Users/GPT-CODEX/Documents/Fronglet-coda-v003`. Engine: `C:/Users/GPT-CODEX/Documents/Fronglet/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe`.

| Check | Result |
| --- | --- |
| `dotnet build Fronglet.csproj` and final integration build | Passed; final build zero warnings/errors |
| `dotnet run --project tests/Fronglet.Tests.csproj` | **592 core checks passed**, repeated successfully after the shutdown guard correction |
| `dotnet run --no-build --project tests/Fronglet.Tests.csproj -- --coda-review` | **20/20 suites**, 476 individual assertions, zero failed suites; aggregate excludes Program-level checks |
| Godot `--headless --path . -- --smoke-test` | Passed actual mock decision scene |
| Godot `--headless --path . -- --hub-smoke` | Passed lazy hub |
| Godot `--headless --path . -- --exit-smoke` | Passed native-close checkpoint |
| Godot `--headless --path . -- --interaction-smoke` | Passed input, rendering, scoped audio, screams, UI, save/rollback and egg care |
| Godot `--headless --path . -- --interaction-smoke --coda-preview-smoke` | Passed actual paused preview button |
| Native Godot `--backend-review-smoke --exit-smoke` at 1440x900 and requested 1024x768 | Passed tool exclusion, genuine failed-checkpoint retention, five return/re-entry cycles and final native-close save; new settings controls captured and inspected. Actual smaller viewport 1024x640. |
| Headless Godot `--backend-review-smoke --backend-drain-review` | Initially reproduced failed-drain readiness bug; passes after Sam's guard correction, including blocked resume and subsequent explicit recovery |

The isolated worktree uses an external installed engine, so the regression script's component commands were run explicitly rather than relying on its recursive in-checkout engine discovery. Existing image-loading/export warnings remain. The intentional blocked-file save fixture also emits an expected save warning. Neither is a packaged-export result.

Fake-provider coverage includes saturated-model fairness, shared-instance limits, weighted meditation, queue versus active expiry, duplicate suppression, noncooperative cancellation and resource release. Fake model control covers durable intent/receipt, exact ownership verification, failed cleanup retry, changed evidence, concurrent sessions, stale/crashed ledgers and preservation of borrowed models. These do not prove server-side cancellation.

## Real-model evidence

Before testing, native inventory and CLI agreed on the pre-existing **qwen3.5-4b** instance, reported context **16,128**, backend parallel **4**. Its resource identity and full native configuration were recorded. No owner model was reloaded, reconfigured or unloaded.

1. `--backend-smoke <scratch-small-config>`: copied the owner's configured Qwen2.5-0.5B / Qwen3.5-0.8B profiles to a scratch directory, preserving Thinking off, 2,048 context, sampling and request settings. A disposable two-creature simulation ran for **60 wall seconds after startup**, receiving/accepting **27 decisions**, with **zero received error results**. Two new unique owned aliases were verified, then absent after cleanup. The existing 4B remained present. Median logical provider time 208.59 ms; p95 626.89 ms.
2. `--backend-smoke <scratch-borrowed-config>`: controlled scratch profiles assigned both species to the already-loaded 4B. No new model instance was created. Over **60 wall seconds after startup**, **14/14 received decisions were accepted**, zero received error results. Median logical provider time 5,044.47 ms; p95 9,747.52 ms. This is a different model workload, not a matched speed comparison.
3. Native Godot `--backend-review-smoke --backend-review-config=<scratch-small-config> --exit-smoke`: real startup/readiness, exclusive benchmark/calibration navigation, failed mandatory save retention, **five** save/return/re-enter cycles and a final normal native close passed. Each return reported no scheduler, pending cleanup or owned IDs; re-entry verified actual inference. Before/after native inventory matched **exact loaded IDs, underlying resource keys and full configuration**, leaving only the borrowed 4B and no `fronglet-owned-` aliases. Owned session ledgers ended empty.

Provider timings include logical decisions with potentially several sequential HTTP calls and validation; they are not GPU generation times. Probe result counts exclude shutdown results not consumed by that harness. These samples do not establish token savings, 20/40-creature capacity, native Thinking reliability, semantic quality, memory-leak absence or sustained ecosystem throughput. No new GPU concurrency claim is made.

The native real lifecycle run preceded Sam's guard correction; that correction changes only failed-drain readiness and error wording. The corrected failed-drain path and ordinary native close were subsequently exercised with mock providers. The final build and full core suite passed afterward.

## Remaining limits

- Ambiguous previous-session aliases are deliberately preserved. The inspected host does not expose stable instance-incarnation proof; a persistent receipt alone cannot authorize cross-session unload. This is a visible manual-review limitation, not a claim of automatic crash cleanup. Current-session evidence also cannot distinguish an external recreation of an identical alias/resource/config.
- A client cancellation is not confirmation that backend generation ended. Noncooperative tasks retain reservations; drain failure prevents model release/resume. Conservative cooldowns can visibly delay later work.
- Native inventory/CLI compatibility was exercised on the installed Bionic host. Other hosts/authentication/protocol variants remain unverified. A small inventory-check-to-dispatch race remains.
- No live forced crash/interrupted-load orphan test, delayed-host cleanup fault, 10-small-plus-10-2B stress, 16K/8K Thinking test, 30-minute memory soak or standalone capacity lab was run. Fake failure cases and short real lifecycle checks are separate evidence. The original owner's large-population timeout/memory report must not be declared universally fixed.
- Saved `ApiModelId` stays the owner's resource selection; runtime aliases are transient. Backend prediction slots and client concurrency now have independent explicit settings. Existing loaded settings remain observed rather than silently changed. Legacy v3 defaults and rollback pass the regression suite.

Next external Coda unit is Peter's **P2 conversation quality and token efficiency**, preserving the repaired delivery and backend contracts. The complete tracked source, this report, raw logs, selected configuration copies, exact inventory evidence and architecture brief accompany that handoff. No main merge, remote push, version bump or tag. Owner configuration and personal saves are unchanged.
