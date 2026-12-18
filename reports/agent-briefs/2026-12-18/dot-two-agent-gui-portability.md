# Dot — two small pixel-GUI portability repairs

Use **exactly two external Astra 6.2 agents, Max** (Ultra is owner-authorized if supported; record actual configuration). This is within the owner's GUI-specific2–4-worker exception. No nested/local team, extra judges or model substitution. Substantial GUI work is already integrated and tested; do not rebuild or restyle it. Return one combined ZIP. Keep this round small and have the same two workers review each other's work.

## Evidence and concrete defect

Read BASELINE.json, OWNERSHIP.json, ACCEPTANCE.md and the owned files below; bootstrap exact public source with `python bootstrap_source.py`. All previous returns are already applied. Do not fetch history or replay earlier GUI patches. Current prototype remains v0.03.7, original/Bionic defaults unchanged.

Sam's Windows runtime suite passes:1,100 core checks, three14-stage native GUI routes, theme/resize/menu/audio teardown and actual71-icon plates. Native icon audit compared109,056 pixels per size with zero channel error. The GUI is installed; the icon issue is a developer-tool defect, not broken artwork. A separate fresh-launch font issue is detailed below.

On Windows Python3.14, `zlib.ZLIB_RUNTIME_VERSION` is `1.3.1.zlib-ng`. `python -B tools/pixel-icon-kit/bake.py --check` reports `STALE: field-notes-atlas.png`. `tests/next/pixel-icons/test_icons.py::test_art_identity_and_bakes` fails for that PNG. Existing generator uses `zlib.compress(filtered,9)` and compares the resulting file bytes to the Linux-exported PNG. Both valid streams decode to identical128×144 RGBA pixels, SHA256 `c2c0fe03077c2fc6df0810f34057587ca2c520506c217073c7b71bf663f9a9d8`. The generated managed `FieldNoteGlyphs.cs` remains byte-exact. Read `reports/validation/2026-12-18-pixel-gui/icon-portability-diagnosis.json` and the native audit in evidence/. This diagnosis is verified locally, not a hypothesis.

Do not regenerate the PNG, bless a new expected digest, pin users to one compressor, skip the check or change any art/aliases/runtime code to silence it. Implement a bounded content-based verification for the generated PNG while retaining byte-exact managed-source drift checks. Validate the PNG structure/CRC, declared dimensions/format and exact decoded content; reject corrupt, wrong-sized, mismatched and excessive inputs. This tool only needs to verify its own small RGBA export format; no generic image library/framework is needed. Retain the stdlib-only bake/check path, no new game dependency. Keep the existing valid atlas and editable pixel source byte-for-byte unchanged.

## 01 — Fix the check

Own only `tools/pixel-icon-kit/bake.py`, `tests/next/pixel-icons/test_icons.py`, new `tests/next/pixel-icon-portability/`, `tools/pixel-icon-kit/README.md` and `reports/next/pixel-gui-portability/01/`. Introduce a small shared validation API for --check and the regression fixture so they agree. Preserve the deterministic runtime glyph source and generator output behavior. Check missing/stale managed source as before; permit a different valid compression of identical PNG pixels without hiding actual drift. Add focused relevant tests to the original suite; do not mirror the implementation without negative controls. Self-review available tests and ask02 to verify the evidence. No application/UI/simulation/backend edits.

01 also owns focused negative controls for equivalent compression, changed pixels, dimensions/format, CRC/truncation, excessive input and managed-source drift. Use temporary copies. Do not edit the shipped atlas or source just to test it.

## 02 — Pixel font on a fresh source launch

Own only the font-loading portion of `src/UI/GameUi.cs`, new `tests/next/pixel-font/` and/or `tools/pixel-font-proof/`, `assets/gui/pixel-theme/README.md` and `reports/next/pixel-gui-portability/02/`. Preserve every other GameUi API and styling decision. No font artwork changes.

Verified on the actual Windows1440×900 native window: after the ordinary source launcher builds, but before Godot editor import, `GameUi.LoadReed()` returns the engine fallback because only ResourceLoader.Exists/Load is used. Existing44-assertion `tests/next/pixel-theme/native.gd` reports exactly two failures: bundled Reed font and accented-name fallback. No layout/footer failures in the native run. Sam prepared the exact tested Godot font import cache locally (not a source implementation change); the same44 assertions immediately pass. Evidence includes cold/warm native stdout/stderr and the source font hash. The current owner folder is usable, but a fresh clone must not silently get the old UI font.

Implement a small export-safe font-loading path that uses the normal imported resource when available and can load the bundled trusted TTF in a cache-cold source checkout without starting the entire editor or a world/model. Preserve Reed typography, Unicode fallback, filtering/antialiasing/subpixel settings, bounded cached lifetime and existing missing/corrupt-font recovery. Do not write/import into user data, copy Sam's .godot cache into the return, change font assets or add a runtime package. Never scan external fonts/files. Read only the bundled resource through supported Godot APIs. Research the exact API only if necessary.

Add a real cold-start regression on a fresh disposable source copy: build normally, no editor import/generated font metadata/cache; confirm original failure and repaired Reed/fallback behavior. Also verify the ordinary warm/imported path remains correct. Use actual native tests if available; state missing tools honestly. Keep small GDScript source guards separate from runtime proof. Review01's PNG changes and have01 independently review the font-loading change and evidence; send findings back to the file owner.

## Dot integration and acceptance

Freeze a tiny API contract, dispatch two isolated baseline workers, then integrate exclusive paths. Same workers self-review and cross-review; no additional research or broad repo audit. Dot's glue only connects these owned tests/docs and any essential isolated font fixture registration. Preserve authors, verify independent patch replay and final tree. Sam will run the final Windows checks, so do not mark Windows/zlib-ng acceptance if unavailable to you. Do not spend tokens rerunning every unrelated live inference/graphics test for two bounded portability changes.

Require current icon bake/inventory checks, all existing16 GUI/icon/menu Python checks, new negative controls and actual cold/warm font proof. Record actual compressor/runtime versions and results. Available command map:

```
python -B tools/pixel-icon-kit/bake.py --check
python -B tools/pixel-icon-kit/inventory.py --check
python -B -m unittest discover -s tests/next/pixel-icons -v
python -B -m unittest discover -s tests/next/pixel-icon-portability -v
python -B -m unittest discover -s tests/next/pixel-gui -v
python -B -m unittest discover -s tests/next/pixel-menu -v
```

No owner settings/saves/Thinking/models, application changes outside the narrowly owned font loader, font artwork, icon art/managed data, rendering/backend defaults, release/version/tag or remote changes. Stage only owned files. Sparse Git omits historical reports; do not scan/repack/fsck/fetch them. `git write-tree --missing-ok` may prime unchanged cached report trees, never excuse missing current source.

Return **Fronglet-Dot-two-agent-GUI-portability-return.zip**: two independently authored units, one ordered compatible integration stack/bundle, changed-file fallback, exact baseline/intermediate/final heads/trees/hashes, self/cross-review, actual CPU results and honest Windows/cold-cache gates. No caches, raw owner prompts/config/saves, binaries or weights. Stop after the single handback.
