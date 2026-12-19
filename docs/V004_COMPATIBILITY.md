# v0.04: testing a copy, not a player's worlds

The active game keeps per-world profiles and three previous SQLite checkpoints. A named portable setup contains **editable guidance and logical profiles**; review it before sharing. Machine bindings (executable/GGUF paths, pins and session aliases) are intentionally not portable. A different PC must review its own bindings against the same logical profiles. Legacy schemas 1 and 2 use the old terrain algorithm; a schema-3 save can use terrain algorithm 2. No downgrade guarantee is made for terrain 3.

From the candidate source root:

```powershell
dotnet run -c Release --project tools/v004/a6/Compatibility.csproj -- --check
```

This probe accepts **no world path**. It builds disposable, deliberately different Ground/Sun profiles, preserves nondefault guidance, Thinking, both token budgets, sampling and identity, creates a version-1 machine recipe, resolves its clones without starting any process and moves a portable named setup across fresh stores. It copies SQLite fixtures for save schemas 1, 2 and 3, imports them twice, checks source bytes, memory/actor IDs, exact plots and shoreline samples, then exercises three backups, rollback, unsaved roll-forward, rejected saves and a no-world mock preview with speaker-specific summaries. Raw SQLite payloads (including unmanaged JSON properties) and the portable JSON are audited. Mutated fixtures must be rejected; the receipt reports the number of deliberate negatives separately from assertions. The probe never inspects the actual user configuration or calls a model.

### Run the actual copied-save fixture

Use the complete matching Godot 4.7.2 .NET source editor (prefer the console executable on Windows), Git, .NET SDK 11.0.101 and Python 3.10+. Start from the committed candidate, not an installed export. Set `$Godot` to the editor path. Use a short existing scratch parent to avoid Windows SQLite path limits, and a new output directory outside the checkout:

```powershell
# Prevent the Windows compiler server from retaining a temporary analyzer DLL.
$env:UseSharedCompilation = 'false'

# Standalone: copied saves only (builds/imports its own disposable project).
python -B tools/v004/a6/native-save.py --godot "$Godot" --scratch 'C:\fg' --out 'C:\fg\save-evidence'

# Full guarded native source suite, including both copied saves.
python -B coordination/v004/validate.py native --godot "$Godot" --scratch 'C:\fg' --out 'C:\fg\native-evidence'
```

The runner stages only committed project inputs and the six shipped config blobs. It ignores local `override.cfg`, the untracked model settings file, caches and working config changes. Only the disposable project gets a custom Godot user directory and a different fallback name; it has no default Main scene or autoload. It does not derive isolation from `APPDATA`. A path-only engine probe checks `OS.get_user_data_dir()` before fixture creation. Each native launch then verifies the actual path and its exclusive marker **in that engine process** before loading Main. Starts with bad routing, missing markers or changed staged settings fail closed. Concurrent runs use distinct copies and appdata directories rather than editing the same settings. The legacy `--disposable-windows-account` option still works; Windows `validate.py real` and `export` still require it. Arbitrary live commands are not covered by the native mock guard.

The app opens each generated **copy** via Continue, with no explicit save request before the first automatic checkpoint. The populated arm preserves both actors and profiles. A separate actorless copied world keeps the same timer settings and proves the timer rather than revision coalescing: the first checkpoint arrives at the configured interval with the gameplay revision unchanged. In both arms the runner sends the actual WM-close notification, verifies later persisted progress and the previous autosave as a rollback point, and checks the untouched synthetic input bytes. No player database is accepted as input. The full suite separately retains manual save, failed save/exit, retry, rollback and the no-world draft preview.

On failure or cancellation, `receipt.json` in the requested output keeps stage exits, marker status, safe diagnostic categories and cleanup status; it contains no raw logs, account paths, worlds or prompts. The temporary project and proven-owned Godot test directory are removed; the runner refuses to remove any redirected or unclaimed directory. Treat a cleanup refusal as a failed test, not permission to delete other data. This fixture exercises the actual source game headlessly with mock cognition. It does not certify rendered frames, installed exports, speakers or real models.

On Linux, this implementation targets the Windows SQLite P/Invoke name. If running source checks against the system SQLite ABI, map **only within the disposable test environment** and record that fact. This does not certify Windows SQLite, the OS runtime, speakers or export. Do not install a substitute DLL into a Windows game.
