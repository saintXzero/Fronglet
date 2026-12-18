# Egg care and a one-time invited visitor (testing)
**Base:** `b1f6d349cae9e1ed88b83504031682c4a5fc0f34`. [Known issues](../../../docs/KNOWN_ISSUES.md) and [roadmap](../../../docs/ROADMAP.md) distinguish basic egg care from longer-term descendants and town progression. This change does not implement reproduction.

**What changed.** The selected egg now updates its status and hatching percentage on the existing quarter-second inspector clock. Care updates the labels in place instead of recreating the buttons and losing keyboard focus. To try the optional social opening, see [Play guide](../../../docs/PLAY_GUIDE.md): check “Allow one Ground visitor” when creating an egg world, let the original hatchling mature and use “Invite a Ground visitor” on its Life tab. Nothing arrives automatically. A neighboring walkable, clear land plot and room for two Ground Frongs are required. No free food, friendship, other species, forced dialogue or free-standing spawn control is introduced. If no place fits, move onto open ground and retry.

**Save compatibility.** The new flag and visitor receipt are optional, omitted from JSON when off/unused. Old saves keep their original behavior. A used invitation restores the exact visitor identity; rolling back to before the invitation permits it again with the same identity derived from the host's birth egg. An inconsistent saved visitor receipt is rejected before changing the current lifecycle.

**Observed before:** In Godot with the original implementation + the reproduction test, a selected, fed/played egg displayed **Hatching 0%** at 30 simulated seconds while the simulation reported **40%**. The baseline regression assertion failed. After 300 simulated seconds, the original egg world contained one adult and no eggs.

**Observed after:** In native Godot .NET 4.7.2 Compatibility on Linux X11, software Mesa/llvmpipe, at 960×640 and 1440×900, the same meter showed **40%** at 30 s with the same widget and focus. The hatch selected the original child. At 300 s, even the opted-in world still contained one adult until a pointer event pressed the invitation. Exactly two actors then survived two SQLite reloads. A real SQLite rollback restored the pre-invite opportunity and the same visitor ID. Each run ended with `FRONGLET_EGG_ONBOARDING_OK`.

**Core verification.** App and tests built with zero warnings/errors. The focused run passed 44 checks, including old JSON defaults, adult-start/wrong/held-host suppression, total and Ground caps, four blocked neighbor tiles, retained host possessions/needs, no granted relationship, repeated clicks, repeatable identity, and invalid-receipt rejection.

**Broader regression.** All **1,114** C# core checks passed. The broad native `--interaction-smoke` (without the focused selector) stopped at the earlier sprite-facing assertion `visual facing waits for displacement` on both the unmodified base and this lane, at 1440×900. It therefore supplies no whole-game green verdict; the focused native egg route above passed on both sizes.

**Replay on an isolated test profile** (Godot .NET 4.7.2 + .NET SDK 11.0.101, platform's SQLite loader):
```sh
dotnet build Fronglet.csproj
dotnet run --project tests/Fronglet.Tests.csproj -- --egg-onboarding
godot --headless --path . --editor --import
godot --path . --audio-driver Dummy --rendering-method gl_compatibility \
  --resolution 960x640 -- --interaction-smoke --egg-onboarding-check
# Repeat the last command at 1440x900.
```
The native fixture advances simulation steps explicitly and waits for real UI frames. It exercises the real create-form options and an injected physical pointer event on the visitor action, not an unattended 5-minute run. Both Frongs use mock cognition. This does not establish Windows/hardware-GPU behavior, quality of autonomous social interactions, or future hatch/Sun/reproduction behavior. No release or remote publication is implied.
