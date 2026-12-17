# World-next lighting: exact controls and acceptance

Only the explicit new HD2D preview wires this rig. Use the existing Forward+ launcher (or its existing trusted local equivalent) with `--hd2d-world-preview --hd2d-world-next`. `--hd2d-light-quality=simple|balanced|enhanced` selects the exact level on that path; balanced is the candidate default, not an ordinary-game setting. `--hd2d-light-disable=contact,window,shafts,depth` accepts a comma-separated subset; the first two-ray pair is floor patch/air shaft, independently controlled. A missing option is not a request to change any saved settings. Invalid/duplicate values reject; do not score a fallback as the candidate.

| Tier | Real shadow | Maximum contacts / floor patches / air slits | Max depth haze |
|---|---|---:|---:|
| Simple | One sun, one shadow split | 0 / 0 / 0 | Off |
| Balanced | Same sun, two splits | 40 / 16 / 6 | .045 |
| Enhanced | Same sun, two splits | 64 / 24 / 12 | .075 |

No viewport resize, camera offset, new light or LLM at a quality transition. Reduced motion keeps the cosmetic effects still; the *simulation* clock still drives sunlight, dawn and night.

## Verify the unit, independently

Run from the checkout, with Godot 4.7.2 .NET and the project's .NET 11 SDK. Use a disposable working directory/save location and fresh labels. Windows PowerShell examples:

```powershell
dotnet build Fronglet.csproj
dotnet run --project tools/hd2d-light-budget/LightingChecks.csproj -c Release
& $Godot --headless --path . --editor --import
& $Godot --headless --audio-driver Dummy --path . res://tools/hd2d-light-budget/lighting-probe.tscn -- --light-proof
& $Godot --headless --audio-driver Dummy --path . res://tools/hd2d-light-budget/lighting-probe.tscn -- --world-effects-proof
foreach ($size in @('960x640','1440x900')) {
    & $Godot --path . --rendering-method forward_plus --rendering-driver vulkan --resolution $size res://tools/hd2d-light-budget/lighting-probe.tscn -- "--world-effects-render=optical-$size"
    if ($LASTEXITCODE) { throw "Failed native rig at $size; keep partial output." }
}
python -B -m unittest discover -s tests/next/lighting -v
# Pixel audit uses local Python + Pillow. The game has no Pillow dependency.
python -B tools/hd2d-light-budget/audit_effects.py work/hd2d-effects/optical-960x640 work/hd2d-effects/optical-1440x900 work/hd2d-effects/matched-frames.json
```

The optical matrix is intentionally not an actual populated world. It measures within-size matched input, internal pixel size, unchanged camera, actual rendered day/dawn/night, 3 quality levels and individual effects on/off. A procedural west-facing wall includes two real panes separated by a mullion, a permanent casting roof and a movable **opaque shutter**. The window callback deliberately keeps reporting the open aperture even when physically blocked: this guards against painting through another object. At fixed day, fully closed vs fully closed/no supplemental panes must have **identical decoded pixels**; open vs disabled floor/air must both show a measurable change. Unknown source depth or unsupported geometry must withhold the accent.

For final acceptance, run the **combined** native game proof and inspect at game zoom, both sizes, selection, day/night, pan/rotation, near/far/cut-away navigation, moving 3D actors, real V2 rooms and expansion/restore. Compare explicit tiers and individual masks from the same frozen inputs at the *same internal size*. Quantify the actual renderer, stable exposure, shadow contact and absence of leakage with native PNGs. The small test booth is deliberately not a town performance or art approval. For each matrix row the reported p95 in a 12-frame sampled window is the uppermost observed interval; it includes scheduling, draw, and the waits. Engine-tracked graphics memory is not whole-device VRAM or per-process attribution. Do not infer frame rate, leak-free status or a PC preset.
