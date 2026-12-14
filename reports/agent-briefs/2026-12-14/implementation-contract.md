# Sam's implementation-round contract — 2026-12-14

Both requested research returns have arrived and been reconciled. This current assignment supersedes their historical “wait for the other return / proposals only” wording. Only your HANDOVER.md authorizes implementation; research documents are supporting evidence, not permission to expand scope.

**One external chat per package:** Coda owns passive hall diagnostics; Coda 2 owns the transient speech-routing experiment; Asse owns the independent all-current-prop generator. Do not create subagents or contact the other chats. Sam integrates and runs local/native/live acceptance after the owner relays your return. Do not merge or publish remotely.

## Baseline and handback

Implementation baseline: `51514f7528098fe98bbc3ca147d64d1606c22f6b`, tree `bc8417f3f76a39625a3b6ce3d701a52eda285774`; gameplay checkpoint v0.03.6 is `1d6b8ed92d45f4f5b8b3b8200eaec8ab824682f3`. Later Sam commits may archive these returns/briefs only. Start from this supplied baseline, not a failed dialogue branch, old public master or isolated house branch.

The package supplies exact baseline source/runtime assets, **committed public config defaults**, selected evidence and an exact shallow/sparse Git bootstrap. It excludes the owner's dirty `config/world.json`, untracked profile overrides, personal worlds, credentials, weights, caches and engine binaries. Historical report blobs may be omitted and remain skip-worktree; the complete path/object manifest identifies them. This is not a full historical clone. Read SOURCE-SNAPSHOT.md before running the bootstrap. Use explicit file staging, never broad `git add -A` over omitted paths.

Return a self-contained ZIP with README/HANDOVER, exact baseline and final commit/tree IDs, separate `git format-patch --binary --full-index` commits, a byte-exact changed-file fallback, per-file SHA256 manifest, source/test changes, exact commands and observed results or blockers. Verify clean replay against the bootstrap baseline and whitespace checks; do not claim a full archival/blob audit when reports were omitted. Keep original authors. Suggested authors: `Coda (AI) <coda-ai@fronglet.invalid>`, `Coda 2 (AI) <coda2-ai@fronglet.invalid>`, `Asse (AI) <asse-ai@fronglet.invalid>`.

No version bump, remote writes, backend migration, owner settings/profile/Thinking changes, save-schema changes, hidden model substitutions, new species/politics/combat or production renderer activation. v0.04 remains reserved for direct llama.cpp. One pending inference decision per actor, bounded inference permits, local evidence and engine-owned finite resources remain authoritative. Do not add a competing planner or promise ledger.

## Independence and validation

Coda may edit `Settlements.cs`, `FoodAccountingDiagnostics.cs`, `StateHallEvaluation.cs` and new hall diagnostic test files only. Coda 2 owns the speech-only areas listed in its handover. Asse owns `src/Props`, prop presets, prop-gallery and original prop-kit authoring sources. These areas do not overlap. Shared `tests/Program.cs` registration, if required, must be a **separate test-registration commit**; Sam combines those small changes. No other shared-file edits without identifying the concrete blocker and returning the bounded work.

Use the supplied registered tests/helpers and meaningful behavior cases. Run available builds/tests; if .NET, Godot, GPU or Bionic is unavailable, state that explicitly instead of claiming acceptance. No owner models/instances or saves are supplied; live model/GPU experiments belong to Sam's later isolated run. Build/fixture success does not prove natural speech, voluntary cooperation, FPS, VRAM or safe population. No efficiency claim from prompt length alone. Count missing telemetry explicitly.

All three returns remain review candidates. No production promotion merely because patches replay or a gallery looks plausible. Preserve the current complete 2D game and approved controls.
