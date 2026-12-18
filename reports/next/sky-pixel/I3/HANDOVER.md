# I3 · field-note tiles and symbols
**gpt-6.2-astra / max · supervised by R2.** Base `b1f6d349`; feature commit `6a635eb`. The lane consumes I1’s frozen SkyPalette and PixelSkin. See `fixture-receipts.json` for exactly which I1/F2 sources the real pre-integration captures use. Sam’s supplied original Windows 960×640 icon plate is the prior baseline, not a new run.

**What changed.** Inventory and action tiles now use native stepped sky/cloud/paper surfaces, dark primary/secondary type, a dedicated quantity header and an original check seal for an equipped or selected item. Selection and keyboard focus are independent. Screen-reader facing name/description, tooltip text including quantity/∞, focusability, real item/building mappings, all 29 aliases and one shared fallback remain. The portrait uses paper instead of a dark tile; creature anatomy is untouched. Compact/normal item minimum heights are 116/132 logical pixels; short or two-line names get a separate 50px band at 16px type. The four-column inventory keeps its normal width. Unlimited offers and personally held items still use their original game entry points.

**Original art decision.** No pixel of the editable 16px masks, PNG atlas, baked glyph C# or alias map changed. The single low-contrast accessibility toe is one pixel at (11,15), not a hole in the boot/body silhouette. R2 measured 3,083 out of 3,084 edge pixels at ≥3:1 on all four light backgrounds. Sorted artwork/hash details are in `source-audit.json`. Without hue, apple versus mushroom differ at 38 alpha positions, raw versus cooked fish at 67 and knife versus weapon at 40. An apple has a leaf/dimple rather than a cap+stem; the uncooked fish retains its tail while cooked fish sits in a bowl; a knife has an exposed blade whereas the general weapon is a broad club. These are geometry observations, not a user recognition study. `SOURCE-PLATE.png` is a labeled atlas comparison, **not** a game capture.

**Tested.** Actual Godot Mono 4.7.2 / .NET 11.0.101, Linux X11, software llvmpipe Compatibility. Two native physical-grid plates at 960×640 and 1440×900 each matched 145,408 independently derived sprite pixels exactly (four 1× surfaces + cream/paper at 2×). On both, seven extra framebuffer checks detected the focused house’s brackets, selected town hall and equipped axe checks, readable disabled future tile, ordinary count and name. Removing only the equipped seal in a disposable copy made exactly that check fail. Real project-stretch view also captured at 960×600 in the 960×640 client; no rescaling/padding. At 1440×900 it was pixel-identical to the physical-grid arm. The instrumented assembly exercised 71 regions, 29 alias targets, 13 live ItemCatalog mappings, four buildings and 1,000 unknown inputs, actual widget labels/wrap/focus/tooltip updates and future-ID state. Build clean. Pure source checks: 5/5 icon tests, usage inventory passed. The two independent headless structural layout arms are additional non-pixel evidence only. No native Windows/GPU, FPS, physical speaker or screen-reader claim.

**Self-review and repairs.** An early count row overlapped the picture by a pixel with the measured native font minimum; reserved a full header, then positioned the image below it. A two-line name now has room for the engine-measured line heights plus spacing. The fixture originally inherited the 64×64 dummy display in headless mode; it now explicitly lays controls out at the requested size and labels those results *structural*, not screenshots. The separate true X11 runs verified both pixel grids and the actual project stretch. At 960, ‘cooked fish’ and ‘fishing rod’ wrap cleanly; 120 and ∞ both fit. At 1440, both names fit on one line in the wider fixture. No Windows-native finding is borrowed from Sam's previous run.

## Reproduce from a disposable integrated tree
Use the official 4.7.2 .NET Godot binary and .NET 11, public committed defaults only. From the project root (substitute your temporary output folder):
```sh
python -B tools/pixel-icon-kit/bake.py --check
python -B tools/pixel-icon-kit/inventory.py --check
python -B -m unittest discover -s tests/next/pixel-icons -v
python -B reports/next/sky-pixel/I3/check_art.py
"$GODOT" --headless --path . --editor --import
dotnet build Fronglet.csproj "-p:CustomAfterMicrosoftCommonTargets=$PWD/tools/pixel-icon-kit/Proof.targets"
for s in 960x640 1440x900; do
  "$GODOT" --headless --path . res://tools/pixel-icon-kit/NativeIconProof.tscn -- --icons-structure-only --icons-layout="$s"
  "$GODOT" --path . --rendering-method gl_compatibility --audio-driver Dummy --resolution "$s" res://tools/pixel-icon-kit/NativeIconProof.tscn -- "--icons-output=$TMP/plate-$s.png"
  "$GODOT" --path . --rendering-method gl_compatibility --audio-driver Dummy --resolution "$s" res://tools/pixel-icon-kit/NativeIconProof.tscn -- "--icons-output=$TMP/game-scale-$s.png" --icons-game-scale
done
python -B tools/pixel-icon-kit/audit_plate.py "$TMP/plate-960x640.png" "$TMP/plate-1440x900.png"
```
Only the physical-grid (not project-stretch) arm is a fixed-coordinate pixel comparator. Pillow is for offline audit only. Restore the ordinary build afterward; do not ship the instrumented assembly. Global review should rerun on the actual final tree, including F1’s cross-compressor controls and checking the usage manifest after other source edits.
