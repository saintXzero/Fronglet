# Four-facade rooms: reproduction

These fixtures inspect the *candidate* geometry/presenter, not the default renderer and not a real AI population. They never open a personal save. The isolated proof scene deliberately does not implement a second gameplay input system. Test actual click/hover/selection through the integrated game too.

From the source root, using the project's registered .NET 11 SDK and Godot 4.7.2 **.NET** console executable:

```powershell
dotnet run --project tools/hd2d-building-proof/BuildingGeometry.csproj
dotnet build Fronglet.csproj
& $Godot --headless --path . --audio-driver Dummy res://tools/hd2d-building-proof/BuildingProof.tscn
```

The first command must emit `FRONGLET_SHELL05_GEOMETRY_OK`. The second proof must exit 0 with `FRONGLET_SHELL05_NATIVE_OK`. Headless asserts node/mesh/camera policies, real triangle hits, controlled model/presenter state parity, and resource lifecycle; it never creates pictures.

For **real** controlled Forward+ PNGs in fresh folders under `work/hd2d-building-proof`, use an actual graphics host. Require exit 0 and a nonempty receipt listing the exact viewport and renderer for each run. Keep an existing output folder by renaming it to a new name before re-running, never blanket delete output.

```powershell
foreach ($size in @('960x640','1440x900')) {
  foreach ($night in @($false,$true)) {
    $proof = @('--shell05-capture',"--shell05-size=$size")
    if ($night) { $proof += '--shell05-night' }
    & $Godot --path . --rendering-method forward_plus --resolution $size --audio-driver Dummy res://tools/hd2d-building-proof/BuildingProof.tscn -- @proof
    if ($LASTEXITCODE -ne 0) { throw "Building proof failed: $size night=$night" }
  }
}
```

Day/night use the same poses, geometry, camera and framing; look at the four natural-size rooms together, three actual occupied hall socket positions plus a standing body, transition to the opposing side, and the complete roof at distant zoom. Check names/outlines hit the right moving actor in normal gameplay, that furniture legitimately occludes rather than clipping the creature, that the roof is opaque and recessing/returning doesn't shimmer, and that adjacent rooms coexist under panning. A pane must admit geometric light only from an actual unblocked source. Compare against original 2D and unchanged catalogue, not against an imagined control. Inspect both sizes at 100%; keep the candidate opt-in. The independent camera-rotation proof is not a claim that the real camera rotates.
