# Private Living Hall acceptance matrix

Standalone .NET 11 tool linked to the existing `StateHallEvaluation` kernel, real core scheduler, validators, Apply and model ownership manager. Nothing is registered in the game. Existing `--living-hall-live` remains available with its original arguments.

## Mock first

From the repository root, with the usual private/isolated test APPDATA and LOCALAPPDATA (not the owner library), run:

```powershell
dotnet build tests/Fronglet.Tests.csproj
dotnet run --project tests/Fronglet.Tests.csproj -- --hall-opportunity-checks
dotnet build tools/hall-acceptance/HallAcceptance.csproj
dotnet run --project tools/hall-acceptance/HallAcceptance.csproj -- self-test
```

The standalone assembly is deliberately named `Fronglet.Tests` for existing core friend access. Its own output folder is separate. `self-test` includes existing hall trace/queue and provisioning checks, real-path scripted/loopback provision+meal, exact frozen input checks, matrix iteration/resume, false beneficiary/censored checks and active scheduler cancellation. It does not contact the owner backend. Existing SQLite fixture needs the normal test SQLite runtime. No shared `tests/Program.cs` registration change.

## Freeze and inspect before live inference

Use the **current explicit private named-model setup export**, not the December 5 export, public model defaults or a fallback. Pass the corresponding current world-defaults JSON if evaluating owner personality defaults. `--world-defaults standard` is an explicit opt-in to built-in `WorldSettings` defaults (not a current-owner setting). The named model setup itself has no personality fields. Only personality defaults/per-type personality distributions are taken from the world defaults: geometry, needs, and schedules are deliberately staged and recorded. Never save back to the owner export. Example (PowerShell; replace paths):

```powershell
$tool = 'tools/hall-acceptance/bin/Debug/net11.0/Fronglet.Tests.dll'
$setup = 'C:\private\current-named-setup.json'
$defaults = 'C:\private\current-world-defaults.json'
$out = 'C:\private\hall-matrix-01'
dotnet $tool prepare --setup $setup --world-defaults $defaults --out $out --seeds 4317,4318,4319 --cases staged,ordinary,self-care,depleted-arrival --wall 120 --sim 90 --trace-capacity 65536
```

`prepare` does not contact the backend. It records all planned cases, freezes actual snapshot bytes and pre-run schedules, then writes an immutable input fingerprint. A seed with no suitable clearing/valid hall or a failed fixture is recorded as failed, not replaced with a successful seed. `run` with the same arguments combines preparation and evaluation; choose a NEW empty directory. Maximum eight distinct positive seeds and four distinct cases (32 trials), wall 30–300 s, sim 15–300 s, trace capacity 1–65,536. Actual wall time includes trace/runner overhead and backend cleanup is separate; this is not a throughput experiment.

Cohorts:

- `staged`: explicit generosity=1, greed=0; shared seeded prelude uses the existing hall-construction fixture and two finite mushroom portions.
- `ordinary`: same seeded construction prelude and identities for that seed, no generosity/greed overwrite; traits use `Personality.FromIdentity` and selected type defaults. Both use three staged residents, starting hunger 20/50/20, energy 100, delayed social schedule. Ordinary **personality** is not a fully natural ecology. Differences are not matched intervention effects.
- `self-care`: ordinary traits, actor 0 carries one actual portion moved from the existing source and starts hungry (90); no forced measured action. Valid alternatives are legitimate, not refusal.
- `depleted-arrival`: pre-run real transfer, scripted captured meal goal/Apply, and pre-run withdrawal; existing saved trip starts depleted, with no measured request ID. This is a mechanical control, not a voluntary donation. The live trajectory may still produce other choices. No prelude deposits count as measured evidence.

All initialization is before measurement. New world construction uses real requested seed, but GUIDs are not seeded by the engine; exact replay uses frozen bytes, **not regenerating by seed**. Model seed is requested using the existing evaluation hook; provider support is unverified. Inspect `*.frozen.json` (private), `manifest.json`, and `summary.*`. The recorded snapshot is restored before each measurement, with explicit NextDecision values restored as well; engine restore normalizes transient state as usual.

Run frozen trace parity mechanically (scripted choices, no backend, up to 90 simulated seconds):

```powershell
dotnet $tool parity $out '000-staged-4317'
```

Only after mock acceptance, exact owner-model availability and adequate current headroom are verified by Sam, run:

```powershell
dotnet $tool resume --setup $setup --world-defaults $defaults --out $out --seeds 4317,4318,4319 --cases staged,ordinary,self-care,depleted-arrival --wall 120 --sim 90 --trace-capacity 65536
```

Resume requires identical plan, complete setup content/revision, world defaults, assembly implementation IDs, snapshot hashes and terminal result hashes. Observed backend resource/context/slots/transport/ownership must match the first observed binding fingerprint; owned alias nonce is excluded, borrowed identity retained. Unknown backend metrics remain unknown, and the fingerprint cannot establish unexposed server settings. Per-trial work lock, exact selected setup, original ownership loading/draining/release, borrowed-inventory preservation, and cleanup confirmation are reused. Do not unload unrelated models to make room. Cancel with Ctrl+C; completed trials remain completed; interrupted active trial is terminal cancelled/failed, not retried. Resume only untouched planned rows after verified cleanup. An abrupt running-state interruption is marked failed and blocks resume until a new explicit run after manual backend review. Failed fixture rows and zero-opportunity runs stay in the manifest. Do not repeatedly seed/search until a success appears.

```powershell
dotnet $tool report $out
dotnet $tool order $out
```

`summary.json` and `summary.md` provide per-trial reason counts. `report` reads and validates the stored hashes and prints the compact record. Each result stream is private and bounded by trial duration, bounded trace rows/text and result size check (256 MiB acceptance cap); a crash can lose buffered traces before final write. No rows from an interrupted or overflowed trace are used to assert absence of events. Store no raw prompts/profiles in Git; use a private path outside the repo or ignored `work/` (not `work/` itself). The runner rejects outputs under tracked checkout paths and directory reparse points. It does not encrypt private artifacts.

## Later matched A/B (no policy candidate supplied in this package)

`order` emits the exact frozen trial IDs, hashes and alternating AB/BA sequence. For each frozen input, build A and B in their separate reviewed worktrees with this evaluator API, use the same named setup, and execute each arm exactly once in the emitted order, with **new** private directories. For example, for the first AB pair:

```powershell
dotnet $controlTool replay --source $out --trial '000-staged-4317' --arm A --setup $setup --out 'C:\private\pair-000-A'
dotnet $candidateTool replay --source $out --trial '000-staged-4317' --arm B --setup $setup --out 'C:\private\pair-000-B'
```

Next pair runs B then A. Replay copies identical bytes and preserves source run ID/trial/hash, seed and limits; if source has observed bindings, those must match. Compare both arm manifests, binding hashes, cleanup and completion. If source has no binding evidence, the two observed binding fingerprints must be compared before claiming matched hardware/settings. Do not rerun failed/cancelled arms or interpret different personalities as a treatment contrast. Arm labels alone do not prove implementations differ; compare actual build IDs/source commits. No candidate/policy change in this return. The parity command verifies diagnostic neutrality with scripted decisions, not live model repeatability.

## Reporting contracts

Reason counts deliberately have different denominators: per actor/hall sampled stock/gates, per actor queue observations, per captured hall offer admission, per admitted request/offer exposure and response, and physical/event counts. They are not percentages of willingness. No-stock, no observed capture, pending/not due/protected work, scheduler not-admitted, transport/validation failure, stale/invalid response, alternative choice, interrupted/depleted arrival and finite meal debit stay separate. Provision offer absence is **unknown gate reason** because production does not instrument the underlying provision predicate; no inferred generosity refusal. Unobserved queue pass is not a refusal. Prompt label and schema enum must actually appear in the dispatched validated attempt before a model-selected chain is verified. Token counters with missing telemetry remain unknown/subtotals, not zero totals.

Strict physical beneficiary: positive actual food deposit from a known donor, later positive actual hall meal for same hall/kind, eater never deposited any actual food in this trial. Order is trace sequence, not merely equal timestamps. A stronger observed chain requires a validated applied provision choice with observed start/completion and finite deposit, and a validated applied meal choice linked to the physical debit. No extra inference or eligibility probes. This is observed matching-kind transaction evidence, not unique portion provenance (other withdrawal paths aren't traced individually). Complete trace, completed trial and global food conservation are required in compact output. Partial counts are observed lower bounds; missing verified choice evidence leaves the physical beneficiary unverified, not unwilling. No adoption, natural dialogue, efficiency or capacity claim from these tests.
