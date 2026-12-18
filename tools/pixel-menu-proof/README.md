# The porch – native menu proof

Use a **disposable** checkout and new user data directory with Godot 4.7.2 .NET, public defaults and no backend. Do not start a server or import a world. Build/import the project normally. This optional fixture loads **Main.tscn**, not a menu mock. Never point it at personal saves.

Run twice (960x640 and 1440x900), changing the output to an unused, absolute directory:

    godot --path . --rendering-method gl_compatibility --resolution 960x640 --fixed-fps 10 --audio-driver Dummy res://tools/pixel-menu-proof/Porch.tscn -- --porch-output=<absolute-new-dir>

The 10 Hz fixed virtual clock is for deterministic phase coverage, **not an FPS measurement**. Three native snapshots (speaker A, speaker B, quiet moment), one full 31 s authored loop, one visible speaker, actor motion, active audio player, actual Load Save modal and four show/hide teardown cycles are checked. The fixture toggles reduced motion/mute and observes a Sound 2.0 cue on unmute; no persisted preferences are rewritten. The looped text/audio are authored vignettes, not world interaction. Dummy audio checks playback state, not speaker sound quality.

Godot's 16:10 project can return a 960x600 render region in a physical 960x640 window. It is named accordingly. On an **isolated Linux X11 test display only**, add `--porch-x11-witness` if ImageMagick `import` is installed to also capture only that exact game window by handle with its real letterboxing. Do not resize/pad comparison images.

The test-only observer enters before the main game. It counts managed HTTP request, socket connect and DNS resolution starts, and samples the actual root's world, entry, provider, model readiness, cognition scheduler, direct fleet and backend lease. An absent/empty disposable worlds directory is compared before and after. The test never reads random host files or runs a model. These counters do not cover arbitrary unmanaged network syscalls. This sensor is not instantiated on production startup.

Design: a fixed 360x228 isolated viewport paints a baked vertex-colour scene mesh with an irregular terraced island, original shingled timber cottage, garden and water. The same 11-part Ground and Sun rigs as the opt-in world scene provide real animated bodies, eyes and hand poses. One local regular menu sound slot uses the existing versioned mew synthesiser with authored notes only. Normal motion is updated at no more than 12 poses/s; reduced motion avoids idle stage redraws between speaker changes. No artist bitmap, model call, world simulation, world vocabulary, file write or imported texture is required by the diorama. Runtime geometry, scenery/wordmark source and six authored lines are editable under `src/UI/MenuDemo` and `MenuArtwork.cs`, original work for this repo under its existing terms.

Also test the **real Exit button at a worst-case time (while a note is playing)**. In another fresh, empty user directory, use:

    godot --verbose --headless --path . --fixed-fps 10 --audio-driver Dummy res://tools/pixel-menu-proof/Porch.tscn -- --porch-exit-active

Require exit code 0, `FRONGLET_PORCH_ACTIVE_EXIT_OK pressed=true stopped=true`, and no shutdown leaks for `AudioStreamWAV` or `AudioStreamPlaybackWAV`. Repeat without `--headless` on a real display. This path does not press Quit for the game: it emits the real Exit control, checks that the active stream is stopped immediately, and requires the product's coordinated Exit to finish. A test that forcibly calls SceneTree.quit() bypasses the production drain. The menu silences for the existing shutdown operation, never unpauses world audio, and resumes only if the existing exit guard returns an error to the menu. A previously active mixer is given 160–350 ms of wall time to retire its references; preview cancellation proceeds immediately in parallel.

**Postcard layout check.** With the same disposable setup, run the same scene twice
at the two resolutions with `-- --porch-layout --porch-output=<unused-absolute-dir>`.
It checks actual button hitboxes, render-font text widths, native Tab traversal,
and empty-save/focus behavior. On graphical runs it also samples the actual
framebuffer for a dominant blue field/cloud surface, a warm roof inside the
island area, and a single sparse honey accent; it saves the real focused menu.
A headless result explicitly sets `framebuffer_measured=false` and is
geometry/input evidence only. Use the existing full app route for a populated save and
the original porch/active-exit probes for audio/teardown; this mode does not
replace them. No performance, Windows, physical speaker, or color-vision certification.
