# Reproduce the pixel icon checks

All art is original and editable under `assets/gui/icons`. Generating and inspecting the catalogue does not start a model or backend. Run these from the root of the supplied checkout:

```sh
python -B tools/pixel-icon-kit/bake.py --check
python -B tools/pixel-icon-kit/inventory.py
python -B -m unittest discover -s tests/next/pixel-icons -v
```

`inventory.py --write` refreshes the source-backed usage map after a reviewed caller change. It lists dynamic call expressions separately. Missing literal/known producer keys fail; this scanner is not a full C# data-flow analyzer.

For runtime validation use the repository's Godot .NET **4.7.2**, .NET **11** and a disposable copy. The production project excludes C# files under tools. The fixture target adds its own script only for the test build. Example for PowerShell, with the correct Godot executable already in `$G`:

```powershell
$proof = (Resolve-Path tools/pixel-icon-kit/Proof.targets).Path
& $G --headless --path . --editor --import
dotnet build Fronglet.csproj "-p:CustomAfterMicrosoftCommonTargets=$proof"
$p960 = Join-Path $env:TEMP "fronglet-icons-960.png"
$p1440 = Join-Path $env:TEMP "fronglet-icons-1440.png"
& $G --path . --rendering-method gl_compatibility --audio-driver Dummy --resolution 960x640 res://tools/pixel-icon-kit/NativeIconProof.tscn -- "--icons-output=$p960"
& $G --path . --rendering-method gl_compatibility --audio-driver Dummy --resolution 1440x900 res://tools/pixel-icon-kit/NativeIconProof.tscn -- "--icons-output=$p1440"
python -B tools/pixel-icon-kit/audit_plate.py $p960 $p1440
```

A two-color panel pairs every symbol at its actual 1× grid against dark pine and cream, then at 2×; below are real ItemTile and ActionTile nodes, including full labels, counts, equipped marker, keyboard focusability and accessible names. The fixture disables viewport scaling so these are physical-pixel checks. The auditor requires Pillow **for the test only**. Finally rebuild normally, without the extra target (a clean disposable checkout is simplest). The game's normal `-- --capture-icons` mock fixture also exercises actual UI placement; its 960×640 window has 960×600 content inside letterboxing, unlike the physical pixel-plate test. This is placement evidence, not a performance or cognition benchmark.
