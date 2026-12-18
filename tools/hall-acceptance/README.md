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

## Known-hall matched policy experiment (default off)

The internal candidate records only personally seen/physically visited hall
locations. The existing sight cone, hunger/commitment/scheduler gates and visible
stock meal option are unchanged. When no visible stocked meal is available, a
hungry actor may choose a conditional remembered-location check; stock is unknown
until actual arrival. At most eight remembered halls per actor, 120 simulated
seconds of freshness, radius at most twice existing vision, and a 25-second
per-hall cooldown following a selected check/release are provisional bounds.
A selected trip pins its evidence, uses the existing settlement goal/route, and
may fail if unreachable, moved, absent, depleted or no longer hungry. There is no
remote reservation or food creation. Carried-food/self-care and alternatives
remain available. Neither the candidate flag nor an inferred food-stock value
is a saved preference. An already selected check can finish on a v3 restore.

Run the matched matrix **in a new private directory**, starting with ordinary
personality cases (multiple prespecified seeds, not selection after outcomes):

    $out = 'C:/private/hall-known-matched-01'
    dotnet $tool prepare --matrix matched --setup $setup --world-defaults $defaults --out $out --seeds 4317,4318,4319,4320 --cases ordinary,self-care --wall 120 --sim 60 --trace-capacity 65536
    dotnet $tool order $out
    dotnet $tool report $out
    # Only after standalone/core acceptance, actual owner setup availability and headroom:
    dotnet $tool resume --matrix matched --setup $setup --world-defaults $defaults --out $out --seeds 4317,4318,4319,4320 --cases ordinary,self-care --wall 120 --sim 60 --trace-capacity 65536

Each seed/case freezes exactly once. Both arms have byte-identical frozen
snapshots, IDs, resources, traits, decision schedules, model seed and initial
personal hall locations (observed/visited in the staged prelude at the exact
frozen positions/facings, not derived from HomeId). Both arms use the same
build, exact setup and observed binding fingerprint. The control ignores saved
hall knowledge during measurement; the candidate uses and refreshes it. Variant
is bound to the planned trial and fingerprint, not inferred from an arbitrary
arm name. Matched ordering alternates control→candidate and candidate→control.
Maximum 32 pairs / 64 trials; select a small prespecified subset first. The same
resume constraints apply, including no repeat of completed or interrupted arms.
A preparation failure vetoes both arms; partial, nonconserved or missing-binding
pairs cannot establish a contrast. Inspect the logged variant and initial
restored/knowledge hashes; absence of a meal is not unwillingness or adoption.
There are no private model quality results in the implementation return.

The default --matrix canonical retains single control cohorts for historical
comparison. Manifest format is now v2: use the earlier tool for older v1
manifests, never resume them under a new implementation. The existing replay
command remains available for **canonical** v2 frozen sources with legacy A/B
labels; those labels alone do not enable a policy. Matched directories already
contain the two arms and are not eligible for legacy replay. The parity command
takes the exact trial ID from order and compares trace-on/off within that same
variant, not control versus candidate.

## Reporting contracts

Reason counts deliberately have different denominators: per actor/hall sampled stock/gates, per actor queue observations, per captured hall offer admission, per admitted request/offer exposure and response, and physical/event counts. They are not percentages of willingness. Visible stocked offers and remembered-location/unknown-stock checks are separate. No-stock, remembered expiry/cooldown/range, no observed capture, pending/not due/protected work, scheduler not-admitted, transport/validation failure, stale/invalid response, validated dispatched alternative, blocked travel, absent/moved/depleted arrival and finite meal debit stay separate. Provision offer absence is **unknown gate reason** because production does not instrument the underlying provision predicate; no inferred generosity refusal. Unobserved queue pass is not a refusal. Prompt label and schema enum must actually appear in the dispatched validated attempt before a model-selected chain is verified. Token counters with missing telemetry remain unknown/subtotals, not zero totals.

Strict physical beneficiary: positive actual food deposit from a known donor, later positive actual hall meal for same hall/kind, eater never deposited any actual food in this trial. Order is trace sequence, not merely equal timestamps. The count of actual noncontributor meal debits is separately reported; it does not by itself establish an earlier donation. A stronger observed chain requires a validated applied provision choice with observed start/completion and finite deposit, and a validated applied meal choice linked to the physical debit. No extra inference or eligibility probes. This is observed matching-kind transaction evidence, not unique portion provenance (other withdrawal paths aren't traced individually). Complete trace, completed trial and global food conservation are required in compact output. Partial counts are observed lower bounds; missing verified choice evidence leaves the physical beneficiary unverified, not unwilling. No adoption, natural dialogue, efficiency or capacity claim from these tests.

## Daily life: carried surplus, separate opt-in arm

Use `--matrix daily` to compare the existing remembered-hall policy alone against
that same policy plus a conditional delivery from a Frong's own pack. This matrix
does **not** pre-seed personal hall sightings. Both arms share frozen bytes,
schedules, effective model bindings, ordinary alternatives and real stored food.
`carried-surplus` is an explicit opportunity control: before freezing, the
donor collects the two already-existing mushrooms; the hall starts empty. It is
not evidence that actors tend to accumulate food naturally. `ordinary` does
not stage that transfer. Self-care and depleted-arrival retain their meanings.

    dotnet build tools/hall-acceptance/HallAcceptance.csproj -c Release
    $tool = 'tools/hall-acceptance/bin/Release/net11.0/Fronglet.Tests.dll'
    dotnet $tool self-test
    # Use your own existing setup/defaults and a new private run directory.
    dotnet $tool prepare --matrix daily --setup $setup --world-defaults $defaults --out $out --seeds 4317,4318 --cases ordinary,carried-surplus,self-care,depleted-arrival --wall 120 --sim 60 --trace-capacity 65536
    dotnet $tool resume --matrix daily --setup $setup --world-defaults $defaults --out $out --seeds 4317,4318 --cases ordinary,carried-surplus,self-care,depleted-arrival --wall 120 --sim 60 --trace-capacity 65536
    dotnet $tool report $out

The first pair runs daily-control then daily-candidate; the next reverses.
Compare full conserved pairs only. Trace the option `share_spare` in captured,
queued and actually dispatched choices; a validated alternative is not refusal.
The original legacy `offered/selected/accepted` fields still describe *gather*
provisioning. Use the per-action choice and settlement-event tables for parcels:
`daily_parcel_adopted` is not a debit. Only `hall_food_deposited` proves a
transfer; `daily_parcel_delivered` is its matching termination, not a second
transfer. A noncontributor meal requires actual `hall_meal` after deposit.
An empty/depleted hall, no opportunity, or an interrupted trip is not a meal.
Never publish private trial JSONL or profiles; export de-identified aggregates.

## Gameplay-next: a personally witnessed deposit, not a stock notification

Use `--matrix witness` for the split from the two validated daily-life arms.
Both **witness-control** and **witness-candidate** keep the exact finite parcel option and track
the same receipts: a successful positive hall deposit and, for another actor, actual sight of
both the actor and hall *at the instant of transfer*. The control hides the past-food sentence;
the candidate shows it in the existing remembered-hall option for up to 45 simulated seconds.
A sleeping Frong, a listener, or one facing away is not a witness. No dispatch, extra hint about
current stock, priority, change in alternatives, auto-visit, automatic meal or donation results.
Existing hunger, cooldown, physical path and inventory debit rules still decide feasibility.
This is a candidate representation, **not** evidence of adoption.

From the delivered checkout (standalone tests can also exercise the caller-independent part):

    dotnet build tools/hall-acceptance/HallAcceptance.csproj -c Release
    $tool = 'tools/hall-acceptance/bin/Release/net11.0/Fronglet.Tests.dll'
    dotnet $tool self-test
    dotnet $tool witness-wiring-test

`witness-wiring-test` requires the coordinator's actual post-transaction event hook. It
runs the real queue, prompt/schema and transaction code with explicitly scripted HTTP
responses; it fails rather than manually invoking a missing event hook. This is not a model trial.

Before looking at outcomes predeclare seeds/cases. Keep both arms and failures.
Use the same trusted setup export, exact profiles, world defaults, budgets and safe private directory.
The example prespecifies two seeds and two cases (= eight trial rows, not independent samples
within each pair). Providers decide freely; do not retry failed adoption until it looks positive.

    $out = 'C:/private/fronglet-hall-witness-matched-01'
    dotnet $tool prepare --matrix witness --setup $setup --world-defaults $defaults --out $out --seeds 4317,4318 --cases ordinary,carried-surplus --wall 120 --sim 60 --trace-capacity 65536
    dotnet $tool order $out
    # Inspect exact frozen inputs, verify current real runtime and both selected profiles.
    dotnet $tool resume --matrix witness --setup $setup --world-defaults $defaults --out $out --seeds 4317,4318 --cases ordinary,carried-surplus --wall 120 --sim 60 --trace-capacity 65536
    dotnet $tool report $out

The compact result's `reasonCounts.witnessFunnel` separates acquisition,
candidate opportunities, retained options, admitted and exposed requests, validated choices/
alternatives, actual arrivals and noncontributor meal debits. A prior food deposit does not
identify a unique consumed portion. Inspect the existing strict-beneficiary/verified chain and
conservation/torn/censor/cleanup flags before interpreting a pair. With no witnessed opportunity,
no measured contrast is possible; with zero meals, adoption is **not demonstrated**, even
if the scripted gate passes. No raw trial streams, setup exports or saves belong in the return.
