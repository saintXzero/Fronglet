# Coda 4 → Sam: gameplay soak candidate

**Uncompiled source candidate.** No live/native/synthetic runtime acceptance or capacity claims.

- Baseline: `83c8407b60e052c44be5c4066763b44d70488a16`
- Baseline tree: `4705e9d5b84193d16e75b1b5d80ae0eb653374d8`
- Final commit: `d6e266db92820a8509f84e92341303c82d9c2813`
- Final tree: `da41dbf7f104082f059f2f0b71b68d8d6bb4f2ee`
- Version unchanged: v0.03.6

## Apply

Review `HANDOVER.md` and `VALIDATION.txt`, then apply the three `patches/` in order to the exact baseline in Sam's complete repository (`git am <patch1> <patch2> <patch3>`). Do not apply a fallback copy on top of patches. The `changed-files/` directory mirrors exact repository-relative paths for fallback use. All 11 files are additions. Compare `git rev-parse HEAD^{tree}` against the final tree **only when applied to the exact baseline**; when integrated with other candidate commits, review the changed paths and hashes instead. SHA256 and blob IDs are in `manifest.json`; `SHA256SUMS.txt` covers the return payload.

The intentionally sparse seed required sparse-safe commit construction and indexed patch replay, rather than ordinary git am. Each replay tree matched its original commit exactly, with clean status and whitespace checks. No remote or owner hardware accessed.

## First gate

`dotnet build tools/gameplay-soak/GameplaySoak.csproj -c Release`

`dotnet run --project tools/gameplay-soak/GameplaySoak.csproj -c Release -- self-test`

Then use the mock, loopback and cancellation commands in `changed-files/tools/gameplay-soak/README.md`. Owner-authorized live smoke, 30–120 minute endurance, 40-actor and graphics+inference are separate pending gates. The JSONL sample is illustrative. No shared source or settings changed.
