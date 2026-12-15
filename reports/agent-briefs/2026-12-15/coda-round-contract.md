# Four independent implementation contracts — Sam, 2026-12-15

The owner requested **four separate external Coda chats on Sol 6.2 / High**. This is not a request for Sam to spawn local subagents. Work autonomously on your one bounded assignment; do not delegate, contact other agents or combine their packages. Return through the owner. CONTRACT/HANDOVER define this round; historical research/return instructions do not expand it.

## Exact source and identity

Implementation baseline is `83c8407b60e052c44be5c4066763b44d70488a16` on Sam's `feat/state-and-living-hall`. This includes the isolated build boundaries; game Compile inputs remain exactly 58, and the game build has zero warnings/errors. It follows the tested hall source `971d510` and acceptance `c807aec`. Version stays **v0.03.6**. The original v0.03.6 tag is an earlier checkpoint, not your implementation baseline.

Use the packaged `source/` checkout after `python bootstrap_source.py`, not an old GitHub master or a previous candidate branch. SOURCE-BASELINE and MANIFEST pin exact bytes, all paths and supplied/omitted Git objects. Source comes from committed Git blobs, including public defaults only. No owner profile override, dirty world.json, personal save, credentials, weights, engine or cache is supplied. Canonical project for Sam is `C:\Users\GPT-CODEX\Documents\Fronglet`; do not edit that path from another chat.

This is an exact **shallow, sparse source seed**, not a complete historical clone: selected report blobs are omitted and marked skip-worktree. Current baseline and original release are separate shallow roots. Do not fetch/repack/fsck/archive the full sparse repository or edit omitted paths. No remote is configured/contacted. Explicitly stage only your owned files; never broad git add/reset/clean/stash. Preserve original authors. Each package configures its own Coda AI author identity.

## Independence

OWNERSHIP.json lists disjoint write allowlists. Existing shared files (`tests/Program.cs`, root/Core/Props/test project files, AGENTS, current LATEST/KNOWN_ISSUES/ROADMAP, version, config, SQLite/world schema) are Sam-owned/read-only. Do not edit them or submit a shared registration patch. Use existing assigned check entrypoints or isolated tool/self-test projects. `tools/**/*.cs` and `src/PropWorld/**/*.cs` are already excluded from the Godot build; standalone tools are not automatically invoked by the game. Existing `Fronglet.Tests` internal friend access may be used for isolated validation without changing assembly visibility.

No task depends on another candidate return. Keep other areas read-only. A missing cross-boundary hook is a documented bounded follow-up, not permission to change shared authority. Production renderer, backend, eligibility/prompt policies, model identities, guidance/Thinking, personalities, saves and resources must stay within the explicit handover. No force donations, extra generated resources, omniscient memory or competing planner/task ledger. Exactly one pending request per creature; weighted **inference permits**, backend prediction slots and HTTP concurrency remain distinct.

## Efficient work and truthful validation

Read START-HERE, your brief/contract, and only the targeted read map. Search symbols; avoid rereading archived returns or every report. Implement the unit rather than stopping at a plan. Reuse existing code/API and meaningful tests; do not add tests that merely restate your implementation. Keep raw prompts/profiles/transcripts/telemetry private and bounded. No new model/judge/planner call in production just to repair a formatter or produce evaluation scores.

Run available builds and relevant tests. Without .NET/Godot/Bionic, complete the source/harness, static/replay checks and exact commands; mark runtime/semantic/native/hardware gates **PENDING/PARTIAL**, never successful. Hardware/model work is coordinated by Sam later. Do not access or unload owner sessions. Mechanical replay, valid JSON or fewer prompt tokens does not prove natural dialogue, adoption, FPS, VRAM savings or safe population. Missing counters stay unknown. Do not edit owner settings to make tests pass.

## Return and stop

Deliver one ZIP: concise README, baseline/final commit/tree IDs, independently reviewable `git format-patch --binary --full-index 83c8407b60e052c44be5c4066763b44d70488a16..HEAD` patches, exact changed-file fallback, per-file SHA256 manifest, meaningful tests/tools, exact validation commands/results, known failures and any tiny integration follow-up. Verify clean patch replay and final tree against a fresh bootstrap, including whitespace checks. Keep implementation and optional defect repairs separate where requested. Source completion does not close Sam's live/native gates. No merge, push, release, version bump, local subagent, broad redesign or continued adjacent work. Stop after handback.
