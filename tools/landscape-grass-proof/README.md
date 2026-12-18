# Landscape grass verification

Flag-off is the ordinary v0.03.7 terrain. The feature run uses `--landscape-next`; both paths use the same saves, coordinates and picks. C# source builds must have the sibling wind lane integrated (`Fronglet.Landscape.LandscapeWind`).

1. Build the ordinary app and run `dotnet run --project tools/landscape-grass-proof/GrassRules.csproj` on .NET 11. The rules test seed stability, both signs of coordinates, arbitrary horizontal and vertical subdivisions, the true far subset, fractional shoreline and missing-neighbour rejection, habitat classes and a relative patch-density threshold.
2. With the official Godot 4.7.2 .NET console editor/executable, build/import the app normally. In a disposable checkout, with a window or isolated X11 server, run:
   - `godot --path . --rendering-method gl_compatibility --resolution 960x640 --audio-driver Dummy res://tools/landscape-grass-proof/Grass.tscn -- --grass-proof --grass-output=base-1`
   - Same command with `--landscape-next --grass-output=next-1` instead of the baseline output argument.
   - `godot --path . --rendering-method forward_plus --resolution 960x640 --audio-driver Dummy res://tools/landscape-grass-proof/Grass.tscn -- --grass-proof --grass-proof-3d --hd2d-world-next --landscape-next --grass-output=mesh-1`.
3. Check each `work/landscape-grass-proof/<name>/receipt.json` and PNG. Use a fresh name every run. Compare the native meadow and bank with identical seed/camera. The enabled route hides only the actual grass batches for its per-pixel test, changes the live camera to the far tier without rebuilding and compares reduced and normal wind. A headless invocation is deliberately rejected. The automatic pixel threshold counts RGB L1 channel differences >=14; it is not an art approval or hardware performance score.

This is a renderer component fixture using the real PixelWorld, normal scene nodes, real simulation terrain and mock settings. It does not initialize inference or write a personal save. A hardware test should check close/far zooms, reduced motion, new/load/rollback and populated construction areas; confirm Windows GPU frame times separately.
