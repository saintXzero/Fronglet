# F1 — portable icon bake verification

**Role:** F1, follow-up, `gpt-6.2-astra` / `max`. Input: `b1f6d349cae9e1ed88b83504031682c4a5fc0f34` (tree `562d220372e9d85e048e4f04afd49e5133856536`). Independent commit; no image, editable mask, managed export, game runtime, config or project setting changed.

Previously an equivalent PNG could fail `bake.py --check` and the art-identity test because they compared compressed files. The check now proves exact RGBA equality against the editable rows while allowing valid alternate PNG filters, DEFLATE levels and IDAT boundaries. It still compares the generated C# export literally. It does not compare the decoded image to a fixed historical hash or regenerate either artifact to make a check pass.

## Run and evidence

From the checkout:

```sh
python -B tools/pixel-icon-kit/bake.py --check
python -B -m unittest discover -s tests/next/pixel-icon-portability -v
python -B -m unittest discover -s tests/next/pixel-icons -v
python -B tools/pixel-icon-kit/inventory.py
```

All four passed on Linux with Python 3.12.16/zlib 1.4 and 3.13.5/zlib 1.3.1: **9 portability tests + 5 original tests each**, 71 canonical symbols, 29 aliases, 23 source routes, 11 nonliteral expressions. The tests run the real CLI against a disposable kit; the editables and generated artifacts in the checkout are not modified. The matrix in `checks.json` includes the file and decoded RGBA SHA-256 digests.

**Independent encoder check:** The committed PNG is 5,331 B. In a separate temporary kit, Pillow 13.0.0, using its own zlib-ng 2.3.3, re-encoded that image at levels 1 and 9 (11,152 and 8,899 B respectively). All three file digests differ. Each gave the exact independently decoded 128×144 RGBA SHA-256 `c2c0fe03077c2fc6df0810f34057587ca2c520506c217073c7b71bf663f9a9d8`, and the CLI accepted each on *both* Python interpreters. Managed bytes remained SHA-256 `a4249ef18cba14daa03ac7a400de8776e5be23194008e203667b7802cd58c516`. Plain stdlib exports were also cross-checked. Pillow is **not** needed by any new tooling or unit tests. I3 may intentionally update the expected art by changing its editable source and regenerating the two outputs; this pre-redesign proof is not a permanent palette pin.

## Self-review

- **Checks are read-only and bounded:** expected dimensions come from trusted art. Size and chunk ceilings bound input. Maximum zlib output is expected scanline size plus one, and output length, EOF and no trailing input are all required; no unbounded flush. Both header and file boundaries, chunk order, all CRCs and the zlib end are validated.
- **Every RGBA channel counts:** all five legal filter methods are supported. Filtering the trusted pixels using each stored row's specified predictor is reversible, so matching the inflated rows proves exact pixel values. Confirmed using independent forward filtering for all five methods, native zlib-ng PNGs, a valid one-pixel difference and a valid-CRC alteration of a Paeth-filtered row. Neither the file hash nor a visual tolerance substitutes for equality.
- **Fail closed at the intended boundary:** a bare bake has no profile/text/ancillary chunks and cannot carry color-profile or metadata surprises. This is not a general PNG import API. Invalid transitions, truncation, surplus data, excess chunk count/encoded size, bad filtering and stale or missing exports fail. Negative controls use bounded temporary files and assert the failing CLI path.
- **No new runtime dependencies or behavior.** Existing generator still writes the two usual outputs when `--check` is absent. Existing independent art/silhouette/inventory checks still run. File provenance/artwork are untouched.

This does **not** establish execution under Windows Python 3.14/zlib-ng itself; Sam should rerun the four commands there on the integrated artwork. No new native rendering, GPU performance, export or physical display claims from F1. The source change is an offline build-time verification repair only.
