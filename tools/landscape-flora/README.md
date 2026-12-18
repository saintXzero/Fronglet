# Native flora comparison

Use a **disposable** build with .NET 11 and Godot 4.7.2 Mono. No endpoint, owner profile or saved world is opened.

1. For the isolated evidence assembly, build `dotnet build Fronglet.csproj "-p:CustomAfterMicrosoftCommonTargets=<absolute-path-to-tools/landscape-flora/Proof.targets>"`. Import normally.
2. With the normal windowed engine, run `godot --path . --resolution 1440x900 --rendering-method gl_compatibility --audio-driver Dummy res://tools/landscape-flora/Proof.tscn -- --flora-proof --flora-output=control` and repeat with a **fresh output key** and `--landscape-next`.
3. Optional physical-mesh run: change to `--rendering-method forward_plus`, use a fresh output key, and append `--landscape-next --hd2d-world-preview --hd2d-world-next` in the user arguments after the scene separator.
4. `work/flora-proof/<key>/grove.png` and `close.png` are true framebuffers of a naturally generated seed-4317 grove rendered by the production PixelWorld; the separately labeled candidate 2D `specimen-plate.png` is an inspection sheet of all families/siblings. `receipt.json` reports observed camera, roster and exact renderer. The fixture refuses headless/hardware-mode mismatch and checks snapshot and RNG self-equivalence.
5. Clean/rebuild normally to discard the diagnostic assembly. Do not copy caches into a game or personal profile.
