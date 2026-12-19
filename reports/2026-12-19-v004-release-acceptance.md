# Fronglet v0.04 — Windows prototype release acceptance

2026-12-19. Direct llama.cpp is the first-run route for real cognition. Explicit legacy Bionic, exact per-world profiles and Thinking settings remain supported. The canonical source folder is `Documents\Fronglet`; the separate Windows export starts with `Fronglet.exe` and bundles its .NET runtime. Models and llama.cpp are separate trusted local inputs. This is an experimental prototype release, not a population or dialogue-quality guarantee.

## Provenance

- Original candidate: `d529180e8cfff95509385c3b0a2c2685637fcfdf`, tree `19bba4867a219b0bbd5583f46fd462e3836977ae`. [Previous actual Windows acceptance](2026-12-19-v004-windows-review.md) remains the source of the full regression, lifecycle, preview and endurance measurements.
- Repair: `22423ed3fffeb951c29544312ec68c99d7a27d15`, tree `909c7fb319bcab18c8a46556cab2705f0ce57235`. Incoming ZIP SHA256 `a72c2304dcdd62c7a60c43e7490f1a0aecde4f95a3b073d3a4eeadccfa1a1ae1`; all 93 payload hashes, CRCs, eleven ordered commit/tree identities and 25 fallback paths verified. Repair scope is tests, tooling and documentation, not game C# or assets.
- Integration merge: `0fdfc3ca3dd31813c542e907693213fad0d92807`. All runtime, asset and public configuration inputs match the tested repair. All 64 delivered authored commits are retained. The final release adds these acceptance documents; the sealed binary manifest continues to identify its actual build source above, rather than a later unbuilt commit.
- Windows ZIP: `Fronglet-v0.04-Windows-x64.zip`, **84,872,031 bytes**, SHA256 **`2a224d8a69a577095d4ba9e202e8e45308b2cb6a9c222c74793697f40f49c81e`**. Every managed DLL, native executable, runtime/config/license payload is byte-identical to the previously tested candidate. The PCK differs only in the two exported scene resources; both are exercised below. The package is unsigned.

## Fresh Windows repair checks

| Check | Observed result |
| --- | --- |
| Unmodified repaired `package.py smoke` | PASS: exported resource diagnostic, lazy offline hub and both 14-stage GUI routes; normal Main restored and actual test user path verified before Main |
| Native frames | 1440×900 and requested 960×640; the latter correctly renders a 960×600 viewport. No rescaling or full-window claim |
| Actual exported-game real models | PASS via an additional declared in-memory test route: both represented profiles return accepted decisions; owned cleanup reports `released`. This is separate from the unchanged four-route driver |
| Guarded source copied saves | PASS: populated two-actor and actorless timer-only copies, first automatic checkpoints, native close, prior backup and unchanged source bytes; both owned user directory and temporary project removed |
| Focused Python suites | 84 passes, 3 explicit skips across six suites (87 discovered); separate original suite counts are not added |
| Canonical source build | PASS: zero warnings and zero errors, 25.52 seconds; no personal world opened |
| Owner state | All seven protected config hashes preserved; the same three owner working overrides remain uncommitted. No personal save or model recipe published |

The first copied-save attempt passed its functional assertions but failed temporary-project cleanup because the Windows shared Roslyn compiler retained an analyzer DLL. Its failure receipt is retained. The unchanged helper passes with process-local `UseSharedCompilation=false`; this setting is now in the source test runbook. No shared compiler process was killed and no test assertion was removed. Source tests use the installed .NET 11.0.100 SDK/runtime 11.0.0; the exported game carries runtime 11.0.1 and does not contain a compiler.

## Prior runtime evidence retained, not rerun

The runtime DLLs are identical to the already tested candidate. Its full Windows suite passed **1,195 core checks** and native engine/input/audio/UI/save/rollback/exit checks. Five real owned-world cycles, fixture-owned borrowed-service preservation and an audible no-world preview passed. The **1,800-second rendered direct-model decision window after 60 seconds warmup** recorded 1,202 native generation POSTs and 1,202 applied decisions, no rejections/retries, both actors alive, no queue growth, a 0.316 MiB/min private-memory slope and 8 ms p95 engine-loop time. Input/output usage was 219,058 / 14,637 tokens; reasoning was unavailable. The workload recorded **zero accepted speech** and therefore does not measure conversation quality or cost per delivered speech reply. A separate short actual-model HD2D diagnostic passed. These remain prior measurements with their original exact provenance, not a fresh 30-minute test of this tooling return.

## Remaining limits

No fresh Windows VM/account certification, physical-speaker certification, exhaustive DPI/accessibility result, sustained large-population/Thinking preset or leak-free guarantee. Engine graphics allocations exclude external models and device-wide VRAM. Small-model repetition, natural voluntary hall provisioning and autonomous long-term town life remain unfinished. Original rendering remains the default; HD2D, landscape and evaluation-only gameplay policies keep their explicit gates. Terrain-v3 saves have no downgrade guarantee. Use copied worlds when comparing releases. v0.03.7 and existing personal settings are preserved.

## Reproduce

From the exact repair source with the complete matching tools, run the focused Python suites under `tests/next/v004/{a4,a6-repair,review-b4-repair,review-b6-repair,a5,a6}` using `python -B -m unittest discover -s <suite>`.

```powershell
python -B tools/package-windows/package.py smoke --package <fresh-extraction> --out <new-evidence-dir> --expect-commit 22423ed3fffeb951c29544312ec68c99d7a27d15 --expect-tree 909c7fb319bcab18c8a46556cab2705f0ce57235
$env:UseSharedCompilation = 'false'
python -B tools/v004/a6/native-save.py --godot <matching-console-editor> --scratch <short-owned-parent> --out <new-evidence-dir>
./tools/Run-Fronglet.ps1 -BuildOnly
```

Use the [Windows build runbook](../docs/WINDOWS_DISTRIBUTION.md) and [copied-save isolation contract](../docs/V004_COMPATIBILITY.md). Arbitrary real-mode commands are not covered by the mock fixture guard. Raw models, paths, prompts, worlds and process logs remain private. Public receipts and images below contain only controlled fixtures.

![Actual exported v0.04 menu at 1440×900](visuals/overhaul/2026-12-19-v004-release/menu-1440.png)

![Actual exported pause menu in the 960×600 game viewport](visuals/overhaul/2026-12-19-v004-release/pause-960.png)

[Public acceptance receipt](validation/2026-12-19-v004-release/receipt.json) · [Player startup](../docs/RELEASE_V004.md)
