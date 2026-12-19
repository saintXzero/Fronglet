# One combined return to Sam

Return exactly one `Fronglet-Dot-v004-six-plus-six-return.zip`. It must be independently replayable against BASELINE.json. Do not send twelve separate downloads or make Sam reconcile competing final snapshots.

Required structure:

```text
README.md                       # result, blockers and exact Sam run sequence
AGENTS.json                     # A1..A6 + B1..B6, distinct IDs, requested model/effort, roles
integration/CHAIN.json          # ordered parents, original commit IDs and resulting tree IDs
integration/patches/*.patch     # one compatible ordered authored history
integration/changed-files/...   # exact final-byte fallback for every changed/added path
integration/changed-files.json  # baseline/final blob IDs, modes, hashes and explicit deletions
agents/A1..A6/                  # bounded implementation/self/cross-review summaries
reviews/B1..B6/                 # independent findings, probes, resolutions, remaining failures
validation/                    # commands, receipts, transcripts without private prompts/paths
measurements/                  # safe aggregates; unknown values explicit
captures/                      # actual native/export frames, when executed
release/READINESS.json          # gate statuses, versions, source/export identities and blockers
artifacts/                     # actual Windows candidate only if built/redistributable
VERIFICATION.json              # replay, tree parity, scope and archive verification
SHA256SUMS.txt                  # all payload files except this list
```

Keep authors identifiable as the individual agent label using .invalid addresses; preserve original commits/trees and actual line endings. Use `git format-patch --binary --full-index --keep-subject BASELINE..FINAL`, with explicit ordered base/parent metadata; validate replay with `git am --keep-cr`. A Git bundle may supplement the patches but must not be the only return path. Record per-agent heads and what integration changed. A fix to another owner's file is a coordinated owner-authored commit, not an unexplained final overlay.

Extract the original input fresh, run bootstrap_source.py offline and replay the entire integration chain. Verify final commit/tree identity and every changed fallback byte/mode/deletion. A separate B reviewer repeats this from the produced archive. Test archive CRC/all payload hashes and ensure current source was not omitted. Preserve the sparse unchanged historical-report subtrees; never blanket-stage their missing files or fetch their old blobs merely to create a full archival clone.

Self-review and peer-review must cite actual source/evidence, not simply agree. Every important finding is fixed and retested, explicitly deferred with reason, or listed as a release blocker. B reviewers must not certify their own production code. Include the observed twelve-agent launch records without claiming unseen model telemetry.

Public Git sources contain committed public defaults only. Exclude working owner overrides, real saves/databases, private local setup/keys/GGUF paths, raw owner prompts, host inventories, environment dumps, model weights, downloaded package caches and unrelated data. Use sanitized synthetic evidence and aggregate telemetry. Generated package binaries belong only in artifacts/, not the returned Git patch history. Include only needed screenshots and logs; do not duplicate baseline report archives.

Candidate version0.04 is permitted only as described in HANDOVER.md. No tag creation/movement, public release, default-branch merge or remote writes. State PARTIAL when native/runtime/GPU/export gates are absent. Return the best implemented, independently reviewed candidate with exact remaining commands and stop. Sam owns local validation and publication.
