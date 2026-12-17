# Native proof runner (Sam)
Run in a disposable checkout, with Godot 4.7.2 .NET, matching .NET SDK and a native graphics window:

```powershell
powershell -ExecutionPolicy Bypass -File tools/hd2d-world-proof/Run-Proof.ps1 -GodotPath <4.7.2-mono-console.exe>
```

Six process-isolated arms: two requested resolutions, same frozen WorldSave bytes and actual IDs, Compatibility original, Forward+ original and Forward+ candidate. The initial fixture is created only by the first arm. The route uses the existing app, a disposable fixture library and mock mode. Never point it at an owner save. Preserve any incomplete output. Receipts, screenshots and timings are under work/hd2d-world-proof. Audit checks PNG signatures/dimensions/hashes, matched camera/world time and arm identity; manually inspect pixels, especially occlusion/readability/lighting/overhead. A window size request does not override actual DPI or canvas stretch; verify output dimensions.

The candidate arms exercise actual world operations, staged disposable snapshots for specific poses/actions, test-only manual Core stepping, normal save/load/rollback and hub. Pan/zoom is exercised via actual camera properties; F8 through its input handler. No OS mouse event automation is claimed. Warmed pacing uses 30 warmup and 60 measured native frames. Draw and sync values are diagnostic CPU cost/allocations, not GPU capacity; graphics sampler fields are engine tracked where supported.

Independent engine-only calibration (does NOT run the C# game):
```bash
godot --headless --path tools/hd2d-world-proof/calibration --script probe.gd
```
