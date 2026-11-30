# Sam runtime review: P2 repair

Date: 2026-11-30. **All ten repair contracts are verified. General dialogue quality remains open.** This isolated v0.03 candidate is not a released update. P4 setup/preflight/capacity testing can proceed independently, carrying the remaining P2 quality limitations forward explicitly.

## Provenance

Input: `Fronglet-Coda-v003-P2-repair.zip`, SHA256 `e5d69a2a15e1999d21bf71fc1745d82e75fdf00dc6c04acdf683b4f250753f8d`. Reviewed patch/README; no bundled applicator executed. Imported with `git -c core.autocrlf=false am --keep-cr` above `f8ccd18deefaf3b2170d73340846de617e9a38ab`, on `coda/v003-p2-repair`.

Coda (AI) commit `c16539c61bb3ebee3e1d336bb0764a58e578510d` exactly reproduces expected tree `0734ca63908536a1930f42011d70e16039e4c6c5`. Sam added future evaluation error-detail logging, the controlled 4B cohort to the offline summarizer, separate capture paths and review evidence. No additional P2 production repair was needed for the tested contracts.

## Executed validation

Environment: Windows/.NET 11/Godot 4.7.2 Mono. Worktree: `C:/Users/GPT-CODEX/Documents/Fronglet-coda-v003`. Engine: `C:/Users/GPT-CODEX/Documents/Fronglet/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe`.

- Main and final main/test builds: zero warnings/errors.
- Ordinary suite: **647 core checks passed**, including all ten repair assertions.
- `--p2-review`: **10/10 passed**, preserving the original three acceptance checks.
- `--coda-review`: **22/22 suites**, 531 assertions, zero failures; excludes Program-level checks.
- Actual engine `--smoke-test`, `--hub-smoke`, `--exit-smoke`, `--interaction-smoke`, scoped paused preview and `--backend-review-smoke --backend-drain-review`: passed input/render/audio/UI/save/rollback, lazy listing, mandatory-save failure, failed-drain recovery and five mock return/re-entry cycles.
- Native `--capture-conversation-repair --p2-repair-review` at 1440x900 and requested 1024x768 passed speaker/comprehension checks; renders inspected. Smaller actual viewport 1024x640. Muted mock captures validate presentation, not live meaning. Existing export warnings remain.

Regression-script components use the explicit external engine path because automatic discovery expects an in-checkout engine. No packaged-export or subjective listening result is claimed.

## Repeated live evaluation

Eight runs repeated the previous tiny and copied 0.5B/2B profile configurations; a ninth controlled run assigned both species to the already-loaded 4B. Thinking off, sampling, output budgets, concurrency and context were preserved. Small copies request 2,048 context; borrowed 4B reports 16,128. Only disposable simulation state was used, with no personal-world advancement/save.

Revision `p2-repair-1` adds a sixth matched salient-event case and stays separate from historical five-case data. Legacy/compact requests share each new P2 snapshot and alternate order. This isolates prompt construction, not the complete historical game.

| Configuration / planning | Runs | Fixed contexts per builder | Legacy input tokens | Compact input tokens |
| --- | --- | --- | --- | --- |
| 0.5B / 0.8B, off | 3 | Six repeated three times | 8,175 | 5,970 |
| 0.5B / 2B, off | 3 | Six repeated three times | 8,175 | 5,970 |
| Tiny pair, important | 1 | Six | 2,981 | 2,174 |
| Tiny pair, social | 1 | Six | 3,706 | 2,704 |
| Shared borrowed 4B, off | 1 | Six | 3,353 | 2,613 |

Repeated small-model planning-off requests used **26.97% fewer reported input tokens**; the one-run 4B difference was 22.07%. Input coverage is complete, including unsuccessful attempts/planning. Free runs have different trajectories and are not matched cost comparisons. Missing reasoning/cached-token details remain unknown, including absent 4B reasoning usage. No total ecosystem savings, speed or semantic superiority follows.

The real salient event activates one extra matched planning request per builder in Important; Social makes four. This exercises the trigger missed previously. One policy sample does not establish a quality benefit from extra planning.

Nine evaluator runs recorded **321 HTTP attempts**: 306 validated, 5 InvalidResponse, 1 InvalidJson and 9 InvalidSpeech. They produced **307 decisions, 256 simulation accepted**. Error decisions were 5 InvalidResponse and 9 InvalidSpeech; one malformed JSON attempt recovered via the existing bounded retry. Valid schema, accepted simulation results and meaningful speech are different measurements.

Before/after native inventory matched exact IDs, resource keys and full reported configurations, leaving only borrowed `qwen3.5-4b`. All owned aliases were released; no owner model was reloaded/reconfigured. This does not establish memory-leak absence or that 4B is recommended.

## Remaining quality and diagnostic limits

Compact free runs accepted **9, 11, 7** new speech outputs on the tiny pair and **14, 7, 10** on 0.5B/2B, excluding scripted openings/rejected proposals. The fourteen-output sample remained active at the sixteen-decision limit; other endings included voluntary departure/fatigue. Longer sampled exchanges occurred, but counts do not certify meaning and these are small unpaired stochastic samples.

Text still contains instruction echoes such as `You have heard them speak.`, unsupported past activities such as a companion building a tall tower, and invented glowing-fur details. Some replies describe the other speaker instead of answering. Structural guards, question tracking and cache repairs pass; broader grounding and role consistency remain open P2 work. The speech guard is not a general factuality checker.

Borrowed-4B compact free dialogue produced two accepted speech outputs followed by two InvalidResponse results; legacy accepted fourteen within its sixteen-decision limit. Three follow-up direct protocol-shape requests using one failed legacy prompt each returned the required field names/types. They did not establish why earlier results failed, certify semantic correctness or constitute three accepted provider decisions. Only shape/usage metadata was retained; rejected raw text and hidden reasoning were not saved. Those three diagnostic requests are separate from the 321 evaluator attempts. Future evaluation rows now include bounded ErrorDetail for diagnosis.

No model-size-only cause or larger-model recommendation follows. Preserve these open quality items while P4 makes setup/capacity choices explicit before play. Presets must separate timing/schema reliability from semantic evidence.

## Next unit and preservation

P4: named reusable setups; explicit preflight before real-world entry; separate Quick/Extended/Soak capacity lab and standalone runner using exact selected models and representative disposable simulation. Show actual tokens, errors, queue/permit waits, latency and memory; unknown metrics remain unknown. Expose dialogue-quality limitations alongside throughput. Keep P1/P3 ownership/cancellation/save contracts.

P5 settlement and P6 pause UI/release remain open, as do the P2 semantic items above. No 20/40-actor stress, 16K/8K Thinking validation, sustained memory soak, GPU-prediction concurrency or rendered-FPS result was obtained. Main stays v0.02; no owner configuration/save changes, remote push, merge or release tag.

Raw JSONL stays private/ignored and accompanies the local owner-mediated handoff. Committed summary: `reports/measurements/2026-11-30-coda-p2-repair-evaluation-summary.json`; historical cohorts are labelled separately. Reproduce with `python tools/Summarize-P2Review.py <evaluation-directory> <output.json>`.
