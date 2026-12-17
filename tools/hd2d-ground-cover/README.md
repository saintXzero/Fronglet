# Ground-cover component and field proof

Use a disposable checkout, mock game and a fresh output key. No manager, model, external service, image asset download or user save is needed. The ordinary original 2D and existing HD2D controls do not enable this kit. In the **integrated** build, the candidate is `--hd2d-world-preview --hd2d-world-next` in the actual Forward+ game. A non-Forward+ client intentionally falls back to original rather than claiming a rendered result.

## Reproduce

PowerShell in the checkout, using the project's matching .NET 11 and Godot 4.7.2 .NET:

```powershell
dotnet build Fronglet.csproj
dotnet run -c Release --project tools/hd2d-ground-cover/GroundCoverChecks.csproj
$G = 'C:\path\to\Godot_v4.7.2-stable_mono_win64.exe'
& $G --headless --path . --editor --import
$key = [guid]::NewGuid().ToString('N')
$scene = 'res://tools/hd2d-ground-cover/ground-cover-proof.tscn'
& $G --headless --path . $scene -- --ground-cover-proof "--cover-output=$key-headless"
foreach ($s in @('960x640','1440x900')) {
  & $G --rendering-method forward_plus --rendering-driver vulkan --audio-driver Dummy --path . --resolution $s $scene -- --ground-cover-proof --cover-render "--cover-output=$key-$s"
  if ($LASTEXITCODE) { throw "Ground cover proof failed: $s" }
}
# Whole game, original controls: the two app flags are explicit.
& $G --rendering-method forward_plus --rendering-driver vulkan --path . -- --hd2d-world-preview --hd2d-world-next
```

Receipts and PNGs are in `work/ground-cover-proof/<key>/`. The two independent rendered trials use the same fixed terrain seed, static camera coordinates and lighting; there are no actor sprites or rooms rendered in this isolated component scene. This is separate from the six-unit whole-game proof. Each receipt includes actual dimensions, display/method/device, node reads, deterministic digest and total/managed sample scopes. `meadow-tufts` versus `meadow-surface-only` changes the visibility of real grass batches only. `shore-ripples` versus `shore-water-only` changes only water strokes. `meadow-motion-at-0/2` and `meadow-reduced-at-0/2` pin both camera and all bindings and change only the simulation clock/state used to sample wind.

The warmed CPU sync sample is a local component cost, not frame rate. The short presented-frame sample includes VSync, rendering, scheduling and unrelated load. Suppressing batches for that sample keeps their mesh/buffer resources **resident**. Godot's `VideoMemUsed` and `BufferMemUsed` are engine-tracked counters when available, not device-wide VRAM or model allocations. For an isolated process-level measurement, repeat A/B and BA at the same internal viewport and actual named renderer/device; do not infer a production setting, speedup or leak result from these checks.

## Implementation boundary

The normal scene coordinator must call `terrain.ConfigureGroundCover(worldNext, source.ReducedMotion)` immediately before `terrain.Sync(world)`. `worldNext` is the explicit candidate only. No global shader TIME, per-frame animation upload, hash based on camera position, simulated random draw, navigation or collision shape. Each occupied chunk has up to two MultiMesh nodes, each resource shared globally by type; fixed caps of 208 clumps and 18 water marks per chunk (14,464 total instances at the game’s 64-chunk ceiling). Sightlines around doorways/rooms, construction access, real food, drops and woodland props use authored exclusion pads; the world has no canonical road graph, so no road or nav mesh is invented. Clumps do not block actor picks. Retiring a scene or disabling the candidate frees both shared resources and per-chunk batches. Record `GroundCoverStats` alongside native captures; its binding fingerprint is visual-only, not an authentication hash.
