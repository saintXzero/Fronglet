# Current prop catalogue

This is Asse's isolated P0 review tool for Sam and Vivi. The game has no adapter for these assets. All 34 catalogue IDs are visual and the 2D game remains unchanged.

## Reproduce from the source root

Use .NET 11, Python 3.10+ and Godot 4.7.2 console with Forward+ and Vulkan for the captures. Use a fresh output directory. In PowerShell, set `$godot` to the Godot console executable. Launching the native script with two absolute paths loads only these generated samples and writes a receipt in the second directory. The headless run covers import and pooling only.

```powershell
$tool = "tools/prop-gallery/Catalogue"
$dir = Join-Path (Get-Location) "work/p0"
$samples = Join-Path $dir "samples"
$views = Join-Path $dir "captures"
dotnet run --project tools/prop-gallery/Tests -c Release
dotnet run --project tools/prop-gallery/Export -c Release -- "$dir/v1" 1 42 12
dotnet run --project $tool -c Release -- test
dotnet run --project $tool -c Release -- export $samples
dotnet run --project $tool -c Release -- time "$dir/timing.json"
& $godot --headless --path "$tool/native" --script res://catalogue.gd -- $samples "$dir/headless"
& $godot --resolution 480x300 --audio-driver Dummy --rendering-method forward_plus --rendering-driver vulkan --quit-after 1500 --path "$tool/native" --script res://catalogue.gd -- $samples $views
python -B "$tool/audit.py" $samples --captures $views
```

Pass `--brief PATH` to the audit when Sam's unpacked package is available. The optional check compares the CSV and CURRENT-BINDINGS.json to the map and all room variants. Check each command's exit code and the fresh native.json receipt. Both the shared 3D viewport and the separate 2D guide sheet run offscreen. The small host window has no game UI.

## Editing and use

- Edit the matte sRGB colors and roughness values in `art-src/prop-kits/matte.v2.json`. IDs, order and versions are checked. Shape profiles and placements are in `src/Props/Catalogue`. The current.v2.json mirror is checked by tests. The `map` command prints it in compact form.
- Pass the palette text and three existing v1 presets to `Library.Open`. Use `Selection.For` with a registered ID and seed zero for fixed kits, or seeds 1, 42, 12 for woodland. Site phases require an explicit fixture. The three hall bed bits follow source indices 0, 1, 2. Stock only colors and dresses a table. Fixtures are external visual inputs.
- `Resolve` and `Codec.Freeze` return structured results. Store the full `Codec.Json(frozen)` value. `Codec.Restore` checks the version, bindings, mesh and content digest without reading presets or rolling a seed. SHA-256 detects changes, it does not authenticate the author. Selection schema 2 uses preset and generator revisions 1. No version changed in v1.
- `KitCache` is bounded by neutral mesh payload and entry count, with one synchronous owner. No workers or asynchronous uploads are introduced. A shape key covers indexed geometry. Render keys include the ordered material keys. The native harness shares only fully matching renders and paints.
- X/Z are the ground axes and +Y is up. One logical unit exports as 0.01. Buildings use Position minus (10,10) at the floor corner. Source rises divide by 1.045083728703112 before scaling. The foundation extends below local zero. The gallery lifts room instances by 0.045. Ground and floor origins, current piece rectangles and render bounds have different purposes. A socket is a named reference point in kit coordinates. The foot socket marks the floor datum. Physical approaches stay unknown.
- The GLB preserves an identity root, mesh children with translation only and opaque matte materials. The catalogue sidecar names each child, indexed role, swatch, content key, socket, bound and neutral cost. All visual pieces are original procedural geometry registered to Sam's shared house source and current table. No imported art, textures, animation, physics, baked light or resource side effects are included.

## Reviewing the evidence

Start with `scale-1440-guide.png` and `scale-960-guide.png`. Both share a calibrated 49.3 internal-pixel house diagonal. The output sizes use integer 3× and 2× nearest scaling. The darker fixtures show occupancy, table variants and proxies. Files ending in `-raw.png` are the original 3D scene readbacks. Unsuffixed PNGs are the nearest expansions. Labeled guides add only a separate 2D overlay. Other pages are enlarged. The contact proxies are plain blocks.

The four window passes show the open aperture, a physical shutter, local mist disabled and then shadows disabled with mist still off. The gallery follows the supplied hard-shadow lighting controls with an increased shadow range for wider views. Local fog is limited to the room detail and aperture tests. Timing data is diagnostic. The gallery cannot establish live motion, navigation, world performance, GPU headroom or shared inference capacity.
