# Fronglet Coda 3 candidate — prop-world bridge

Read `HANDOVER.md` first. This return is intentionally a small patch package, not the full sparse repository, an executable, or a release. `patches/` is the canonical ordered replay; `changed-files/` is the exact source fallback. `MANIFEST.json` pins every return payload and lists per-commit IDs and trees. The input package's `SOURCE-BASELINE.json` remains the authoritative source pin.

| Item | Value |
|---|---|
| Baseline commit | `83c8407b60e052c44be5c4066763b44d70488a16` |
| Baseline tree | `4705e9d5b84193d16e75b1b5d80ae0eb653374d8` |
| Candidate commit | `2babe1ac25dde9f1f10624688928382c677bb96b` |
| Candidate tree | `1520ffe8539b9389be216800250b5ef3f9c6924c` |
| Version | v0.03.6 unchanged |
| Runtime acceptance | Pending (no .NET 11 SDK in environment) |

Use a clean scratch checkout at the pinned baseline, not the owner's dirty worktree. Only the listed new files are part of this candidate. See `VALIDATION.md` for actual replay and static results, and `changed-files/tools/prop-world-checks/README.md` for exact build and test commands.
