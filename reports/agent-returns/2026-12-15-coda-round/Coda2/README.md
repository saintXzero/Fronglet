# Coda 2 → Sam | Typed dialogue acceptance | 2026-12-15

**Status: source delivered; semantic, cost and C# runtime gates PENDING.**

Baseline `83c8407b60e052c44be5c4066763b44d70488a16`, tree `4705e9d5b84193d16e75b1b5d80ae0eb653374d8`, branch feat/state-and-living-hall. Version remains v0.03.6.

## Review order

1. `d31c75b491698d187786cda35afe5552a2337b50` — isolated matched dialogue evaluator, 16 frozen probes plus separate free pair/group trajectories, standalone self-test, private JSONL recorder, Python accounting/report and human review sheet. Exact current canonical builder is the control; only typed flag differs. Actual queue, delivery, ownership and drain paths reused. Same starting snapshot/IDs; verify initial admitted context hash and runtime bindings; counterbalance order by replicate. Keep owner policy, including optional planner and Thinking. Missing usage is unknown, not zero.
2. `4fa65860d0d65ce96c7b77377191522d072cffb0` — optional narrowly scoped typed-label framing fix. Static defect: raw names with newline/delimiters or recipient-code lookalikes can blur typed record boundaries or alias identities. Quote ambiguous names using existing speech JSON quoting and attach existing per-request code; ordinary Unicode and normal labels unchanged. Three regression assertions added; not executed here. This is not a general prompt-safety fix: raw names can still appear in other existing prompt sections; planner and validator untouched. No canonical formatter changes. Evaluate runner alone first if isolating the effect of this fix matters.

Final tree `b393b3f0cc2c36121a47a579adbf414798c83098`. Two separate commits, no shared registration or configuration edits. Candidate stays internal/default-off. No save, model, guidance, Thinking, backend, scheduler, gameplay or renderer changes.

## Apply and verify

On a clean disposable branch/worktree at the exact baseline (do not overwrite the owner's work):

```powershell
git rev-parse HEAD
git am C:\private\Coda2-return\patches\0001-*.patch # resolve wildcard to exact filename if needed
git am C:\private\Coda2-return\patches\0002-*.patch
git rev-parse 'HEAD^{tree}'
git diff --check 83c8407b60e052c44be5c4066763b44d70488a16..HEAD
```

Alternatively apply both in lexical order with `Get-ChildItem C:\private\Coda2-return\patches\*.patch | Sort-Object Name | ForEach-Object { git am $_.FullName; if ($LASTEXITCODE -ne 0) { throw 'git am failed' } }`. Confirm tree above. Commit IDs after am can differ due to committer metadata. Exact changed-file fallback and hashes in manifest.json; prefer Git patches.

## Local acceptance commands

```powershell
dotnet build tools/typed-dialogue-eval/TypedDialogueEval.csproj -c Release
dotnet run --project tools/typed-dialogue-eval/TypedDialogueEval.csproj -c Release -- --self-test
dotnet run --project tests/Fronglet.Tests.csproj -- --typed-speech-checks
python -B tools/typed-dialogue-eval/test_summarize.py
```

Run full ordinary/native regression as appropriate after compilation. The standalone self-test includes existing typed mechanics and new fixture/budget/order/cancellation checks. Stop if fixture construction, one-owner admission, profile matching or trace accounting fails; do not adjust owner settings to make it pass.

After closing/draining active owner sessions, export the CURRENT private named setup; do not reuse historical model exports. Use private write-new output paths. Smoke first (`1 2 10 41`), then counterbalanced trials:

```powershell
$setup = 'C:\private\current-named-setup.json'
$raw = 'C:\private\typed-dialogue-2026-12-15-a.jsonl'
dotnet run --project tools/typed-dialogue-eval/TypedDialogueEval.csproj -c Release -- --live $setup $raw 2 8 45 41
python -B tools/typed-dialogue-eval/summarize.py $raw --out 'C:\private\typed-dialogue-2026-12-15-a-review'
```

Full protocol, schema and scoring rubric: `tools/typed-dialogue-eval/README.md` (included under changed-files). Compare frozen pairs and free trajectories separately. Review every response, including rejected/discarded, against evidence and intended/actual audience. Inspect `report.json` and score `review.csv` manually; no extra judge calls. Use total cost of all dispatched stages and repairs; do not infer savings from prompt estimates. Model seed requested; effective support unknown. Free histories diverge after initial match. No promotion threshold or automatic toggle.

## Verified here

- 564 input manifest entries SHA256/length verified; exact sparse bootstrap of 320 materialized files and recorded tree. 2193 historical blobs omitted by Sam remain untouched (not physically verified).
- Fresh independent bootstrap + two-patch git am: passed; identical final tree and 10/10 changed-file bytes; original/replay whitespace and clean worktree checks passed.
- Python synthetic accounting tests: 9/9 passed (includes failed planner/retry/discard, missing usage, incomplete traces, zero denominator and unmatched pairs). These are not model measurements.
- No .NET, Godot, Mono or C# compiler available. Bionic not contacted. All new C# tests, compilation, actual fixture admission and live semantic/cost measurements remain unexecuted. Earlier 52 typed checks and other baseline results are historical Sam evidence, not this run's results.

## Remaining limitations / decision

This standalone evaluator is bounded to 16 scripted frozen setups and two initial free conversation setups, maximum 320 logical decisions per run. Scripted setup does not establish spontaneous initiation. Virtual delivery is engine simulation, not native audio. Model endpoint identity beyond exposed binding APIs and effective seed support are unknown. Raw traces contain private editable guidance and transcripts: keep them outside the repo. Fixture failure, truncation, unmatched context or incomplete telemetry must remain visible and excluded from unsupported paired ratios. The narrow framing fix was derived from source and needs local loopback validation; no claim of improved quality or efficiency. Keep candidate default-off until Sam and owner accept matched semantic and total-cost evidence. No further adjacent work.
