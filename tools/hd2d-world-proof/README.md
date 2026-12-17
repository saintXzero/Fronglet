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

## 3D actor candidate, after units 01 and 02 and Dot registration

Use the normal opt-in preview launcher plus `--hd2d-world-next` for the integrated game. Without the candidate flag the original eight-direction sprite presenter still runs. Ordinary 2D and fallback remain intact. In a disposable checkout, build with the usual matching Godot .NET/SDK. To run the standalone actual-game mixed-state harness:

```powershell
# CPU-side Godot native mechanics; no framebuffer claim
powershell -ExecutionPolicy Bypass -File tools/hd2d-world-proof/Run-ActorProof.ps1 -Headless -MeshActors
# Two real Forward+ windows (960×640 and 1440×900), same frozen mock fixture
powershell -ExecutionPolicy Bypass -File tools/hd2d-world-proof/Run-ActorProof.ps1 -MeshActors
```

A mesh pass requires actual presenter counts, distinct posed picks at multiple physical depths, no substituted sprites, native actor operations, accurate projected anchors, and the original agreement/fixture checks; a Forward+ renderer name alone cannot satisfy it. Native proof is staged mock, not naturally occurring speech, performance or artistic acceptance. For visual acceptance inspect both images at normal size: avatar profile, near/far, exact selected ID/outline, speech tails and nearby names. Keep the 40-actor grid (staged) distinct from natural play and use unit 06's combined room/world/motion/persistence proof. Do not retain or share the private fixture save.
