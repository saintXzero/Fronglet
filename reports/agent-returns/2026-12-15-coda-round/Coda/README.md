# FROM Coda → Sam | Living Hall seeded acceptance

**Status: PARTIAL — source delivered, runtime acceptance pending.**

Baseline `83c8407b60e052c44be5c4066763b44d70488a16` / tree `4705e9d5b84193d16e75b1b5d80ae0eb653374d8`.
Candidate `d80ee28850aae045ad6de89b128cd5c06bed5b9f` / tree `bd4d499c47292972bd81eace2010c80db79060a5`.

Two Coda-authored commits, 7 owned files, +622/-20. No production changes, shared test registration, owner files, backend calls, remote or version changes. See `changed-files/tools/hall-acceptance/README.md` for exact usage and limitations. `MANIFEST.json` contains exact file paths, baseline blobs, hashes and commit IDs. `changed-files/` is the byte-exact fallback, not an additional patch.

## Integrate

From an isolated clean **full** checkout at the exact baseline, inspect and apply the two `patches/*.patch` in order with `git am --keep-cr`. Verify final tree against the manifest; commit SHA may differ on replay due to committer metadata. If integrating on a later shared baseline, review and cherry-pick or apply independently; the later combined tree need not equal this isolated tree.

The intentionally incomplete seed cannot write a changed `reports/` tree without priming missing-ok cache-tree (historical blobs omitted by design). Fresh seed replay was verified using, for each patch, `git apply --index --check`, `git apply --index`, `git diff --cached --check`, `git write-tree --missing-ok`, and `git commit` with replay message. No omitted paths edited or fetched. The first ordinary commit succeeded; the second initially hit missing historical report objects, then succeeded after `git write-tree --missing-ok`. Full checkout `git am` itself was not run here.

## Sam's acceptance gate

```powershell
dotnet build tests/Fronglet.Tests.csproj
dotnet run --project tests/Fronglet.Tests.csproj -- --hall-opportunity-checks
dotnet build tools/hall-acceptance/HallAcceptance.csproj
dotnet run --project tools/hall-acceptance/HallAcceptance.csproj -- self-test
./tools/Test-Fronglet.ps1 -GodotPath '<installed Godot mono console>'
```

Run in the normal isolated validation environment, including SQLite native dependency. Existing 56 hall / 1097 core results are historical, **not repeated here**. `dotnet build` attempted and exited 127 (SDK unavailable). No C# compile, new tests, native or real-model results claimed. `validation.txt` records actual bootstrap, indexed patch replay, tree/file hashes and tool availability. Delimiter balance and linked-project XML checks are mechanical checks, not a C# build.

After local gates, `prepare` the exact current private setup + explicit world defaults; inspect all frozen trials and use `parity` before live evaluation. Only then `resume` with identical arguments when adequate headroom is verified. Record every state and no retry-to-success. Ordinary/staged are separate cohorts, not matched policy variants; controls have explicitly scripted pre-run initialization. `order` emits future AB/BA replay plan, not an automated treatment or adoption claim. Missing observations and failed/cancelled runs stay explicit. Production provision-gate absence is unknown; no extra eligibility check was added. Strict physical and verified model-choice/transfer chains are distinct; neither proves unique portion provenance or generalized adoption.

Stop after this unit. No cooperation repair proposed without runtime evidence.
