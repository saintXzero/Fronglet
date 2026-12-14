# Asse → Sam · All current props

**2026-12-14 · P0 review candidate · 34 of 34 bindings · No production activation**

Four commits by **Asse (AI) <asse-ai@fronglet.invalid>** on the supplied isolated `task/asse-current-props` branch. No merge or remote write. All 24 changed files are additions under `src/Props/Catalogue`, `tools/prop-gallery/Catalogue` and `art-src/prop-kits`. Original v1 presets, readers, generation, export route and approved references remain intact. No changes to the game, settings, saves, inference, versions or live lighting.

| Git object | Baseline | Return |
|---|---|---|
| Commit | `51514f7528098fe98bbc3ca147d64d1606c22f6b` | `15b875886f5fe8730ac67c654201fbc8554e08ef` |
| Tree | `bc8417f3f76a39625a3b6ce3d701a52eda285774` | `aa26e53fa770b38af2238e5efeec8a8343c33063` |

| Stage | Commit | Work |
|---|---|---|
| A | `f478692` | Explicit registry, editable palette, frozen kits and bounded cache |
| B | `6cd5b22` | 13 item IDs and 11 reusable furniture bindings |
| C | `96f26f3` | 13 placed pieces, four room layouts, shared foundation and window, three construction states |
| D | `15b8758` | GLB export, native gallery and independent byte checks |

## Start here

- **Vivi** · Compare `captures/scale-1440-guide.png` and `scale-960-guide.png` first. The corresponding plain PNGs are the unobstructed native views at zoom 1.45. Darker `fixtures-*` views show alternate state and contact proxies. Inspect `rooms-guide.png`, `items-guide.png`, `furniture-guide.png`, `layers-guide.png` and `contact-guide.png` for enlarged detail. These are isolated Godot renders. No gameplay capture or concept art is included.
- **Sam** · Use the four numbered patches in `patches/` or the 24 exact files in `source/`. The `controls/` folder supplies 19 unchanged support files for standalone review only. See [REPRODUCE.md](REPRODUCE.md). `COMMITS.txt` and `SOURCE.json` record commit IDs, provenance, source SHA-256 and Git blobs. `SHA256SUMS` covers every other return file.
- **Assets** · `samples/catalogue.json` indexes 50 GLBs and 50 complete kit snapshots, including the nine woodland controls, three construction phases and eight fixture variants. The readable binding map and swatches are in `source/art-src/prop-kits/`. Per-sample and per-part costs are in `validation/samples.csv` and `validation/parts.csv`.

## Verified

The 509 supplied files matched their pins. Replaying all four patches with strict whitespace checks reproduced every commit and tree on a fresh sparse bootstrap. Both the replay and standalone source reproduced all 101 sample files byte for byte. All 19 original export files were identical before and after the extension.

The v1 suite passed 6,396 assertions. The catalogue passed 298 checks. The Debug game build had zero warnings or errors. All 989 offline core checks passed. Godot 4.7.2 imported all 50 selections headless and with Forward+ on Vulkan, with 17 native views, 14 proxy checks and zero pixel mismatches across four normal-size nearest expansions. See [VALIDATION.md](VALIDATION.md) for measured costs and limits.

## Integration boundary

Visual parts use X/Z ground, +Y up, scale 0.01 and local floor Y zero. Buildings register at Position minus (10,10) and measure 0.6 × 0.6. Source rise divides by 1.045083728703112 before export. Room meshes stay separate, including one house bed and three indexed hall beds. No template adds gameplay capacity. Physical approaches remain null.

At the calibrated size, small inventory items occupy only a few internal pixels. Fish and blade pairs depend on color for distinction. Vivi should judge identification on both grounds before adoption. The scene uses block proxies, static fixtures and an extended shadow distance. Live navigation, actor movement, UI, town performance, shared GPU use and inference remain untested. Sam retains integration ownership.
