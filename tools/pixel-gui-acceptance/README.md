# Pixel GUI route

Use the repository's .NET 11 toolchain and Godot 4.7.2 **.NET** binary. Build/import inside a disposable checkout with fresh app data and public defaults. Do not initialize a real backend, sign in, or use a personal save. The command creates a new unique fixture library below `work` and verifies it is empty; it never reuses a saved world.

    dotnet build Fronglet.csproj
    "$GODOT" --headless --path . --editor --import
    "$GODOT" --path . --resolution 960x640 -- --pixel-gui-route
    "$GODOT" --path . --resolution 1440x900 -- --pixel-gui-route
    "$GODOT" --path . --rendering-method forward_plus --resolution 960x640 -- --pixel-gui-route --hd2d-world-preview --hd2d-world-next

The printed `FRONGLET_P6_FIXTURE_ROOT` is unique. Check exit status, `FRONGLET_PIXEL_GUI_ROUTE_OK` **and** `FRONGLET_P6_HUB_EXIT_OK`. On a graphical run audit its `pixel-gui` directory using `python tools/pixel-gui-acceptance/audit.py <directory>`. Captures are saved only in the disposable fixture, never on a personal desktop. The release handoff includes selected images, not fixture databases or raw transcripts. The fixture verifies exact latest-three on-screen content and attribution in Events, retained selected-speaker/positive delivery text after a pan with an unheard negative control, camera-close width, reduced motion, synthetic long name and IDs, draft round trip/Thinking, mock chat, no eager model/provider, CRT creation handoff, ordinary rendered interface, actual keyboard Tab/Enter/Escape, save/restore and preserved unsaved checkpoint, return and exit. The fixture holds only the real CRT’s fade tween for its evidence frame; the mock loader still finishes normally. A sampled-pixel guard rejects capturing the terrain instead of the terminal. It measures no live model, HTTP packet trace, GPU headroom or Windows performance. The original interaction and independent model/rollback suites remain necessary.

**Capture framing:** 960×640 produces a 960×600 viewport plus native letterbox because the app's aspect is 16:10. The normal route saves the actual viewport and identifies both sizes; it never rescales. To capture the physical client region including its real letterbox in a newly created **exclusive empty X11 test display only**, set `FRONGLET_DEDICATED_TEST_DISPLAY=1` and add `--pixel-gui-private-x11` after the double dash, then use `audit.py --require-client`. This optional mode reads the X display and crops the actual client rectangle. **Never enable on an owner desktop or a display used by other applications**; default viewport capture requires no desktop access. X11 frame retrieval, not a painted or stretched mockup, supplies the Linux review frames.

The mock route has a headless arm, but its receipt explicitly has zero native images and is not accepted by the image auditor. Old room/window layouts and personal data are not used; the native test creates two synthetic model IDs and a mock dialogue with known lines. Do not treat authored test actor behavior as live model evidence.

**Sky-blue route (new candidate).** Run the same 14-stage native fixture above.
It also records resolved color pairs from the live World name field, model
guidance editor, disabled “Load setup” button, and observed Events paragraph.
Run `python tools/pixel-gui-acceptance/audit_sky.py <pixel-gui-directory>`
(Pillow, test-only) after the base image audit. The second audit samples eight
text-bearing regions of the original PNGs at the two supported client sizes.
It uses the actual letterbox offset when present, without resampling. A dark
old form, a pale rectangle with no ink, or a missing selected-text cue is a
failure. These are palette, content-presence and scoped state checks, not OCR,
screen-reader verification, all-pixels accessibility or a performance claim.
The three additional `cue-*.png`s are original-size crops from the live embedded
World window. They carry only the fixture’s synthetic name/number, never a user's
draft. The audit compares the same field before/after selecting “Long”, tests the
new corner focus color separately from the selection interior, and requires
visible dark digit strokes on the actual read-only Adults spin field when the
egg checkbox is on. The fixture restores these draft controls before continuing.

The caption renderer lays out the complete `› Events` hint using the actual
loaded font. It marks a body preview with an ellipsis only when it hides the
rest; the Events paragraph retains the complete words. At normal and close
zoom, the fixture records the pixel-center bounds for the hint's terminal
`s` and body ellipsis on both truncated cues, and the independent audit reads
ink and paper counts back from those small regions of the original PNG.
Negative controls erase the final glyph, not the whole bubble.
Before the Events frame the route requests a real checkpoint in its disposable
library so the long-name status remains fresh even on a cold renderer. Existing
notice lifetime and other production timing are unchanged. The Events witness
requires a visible label, full tooltip and accessible text, disjoint toolbar,
nominal type of at least 13.3 physical pixels, and a text-sized strong-ink band
over enough actual warm-paper pixels. Both the native check and the independent
PNG audit reject expired notices that show lake or grass inside the old bounds.
This adds one fixture-only save before the separate keyboard/save/rollback route.
Synthetic caption state is detached only during the synchronous save snapshot
and never included in the extra checkpoint. The rollback stage selects the
original point by stable backup ID, not just the first row after this new save.
