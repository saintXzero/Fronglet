# Reproduce the pixel icon checks

All art is original and editable under `assets/gui/icons`. Generating and inspecting the catalogue does not start a model or backend. Run these from the root of the supplied checkout:

```sh
python -B tools/pixel-icon-kit/bake.py --check
python -B tools/pixel-icon-kit/inventory.py
python -B -m unittest discover -s tests/next/pixel-icons -v
python -B -m unittest discover -s tests/next/pixel-icon-portability -v
```

`inventory.py --write` refreshes the source-backed usage map after a reviewed caller change. It lists dynamic call expressions separately. Missing literal/known producer keys fail; this scanner is not a full C# data-flow analyzer.

## What the bake check verifies

`--check` is read-only. It derives dimensions and RGBA from the editable masks, and compares every channel (even RGB underneath alpha 0), not PNG file bytes. A different valid compressor, level, PNG row filter (0–4), or split into consecutive IDAT chunks is fine. The generated C# export still must match **byte for byte**, including line endings. There is no list of blessed atlas hashes: when intentionally revising art, regenerate once without `--check`, inspect the art diff, then run all checks.

The verifier is deliberately for our bare 8-bit, non-interlaced RGBA atlas, **not** a general-purpose PNG importer. It accepts a dimension-matched IHDR, one or more consecutive IDAT chunks and a final empty IEND, with valid CRCs and exactly one complete zlib stream. Color/profile metadata is not emitted or accepted. File input is limited to expected scanline bytes + 64 KiB; the expected scanline buffer is at most 4 MiB; at most 512 chunks are examined. Inflated bytes are limited by trusted mask dimensions, not the file header. See the [PNG scanline filters](https://www.w3.org/TR/png-3/#9Filters) and [Python incremental decompression](https://docs.python.org/3/library/zlib.html#zlib.Decompress.decompress). No Pillow dependency for the bake or portability suite.

## Native gallery and state proof

Run this **after committing** the integrated G1/G2/G3 tools. Requirements: Python 3.9+ with Pillow for the *screen auditor only*, Git, .NET SDK 11 and the complete Godot .NET **4.7.2** installation (including its offline NuGet packages). Use a real native display with room for a 1440×900 client. A Linux virtual X display with OpenGL and software Mesa is valid renderer evidence, not hardware performance evidence. A Godot headless driver is not.

From the game root, on Windows (choose a **new**, empty destination name):

```powershell
$G = "C:\Tools\Godot-4.7.2-mono\Godot_v4.7.2-stable_mono_win64_console.exe"
python -B tools/pixel-icon-kit/run_proof.py --godot $G --output "$env:TEMP\fronglet-icon-proof-run1"
```

On Linux with a 1600×1000-or-larger display (including an already running Xvfb):

```sh
python3 -B tools/pixel-icon-kit/run_proof.py --godot "$GODOT_EXE" --dotnet "$(command -v dotnet)" --output /tmp/fronglet-icon-proof-run1
```

**What it runs.** The runner uses only committed game inputs from the local Git HEAD. It creates a new disposable Git index and checks out just the game, assets, public defaults and tools/tests using `core.autocrlf=true`; no remote, owner edits, saves, Git info/attributes, omitted report blobs or pre-existing build caches are copied. The one repository attribute holds `assets/gui/icons/FieldNoteGlyphs.cs` at LF. The runner compares those checked-out bytes to Git, verifies an ordinary source file really checked out CRLF, and runs the existing bake and usage checks. To run just this portable Git/bake check, pass `--checkout-only`; its result is **CHECKOUT_ONLY**, never a native pass.

The rendering path runs the gallery unit tests, restores the Godot SDK from its adjacent local package feed, and imports assets in an isolated profile (headless **import only**). It rebuilds with `Proof.targets`, then starts the named fixture scene, not the game or a model. Each native client, 960×640 and 1440×900, captures all catalogue pages at physical 1× and 2× and a separate live ItemTile/ActionTile controls frame. The catalogue covers dark, cloud, honey, sky and paper. This fixture disables viewport scaling: the small client is a true 960×640 test, not the normal game's 960×600 letterboxed viewport. No screenshot is painted, cropped or scaled by the runner. Structural/headless results cannot satisfy a native run.

**Outputs and failure.** See `run.json` (tested Git commit/tree, versions, commands, status), `logs/`, and a folder per client size containing actual PNGs, `receipt.json` and the independent `audit.json`. The auditor uses the editable masks, verifies all symbols at both scales, checks real control state pixels, and exercises deliberate corruptions. To re-audit a captured folder:

```sh
python -B tools/pixel-icon-kit/audit_plate.py /path/to/960x640 --size 960x640 --negative-controls
```

`PASS` requires both native sizes and both independent audits. Once the proof build is attempted the runner force-rebuilds the ordinary assembly **even on failure**, checks the proof type name is absent, and removes its private source/build tree. It never writes to the original project. A failed/interrupted render is not evidence; inspect the exit code and logs and use a fresh output directory for the next run. Do not equate Linux software-rendered checks with Windows/DPI/artistic sign-off. No packaged export, gameplay, model or FPS test is part of this proof.
