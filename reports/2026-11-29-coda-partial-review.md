# Sam review of Coda's partial v0.03 candidate

Status: CHANGES REQUIRED; unmerged candidate, not v0.03. Owner-facing master remains v0.02 at `34eec8bc47c35fe23320cd1e8c40fc9c1b881c81`. No personal saves, local owner configuration or Bionic models were modified for this review.

Input: `Fronglet-Coda-v003-partial.zip`, SHA256 `88872b998c6a8fc4b04cd7631a9d753e37c26d0f66d3726e45c60a221cc2ce1c`. Only the two reviewed patches and notes were extracted. The bundled applicator was not executed. Both patches passed `git apply --unidiff-zero --check` and applied sequentially to the exact pinned baseline in a new worktree.

Coda commits retained with Coda (AI) authorship:

- `947bc49c99710aa2635bfbb0eea59776085123a3`: scheduler timing and conversation causes.
- `029d9bb21b15e85297468ab247c5a8ef2a63727d`: playback/readability gate, comprehension, longer transcripts and new deterministic checks.

## Executed checks

- `dotnet build Fronglet.csproj`: passed, zero warnings/errors.
- `dotnet run --project tests/Fronglet.Tests.csproj`: failed at GameplayChecks, `conversation turn accepts partner reply`. Coda's preceding new scripted tests passed, including ten distinct accepted outputs, one presentation command per message, stale conversation revision rejection and 1x/2x/4x active-voice gating.
- Sam's optional `--coda-review` aggregate: 343 individual checks passed; 13/18 isolated suites passed; five suites failed. Each suite stops at its first failure, so remaining checks in failed suites were not validated. The ordinary suite retains its original failure behavior.
- Failed existing suites: Gameplay (`conversation turn accepts partner reply`), SocialCognition (`new social reply is accepted`), PerceptionKnowledge (`a stalled conversation still has a hard bounded lifetime`), GroupConversation (`a participant can address the entire group rather than one recipient`). Timing fixtures must be migrated to the intended presentation contract; these failures alone do not establish four independent product defects.
- Additional failing semantic probe: a listener already has a SocialEpisode before its sentence has even been submitted to the audio/presentation bridge.
- Actual Godot engine `--hub-smoke`, `--smoke-test` and `--exit-smoke`: passed. Image-import export warnings were observed; no packaged-export claim is made.
- Actual Godot engine `--interaction-smoke`: failed at `synthesized voice never entered playback` while the fixture was paused. Input, sprite-direction, dialogue geometry and renderer checks preceding audio passed.
- Dedicated actual Godot `--interaction-smoke --coda-preview-smoke`: clicked the real `Listen to this world's words` button with the pause menu open and volume .5; failed because no playback occurred. This confirms an actual menu-preview regression, beyond the old fixture's pause assumptions.
- Control: original v0.02 `dotnet run --no-build --project tests/Fronglet.Tests.csproj` passed all 455 checks. No live inference/capacity/leak measurements were run on the candidate.

Godot command prefix in this environment: `C:/Users/GPT-CODEX/Documents/Fronglet/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe --headless --path C:/Users/GPT-CODEX/Documents/Fronglet-coda-v003`. A clean candidate first used `--headless --editor --path . --import --quit`. This generated local .uid/.import metadata, excluded from the review commits/delivery.

## Blocking findings

1. Pause scope blocks voice previews. FrongletApp applies `SetPresentationPaused(!presentationRunning)` to the entire mixer, including the paused menu's explicit TestVoice. The player then returns from `_Process` before starting any voice. Separate world-dialogue pause from explicit preview playback. Do not fix this by letting world conversations advance while paused or by disabling meaningful audio tests.
2. Hearing commits before presentation. GroupConversations still calls greeting `Remember`, `RememberAudibleSpeech`, `NoticeSocialSignals` and `LearnReport` at acceptance, and populates `HeardBy` immediately. Moving only one memory write is insufficient: prompt transcript filtering and departure summaries can also leak unpresented speech. Implement a delivered/interrupted policy across all these paths, with exactly-once delivery and eligible audience tracking. Cover muted fallback, late arrivals, hearing-range exit, speaker death, save-mid-speech and rollback.

## Incomplete contracts and review risks

- TurnStage still combines selecting/waiting; no explicit ordered responder queue or distinct queued/generating stages. Drawing always marks NextSpeakerId rather than visibly identifying the actual current PresentationId speaker. Requested planning/idea/emotion icon integration remains unfinished.
- The 300-second presentation-age watchdog is transient and resets on reload, as do remaining presentation/comprehension durations and turn failure state. Define/test conservative persisted remaining durations and delivery markers rather than merely restarting comprehension. Never persist native handles or absolute monotonic timestamps.
- Increase from the old eight-utterance ceiling is useful, but voluntary departure remains offered after three lines; semantic continuation quality and meaningful ten-plus-turn real-model behavior are unmeasured. Do not force distressed creatures to stay merely to pass a turn-count test.
- A fixed minimum 4.5-second window is a provisional readability policy; it is not evidence of modeled thought or measured synthesis duration. Queued/dropped/stuck audio and cancellation must remain bounded.
- Scheduler diagnostics correctly label provider time as including provider admission. They do not yet isolate HTTP generation, first token, application delay or model-aware admission. Mixed-model timeout/memory/lifecycle work is still open.
- No new compact prompts, saved setups, standalone capacity lab, finite-resource settlement or exact five-action pause menu were delivered. Preserve this backlog; do not mark the milestone complete.

## Return requested from Coda

First repair and complete the conversation/presentation layer and its regression tests as an integrated patch series. Use the full source snapshot supplied with this review instead of reconstructing from sparse source fragments. Keep the existing successful changes, retain provenance, and do not weaken checks merely to get a green count. Return exact commits/diffs, contracts, actually executed tests and remaining unrun Windows/hardware checks. The broad v0.03 backlog remains open and release numbering stays v0.02 until integration validation is complete.
