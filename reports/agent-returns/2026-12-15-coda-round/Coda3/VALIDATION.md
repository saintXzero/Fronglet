# Actual validation receipt

## Executed

- Extracted the supplied ZIP and ran `python bootstrap_source.py` in a fresh package root. Exact baseline and shallow/sparse tree verified; 320 materialized files, 2,193 intentionally omitted historical/report blobs. No remote configured or contacted.
- Authored eight scoped commits; `git diff --check 83c8407b60e052c44be5c4066763b44d70488a16..HEAD` exited 0; `git status --porcelain --untracked-files=all` empty.
- `python reports/coda3-prop-world-bridge/static-audit.py` in the candidate `source/` and replay `source/` exited 0. Both yielded the following:

```
BASELINE_MATERIALIZED_UNCHANGED 320
OWNERSHIP_PATHS_OK 12
ROOM_REFERENCE_PARITY_OK 13 pieces / 4 room kinds
FROZEN_REFERENCE_BINDINGS 34 (reference count, not runtime coverage)
PROJECT_REFERENCE_PATHS_AND_EXISTING_EXCLUSIONS_OK
ASCII_IDENTITY_HASH_GOLDEN d453a078ae3c8d7601a3d141df894c83cfe9d19848b91749cc835e66c151d1cd seed=1 (independent calculation)
GIT_DIFF_WHITESPACE_OK
```

- Generated `git format-patch --binary --full-index 83c8407b60e052c44be5c4066763b44d70488a16..HEAD -o <return>/patches`. Fresh extraction and bootstrap of a second copy, then `git am --whitespace=error-all <patch>` for each patch. Patches 1–7 applied normally; patch 8 staged cleanly but failed Git's sparse tree construction because omitted `reports/2026-11-28-01-foundation.md` blob `8f58a0447652d94212e3efba7e843065f0eda240` is not present by design. Ran `git write-tree --missing-ok` (the same tree priming mechanism used by the supplied bootstrap) then `git am --continue`, which succeeded. This also resolved the same initial documentation commit issue in the source tree. No omitted paths were edited or populated. Replay tree equals candidate `1520ffe8539b9389be216800250b5ef3f9c6924c`; replay whitespace check exits 0; replay status empty. On a complete canonical checkout, ordinary `git am` should work without missing-object workaround; this was not executed here.
- Checked executables with `command -v dotnet godot godot-mono bionic` individually: none found on PATH; `dotnet --info` returned `command not found`. No dependency download/network operation attempted.

## Unavailable / pending

| Check | Result |
|---|---|
| .NET 11 compilation / C# warnings | Not run, SDK absent |
| Standalone `test`, snapshot/manifest exact round-trip, actual Core fixture behavior and all binding assertions | Not run |
| Instance/unique-kit counts, cache hit/miss/eviction observations, CPU projection timings and allocations | Not measured |
| Actual frozen manifest/sample | Not generated; schematic example only |
| Gallery regression assertions / export byte comparisons | Not rerun; baseline materialized file bytes unchanged only |
| Root game build, Godot/native rendering, live integration, inference or hardware measurements | Not run; outside neutral bridge acceptance |

The 13-piece static source/reference parity and 34-reference-binding count do **not** substitute for running the new bridge. There are no fabricated runtime counts or estimates. Exact runtime commands and fallback/identity limitations are in the changed-file documentation.
