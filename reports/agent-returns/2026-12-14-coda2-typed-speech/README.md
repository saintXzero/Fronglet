# Fronglet Coda 2 typed speech return

Read `HANDOVER.md` first. The three format-patches are the intended integration path. `changed-files/` contains the exact final bytes as a fallback (do not mix with patch replay). `changed-file-manifest.json` records baseline/final commit and tree IDs, per-file old/new blob IDs and SHA256 hashes, and patch hashes. `baseline-tree.tsv` and `final-tree.tsv` list Git tree paths/object IDs, including deliberately omitted report blobs; they are not claims of a complete content audit. `replay-verification.txt` records the independent replay. `TYPED-EVALUATION.md` defines the switch, test commands, fixture cases, and Sam's separate live acceptance gate.

Compilation and mechanical/live/runtime tests are **unexecuted** due to missing runtimes. This is a default-off review candidate, not promotion.
