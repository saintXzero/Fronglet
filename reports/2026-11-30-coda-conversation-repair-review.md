# Sam review: conversation repair

Date: 2026-11-30. Status: conversation repair accepted for the isolated v0.03 candidate; the complete v0.03 milestone remains unfinished. The playable master branch stays at v0.02 (`34eec8bc47c35fe23320cd1e8c40fc9c1b881c81`). This report supersedes the blocking conversation findings in the [initial review](2026-11-29-coda-partial-review.md), which is retained as history.

## Provenance

Input: `Fronglet-Coda-v003-conversation-repair (1).zip`, SHA256 `e6ac8ba6b4bb20e51da9fc96c1dbf5d890e787bd25fc5a75305b331db8dab2bf`. Only the reviewed patch and README were extracted; no bundled installer/applicator was executed. Coda's implementation is commit `6835ba62d43350b69155fcefd2dc47b7f7b39bb9`, retaining Coda (AI) authorship, above Sam's review snapshot `9a1741b6f12e970bfadf41f6fc8e78d0ba525032`.

Patch application required whitespace tolerance for the mixed CRLF review fixture. The resulting implementation tree is `a6c1d174237ae68d090c16151b63ef6d1ff804e2`, not Coda's claimed `f28c...` tree. Expected patch index hashes were checked; all differing changed files matched after LF/CRLF normalization. This is normalized content agreement, not byte-identical Git-tree verification.

Sam corrected one new regression fixture: a delivered berry greeting legitimately creates both a greeting memory and a separately attributed claim memory. The initial assertion incorrectly expected one total memory. The correction checks exactly one of each, the original hearing/episode/affinity effects, and exact memory equality after reload and repeated completion polling. Product behavior was not changed to satisfy the fixture. The original failure log is retained with the review evidence.

## Validated behavior

- World speech and screams pause; explicit menu previews can play through the same bounded mixer. A preview that preempts a paused world voice marks it interrupted rather than delivered.
- Accepted sentences and delivered hearing are distinct. Greeting memory, audible archives, claims, social signals, transcript access and departure summaries follow delivery markers. Late arrivals and listeners who leave hearing range cannot acquire an entire sentence retroactively.
- One presentation per group blocks its next responder through playback/readability and comprehension. Current speaker and next responder have separate identities and visible markers. Responder ordering includes direct-address preference and bounded starvation protection.
- Pending speech restored from a checkpoint becomes interrupted with a conservative remaining silent barrier; it is not replayed. Delivered evidence is retained exactly once. Remaining comprehension, watchdog age, failures and turn revision survive additive v3 snapshots/rollback.
- Queued, generating, planning, comprehension, idea and primary emotion markers are rendered. Generation indicators are indeterminate client states, not backend/GPU progress percentages.

The [presentation contract](../docs/CONVERSATION_PRESENTATION.md) records the deliberate fallback and timing policies.

## Executed validation

Environment: Windows; .NET 11; Godot 4.7.2 Mono. Candidate worktree: `C:/Users/GPT-CODEX/Documents/Fronglet-coda-v003`. Installed engine: `C:/Users/GPT-CODEX/Documents/Fronglet/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe`.

| Check | Result |
| --- | --- |
| `dotnet build Fronglet.csproj` | Passed, zero warnings/errors |
| `dotnet run --project tests/Fronglet.Tests.csproj` | All **564 core checks passed** after the fixture correction |
| `dotnet run --project tests/Fronglet.Tests.csproj -- --coda-review` | All **19 suites** passed; **449** individual assertions, zero failed suites. This aggregate excludes Program-level checks and is not the full-suite total. |
| `tools/Run-Fronglet.ps1 -GodotPath <installed-engine> -HeadlessSmoke` | Build and actual mock scene passed (`FRONGLET_SMOKE_OK`) |
| Godot `--headless --path . -- --hub-smoke` | Passed: no world loaded |
| Godot `--headless --path . -- --exit-smoke` | Passed: native-close checkpoint persisted |
| Godot `--headless --path . -- --interaction-smoke` | Passed: input/render/audio, scoped tracking, injury screams, UI/settings, save/rollback/roll-forward, CRT, egg care |
| Godot `--headless --path . -- --interaction-smoke --coda-preview-smoke` | Passed: actual paused-menu preview button (`FRONGLET_CODA_PREVIEW_OK`) |
| Native Godot `--path . --resolution 1440x900 -- --capture-conversation-repair` | Passed; actual current-speaker and comprehension captures inspected |
| Same native capture at requested 1024x768 | Passed; actual viewport 1024x640; inspected |

These execute the regression script's components with an explicit external engine path because its automatic engine discovery assumes an installation inside the checkout. Test worlds are disposable; no owner save was used. Godot's existing Image.LoadFromFile export warnings remain; this is not a packaged-export validation.

Captures use a muted mock world running the real turn/presentation pipeline, not injected dialogue or live inference. The inspector identifies the actual speaking actor separately from the waiting next responder, then shows comprehension before the reply. The normal dialogue fade is allowed to settle. See `reports/visuals/overhaul/coda-repair-2026-11-30-{1440x900,1024x768}`. Audible playback is covered by the separate real-engine audio checks. Subjective headphone quality and large-crowd visual legibility remain owner playtest items.

Logs are retained in the review delivery's `evidence/` folder. No live-model generation, twenty-actor mixed-model soak, memory-leak investigation, 16K/8K reasoning test, GPU-capacity calibration or performance comparison was executed on this candidate. CLI capability inspection ran `lms --version`, `load --help`, `unload --help` and `ps --json`; the last command started the local service and returned an empty model list. No model was loaded, reconfigured or unloaded for this review. An empty inventory is not evidence that the game's existing cleanup bug is fixed.

## Remaining v0.03 work

The conversation repair is a usable integration unit, not proof of natural conversation quality. Compact task-specific prompts, acquaintance progression, deeper emotional follow-ups and diverse retrieval still need implementation/real-model evaluation. The long scripted transcript test proves capacity and gating, not ten meaningful outputs from a small live model. The 4.5-second minimum, 15-second playback watchdog, short comprehension windows and 300-second session watchdog are provisional policies. Eligibility starts at bridge submission, conservatively including synthesis/queue time.

Model-aware admission, separate queue/active deadlines, fairness/backoff and persistent owned-instance reconciliation remain open. The current scheduler can hold permits while awaiting a profile slot, and current ownership remains an in-process set. The owner's mixed-model timeouts and retained runtime memory are not resolved by this repair.

Next Coda unit: backend scheduling and model lifecycle, with coherent independent commits and no release bump. This brings Peter's P3 stability work ahead of P2 live conversation tuning so repeated model-quality tests can run against bounded scheduling and safe owned instances. Preserve P2 as the next conversation-quality unit, followed by named setups/preflight/standalone capacity laboratory, finite-resource town-hall construction, and the exact five-action pause menu. No politics or unrelated lifecycle features.

Master, owner `config/world.json`, personal saves and underlying model preferences remain unchanged. No remote push, main merge, version bump or release tag was performed for this candidate review.
