# Dot — small pixel-GUI verification portability repair

Use **exactly two external Astra 6.2 agents, Max** (Ultra is owner-authorized if supported; record actual configuration). This is within the owner's GUI-specific2–4-worker exception. No nested/local team, extra judges or model substitution. Substantial GUI work is already integrated and tested; do not rebuild or restyle it. Return one combined ZIP. Keep this round small and have the same two workers review each other's work.

## Evidence and concrete defect

Read BASELINE.json, OWNERSHIP.json, ACCEPTANCE.md and the three files below; bootstrap exact public source with `python bootstrap_source.py`. All previous returns are already applied. Do not fetch history or replay earlier GUI patches. Current prototype remains v0.03.7, original/Bionic defaults unchanged.

Sam's Windows runtime suite passes:1,100 core checks, three14-stage native GUI routes, theme/resize/menu/audio teardown and actual71-icon plates. Native icon audit compared109,056 pixels per size with zero channel error. The GUI is installed; this is a developer-tool defect, not broken artwork.

On Windows Python3.14, `zlib.ZLIB_RUNTIME_VERSION` is `1.3.1.zlib-ng`. `python -B tools/pixel-icon-kit/bake.py --check` reports `STALE: field-notes-atlas.png`. `tests/next/pixel-icons/test_icons.py::test_art_identity_and_bakes` fails for that PNG. Existing generator uses `zlib.compress(filtered,9)` and compares the resulting file bytes to the Linux-exported PNG. Both valid streams decode to identical128×144 RGBA pixels, SHA256 `c2c0fe03077c2fc6df0810f34057587ca2c520506c217073c7b71bf663f9a9d8`. The generated managed `FieldNoteGlyphs.cs` remains byte-exact. Read `reports/validation/2026-12-18-pixel-gui/icon-portability-diagnosis.json` and the native audit in evidence/. This diagnosis is verified locally, not a hypothesis.

Do not regenerate the PNG, bless a new expected digest, pin users to one compressor, skip the check or change any art/aliases/runtime code to silence it. Implement a bounded content-based verification for the generated PNG while retaining byte-exact managed-source drift checks. Validate the PNG structure/CRC, declared dimensions/format and exact decoded content; reject corrupt, wrong-sized, mismatched and excessive inputs. This tool only needs to verify its own small RGBA export format; no generic image library/framework is needed. Retain the stdlib-only bake/check path, no new game dependency. Keep the existing valid atlas and editable pixel source byte-for-byte unchanged.

## 01 — Fix the check

Own only `tools/pixel-icon-kit/bake.py`, `tests/next/pixel-icons/test_icons.py` and `reports/next/pixel-gui-portability/01/`. Introduce a small shared validation API for --check and the regression fixture so they agree. Preserve the deterministic runtime glyph source and generator output behavior. Check missing/stale managed source as before; permit a different valid compression of identical PNG pixels without hiding actual drift. Add focused relevant tests to the original suite; do not mirror the implementation without negative controls. Self-review available tests and ask02 to verify the evidence. No application/UI/simulation/backend edits.

## 02 — Independent adversarial validation and documentation

Own only `tests/next/pixel-icon-portability/`, `tools/pixel-icon-kit/README.md` and `reports/next/pixel-gui-portability/02/`. Agree the small verifier API with01 first; do not edit01's files. Build a fast CPU-only regression set covering equivalent PNG streams at different valid compression levels, changed pixels, wrong dimensions/format, corrupt CRC/truncated input, oversized/decompression-bound input, and managed-source drift. Use temporary copies rather than modifying the real atlas or source. Show that the original failing comparison is reproduced and that the repair accepts equivalent image content while rejecting actual stale/corrupt content. Review01's patch and return findings to01 to fix. Update exact usage/prerequisites and cross-compressor scope honestly. No image or runtime redesign.

## Dot integration and acceptance

Freeze a tiny API contract, dispatch two isolated baseline workers, then integrate exclusive paths. Same workers self-review and cross-review; no additional research or broad repo audit. Dot's glue only connects these owned tests/docs. Preserve authors, verify independent patch replay and final tree. Sam will run the final Windows checks, so do not mark Windows/zlib-ng acceptance if unavailable to you. Do not spend tokens rerunning every unrelated live inference/graphics test for a Python verifier change.

Require current icon bake/inventory checks, all existing16 GUI/icon/menu Python checks, and new negative controls. Record actual compressor/runtime versions and results. Available command map:

```
python -B tools/pixel-icon-kit/bake.py --check
python -B tools/pixel-icon-kit/inventory.py --check
python -B -m unittest discover -s tests/next/pixel-icons -v
python -B -m unittest discover -s tests/next/pixel-icon-portability -v
python -B -m unittest discover -s tests/next/pixel-gui -v
python -B -m unittest discover -s tests/next/pixel-menu -v
```

No owner settings/saves/Thinking/models, application source, fonts, icon art/managed data, rendering/backend defaults, release/version/tag or remote changes. Stage only owned files. Sparse Git omits historical reports; do not scan/repack/fsck/fetch them. `git write-tree --missing-ok` may prime unchanged cached report trees, never excuse missing current source.

Return **Fronglet-Dot-two-agent-GUI-portability-return.zip**: two independently authored units, one ordered compatible integration stack/bundle, changed-file fallback, exact baseline/intermediate/final heads/trees/hashes, self/cross-review, actual CPU results and honest Windows gates. No caches, raw owner prompts/config/saves, binaries or weights. Stop after the single handback.
