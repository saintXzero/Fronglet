# Coda 2 → Sam | Typed speech routing (review candidate)
2026-12-14 — v0.03.6 remains unchanged. Stop after routing unit.

**Baseline** `51514f7528098fe98bbc3ca147d64d1606c22f6b` / tree `bc8417f3f76a39625a3b6ce3d701a52eda285774`.
**Final** `34ac6bd7332885154afc079270480149e37d1791` / tree `6ded239abb3ae1c449057b46c914871fb3a8296b`.

Apply in order (separate shared registration):
1. `ad0e4203e7e2718205e3b016dce98fab903137dc` — packet, Capture/preview projection, opt-in speech renderer.
2. `66939044a1b3c1b75cf9744cd150026f86f59649` — focused actual-world and loopback HTTP checks.
3. `34ac6bd7332885154afc079270480149e37d1791` — Program registration only; reconcile with Coda/Asse registration in combined worktree.

```powershell
# On a clean disposable checkout of exact baseline, from repository root.
git rev-parse HEAD
git rev-parse 'HEAD^{tree}'
git config core.autocrlf false
# $return = absolute path to the unpacked return package
Get-ChildItem "$return/patches/*.patch" | Sort-Object Name | ForEach-Object { git am --keep-cr $_.FullName; if ($LASTEXITCODE) { throw 'Patch replay failed' } }
git rev-parse 'HEAD^{tree}'
git diff --check 51514f7528098fe98bbc3ca147d64d1606c22f6b..HEAD
dotnet run --project tests/Fronglet.Tests.csproj -- --typed-speech-checks
dotnet run --project tests/Fronglet.Tests.csproj
./tools/Test-Fronglet.ps1 -GodotPath $engine
```

Expected final tree on exact baseline: `6ded239abb3ae1c449057b46c914871fb3a8296b`. Commit hashes after `git am` may differ because committer metadata differs. Keep original author; do not stage omitted report paths. A quoted-CRLF warning on patch 1 was observed and benign with `--keep-cr`: exact intermediate/final trees matched.

## Implementation / boundary
- `DecisionContext.SpeechPacket` optional immutable copied packet; null = legacy string fixture, empty = no current delivered speech. Capture reuses existing `heardLines`, join cutoff and selected `latestOther`; exact open question projected from derived GUID reference. Last six, separately retained latest/question and actual last own for existing fallback; no mutable audience list. Legacy null IDs are local ordinals, not new GUIDs. Preview derives from accepted chat lines, retains explicit summaries and old control strings.
- `LocalInferenceProvider.TypedSpeechForEvaluation` internal init, default false. Explicit current-builder route only; all historical flags take precedence. Actual speaker GUID drives roles. Display duplicates receive self/pN labels; departed speakers are user history, not selectable recipients. Actual historical recipient preserved (departed recipient gets a non-selectable `pastN` historical code). Literal speech is quoted/JSON escaped without delimiter splitting. History dedups delivery ID/packet ordinal, not words or names; exact question stays separate from a later unrelated utterance.
- Existing one-fact cap and kind/length filter retained. Selected attributed quote is rendered once as prior speech, and identical-ID history record omitted so it cannot disappear solely through history eviction. A different speaker's equal quotation is independent. Opaque retrieved-memory rows have no delivery ID; existing textual copy filter retained with typed speech inputs, no re-ranking or attribution inference from `OtherId`. No authoritative world claims added.
- Existing last-four history selection, own fallback and 512-byte ceiling; typed candidate charges rendered history and separately retained question. Outer existing context budget still applies. Schema, sampling, output limit, optional planning, Thinking, repair policy and existing response validation retained. No added model requests, memory writes, save schema, action/scheduler/policy/backend changes. This is a static scope finding, not executed behavioral evidence.

**Important limitation:** `SpeechQuality.cs` and optional planner still use old flattened strings/name rules by assignment. Duplicate-name self-introductions may still be rejected by that unchanged validator; opaque retrieved memory and intent text may still carry old ambiguities. Candidate fixes serialization/transport, not those broader problems. Existing TurnState semantics unchanged, including legacy no-ID question behavior. Preview control's latest-other string remains untouched; typed route uses the accepted addressed line selected by preview's existing derived-state semantics. No semantic promotion without fresh comparison.

## Verified here
- Original package: 467 manifest entries SHA256/length verified, CRC clean. Exact bootstrap verified 285 materialized tracked files, baseline commit/tree; 1,720 omitted historical/report blobs deliberately not materialized. Not a complete archival audit.
- Fresh independently extracted bootstrap: all three `git am --keep-cr` patches applied, intermediate trees equal, final tree exact, 10/10 changed files byte-identical to source and fallback; clean working trees, `git diff --check` passes. See `replay-verification.txt`, `changed-file-manifest.json`, tree TSVs.
- **No C# compilation, mechanical test execution, Godot/native or Bionic/live inference result.** `dotnet run ... --typed-speech-checks` attempted: exit 127, executable absent. Godot not on PATH; no owner model instances/settings/saves supplied or accessed. Test assertions are authored, unexecuted. No measured improvement in relevance, repair count, latency, throughput or tokens. Sam must run the checks before interpreting the candidate.

Read `TYPED-EVALUATION.md` for current-builder A/B selection and fixtures. Do not use the historical `--state-dialogue-eval` arms as the required fresh control. No remote writes, version bump or promotion. Rollback: revert 3, 2, 1 or leave opt-in false.
