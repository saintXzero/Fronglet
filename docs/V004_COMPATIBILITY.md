# v0.04: testing a copy, not a player's worlds

The active game keeps per-world profiles and three previous SQLite checkpoints. A named portable setup contains **editable guidance and logical profiles**; review it before sharing. Machine bindings (executable/GGUF paths, pins and session aliases) are intentionally not portable. A different PC must review its own bindings against the same logical profiles. Legacy schemas 1 and 2 use the old terrain algorithm; a schema-3 save can use terrain algorithm 2. No downgrade guarantee is made for terrain 3.

From the candidate source root:

```powershell
dotnet run -c Release --project tools/v004/a6/Compatibility.csproj -- --check
```

This probe accepts **no world path**. It builds disposable, deliberately different Ground/Sun profiles, preserves nondefault guidance, Thinking, both token budgets, sampling and identity, creates a version-1 machine recipe, resolves its clones without starting any process and moves a portable named setup across fresh stores. It copies SQLite fixtures for save schemas 1, 2 and 3, imports them twice, checks source bytes, memory/actor IDs, exact plots and shoreline samples, then exercises three backups, rollback, unsaved roll-forward, rejected saves and a no-world mock preview with speaker-specific summaries. Raw SQLite payloads (including unmanaged JSON properties) and the portable JSON are audited. Mutated fixtures must be rejected; the receipt reports the number of deliberate negatives separately from assertions. The probe never inspects the actual user configuration or calls a model.

For the native **Continue → timed autosave → WM-close/checkpoint** route, build/import matching source first; pass the actual Godot executable:

```powershell
dotnet build -c Release tools/v004/a6/Compatibility.csproj
dotnet build Fronglet.csproj
& $Godot --headless --path . --editor --import
python -B tools/v004/a6/native-save.py --godot "$Godot"
```

The runner creates a new application-data sandbox, transfers only a generated synthetic save, and checks Godot's **resolved** user directory before opening the main scene. An unsuitable platform configuration fails closed. It waits for a new SQLite checkpoint with the game running and no explicit save request, then delivers the native close notification, checks later persisted time and verifies the previous autosave is a rollback point. This is a mock run of the actual headless game, not a rendered frame, model or exported-package test. Distinct from that path, the existing `--p6-menu-smoke --p6-keyboard-review` exercises *manual* checkpoint, failed save/exit without discarding the live world, retry and rollback; `--creation-hub-preview-check` uses the real draft UI. The release regression runner must use isolated user settings when invoking existing smoke flags.

On Linux, this implementation targets the Windows SQLite P/Invoke name. If running source checks against the system SQLite ABI, map **only within the disposable test environment** and record that fact. This does not certify Windows SQLite, the OS runtime, speakers or export. Do not install a substitute DLL into a Windows game.
