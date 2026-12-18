# Fronglet water surface: reproduction
This is an isolated native test scene, not a game launcher. To see the candidate through the ordinary game, add `-- --landscape-next` to a source launch, create a **new disposable** mock world, and visit the shore of its lake. Old saves retain their generation version. In an opt-in Forward+ HD2D world, the same field drives an opaque mesh instead of a canvas mesh. The visual candidate never changes a renderer default or boat/collision physics.

For focused native testing, use the integrated branch containing hydrology and wind, Godot 4.7.2 .NET and .NET 11. Build in a disposable checkout:
```
dotnet build Fronglet.csproj -p:CustomAfterMicrosoftCommonTargets="<absolute path to tools/landscape-water-fx/Proof.targets>"
godot --headless --path . --editor --import
godot --path . --audio-driver Dummy --rendering-method gl_compatibility --resolution 960x640 res://tools/landscape-water-fx/WaterFxProof.tscn -- --landscape-next --water-fx-proof --water-case=compat-1
godot --path . --audio-driver Dummy --rendering-method forward_plus --resolution 960x640 res://tools/landscape-water-fx/WaterFxProof.tscn -- --landscape-next --water-fx-proof --water-case=forward-1
```
A fresh case writes original framebuffer PNGs and a JSON receipt to `work/water-fx/<case>/`. Pass `--headless` for arithmetic, cache and default-canvas mechanics only; this deliberately skips pixels. The explicit test scene isolates production floor/terrain and water presenters with a still camera and no actor/time-of-day animation, so water-only movement/reduced mode can be compared on the same nine-chunk seed. It is not a hardware or FPS benchmark. The regional shader wind samples the shared model at the world origin, so expanding or panning never slides a wave seam. Three periodic Fourier phases wrap at exactly 48 seconds; wind evolves over a longer period. Rebuild ordinarily without the test target before export. Include all three resources under `res://assets/landscape/water` in selective exports.
