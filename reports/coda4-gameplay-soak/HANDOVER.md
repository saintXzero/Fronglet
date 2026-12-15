# Coda 4 → Sam — gameplay soak candidate

Baseline `83c8407b60e052c44be5c4066763b44d70488a16`, tree `4705e9d5b84193d16e75b1b5d80ae0eb653374d8`, v0.03.6. Source commits separate the passive provider observation from the standalone runner. All additions are inside the three owned path prefixes. No changes to shared project files, game version, core simulation, backend policy, profile defaults, saves, rendering or other Coda assignments.

## Review order

1. `src/Inference/GameplaySoakTelemetry.cs`: passive locked counts; no provider call or mutation.
2. `tools/gameplay-soak/{Program,Window,ProcessObservation}.cs`: explicit live selection, preflight and lease lifecycle, moving world, measurement phases and periodic records.
3. `tools/gameplay-soak/{FixtureTransport,SelfTests}.cs`: deterministic synthetic checks, including staged pair/group sessions, weighted scheduler and actor limits, cancellation/blocked drains, separate borrowed/partial-load ownership fixtures, repeated mock and in-process HTTP cycles, bounded metric overflow, report and selected checkpoint parity.
4. `tools/gameplay-soak/README.md`: commands, argument contract, report semantics, caveats; `schema-v1.json` is the record envelope; the sample is illustrative only.

## Actual validation in Coda environment

- `python bootstrap_source.py`: exact baseline and shallow sparse tree confirmed; 320 supplied files materialized, 2193 historical/report blobs omitted, no remote contacted.
- `git diff --check 83c8407b60e052c44be5c4066763b44d70488a16 HEAD`: PASS for implementation commits; repeat for complete handback.
- Python `jsonschema` validation of every line in the illustrative report against `schema-v1.json`: PASS, 2 records. This is format validation, not a measured run.
- `dotnet --info`: unavailable (`dotnet: command not found`).
- `dotnet build tools/gameplay-soak/GameplaySoak.csproj -c Release`: BLOCKED by missing dotnet.
- `dotnet run --project tools/gameplay-soak/GameplaySoak.csproj -c Release -- self-test`: BLOCKED by missing dotnet.
- No dotnet/csc/mcs/Godot/nvidia-smi binaries located; no runtime, live backend or hardware measurements were made. Source candidate is uncompiled. Patch replay and fallback verification are recorded in the return ZIP's validation log.

## Sam acceptance sequence

Run from the canonical repo after patch review and integration, on the proper .NET 11 environment:

```powershell
dotnet build tools/gameplay-soak/GameplaySoak.csproj -c Release
dotnet run --project tools/gameplay-soak/GameplaySoak.csproj -c Release -- self-test
dotnet run --project tools/gameplay-soak/GameplaySoak.csproj -c Release -- mock work/soak-mock.jsonl 2 2 30 5 2 4317
dotnet run --project tools/gameplay-soak/GameplaySoak.csproj -c Release -- loopback work/soak-loopback.jsonl 3 3 60 10 2 4317
```

Also rerun the canonical Core/game/test builds and relevant backend stability checks. If build/tests expose integration errors, repair as a distinct commit. For cancellation, repeat loopback with a fresh report filename and Ctrl+C while active. Review report accounting, pending IDs, footer and cleanup. Validate each actual JSONL row against the schema (illustrative sample validation alone is insufficient). Use the explicit live command shapes in the tool README only when owner-authorized and the workload lock is clear; use disposable private settings/snapshot, then check exact settings, inventory, lease receipts, drain and time boundaries. Only after a successful smoke progress to 30–120-minute endurance, real 40-actor and separate native graphics+inference acceptance. Do not retry unresolved releases or assume a blocked drain is safe to unload.

## Limitations / review decisions

- In-process HTTP fixture is not a network/server performance test. Separate scheduler/lease fixtures do not prove the integrated live partial-preparation path; that gate remains pending.
- Actual live pair/group/summary/planning evidence is conditional on natural behavior and selected settings. An absent event is not a pass. No interventions during live measurements.
- Completion-phase attribution and boundary censoring are explicit; active-at-boundary attempts cannot supply completed traces. Delivered-line totals are sampled lower bounds. Percentiles become unavailable on bounded-buffer overflow; token coverage/missing counts are explicit. A few retained-state observations are approximate or selected parity only, not full persistent-state equivalence or leak proof.
- Headless fixed-step test excludes rendering. GPU observations, if available later, are device-wide, not proof of graphics VRAM or concurrent predictions. No safe population, hardware recommendation, or performance claim.
- Existing loader preflight can probe before reporting a profile/slot mismatch; runner validates and refuses the measurement, does not alter budgets or substitute a model. Unknown server observations are not proof of exact effective settings. Client drain does not prove server-side cancellation.
- No owner server, save, private profile or current GPU state was accessed. No live gate is closed by this handback.
