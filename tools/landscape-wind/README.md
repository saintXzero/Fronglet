# Landscape wind checks

An original, presentation-only, stateless field. Opt in using `-- --landscape-next` after the engine arguments. No world schema, baseline renderer mode, menu, Bionic profile or simulation RNG changes.

## Sample

`Fronglet.Landscape.LandscapeWind.Sample(seed, world.Time, absoluteX, absoluteY, reducedMotion)` returns a horizontal unit vector **toward** the movement, plus 0..1 strength, instantaneous gust, cloud and visible-motion channels. Simulation X/Y are horizontal; the mesh presenter uses X/Z in metres (divide game coordinates by 100). A grass tile, wave patch or canopy can reuse `var field = LandscapeWind.At(seed, world.Time)` followed by `field.SampleAt(x,y)` rather than rebuilding the weather profile for each point. Sampling at an anchor position is appropriate for slowly changing cloud overcast. The field is deliberately not a gameplay wind-force service.

Use the saved world clock, not a local node timer, the camera origin, frame index, wall clock or gameplay RNG. Reduced motion zeros **Motion01**, not the underlying weather. Paint a still pose or no moving particles for reduced motion; position and sunlight can still inform a readable static scene. The emitted interface can be reused for future rainfall and atmospheric effects but makes no claim to simulate local meteorology, storm forecasts, air collision or real-world wind speed.

Each seeded weather interval has a horizontal heading, speed and cloud regime. Adjacent intervals crossfade continuously along the shorter angular arc over 128 sim seconds. Broad curved fronts move downwind with narrower ripples superimposed; no texture occupancy or per-particle simulation is required. The epoch key repeats after 1,048,576 intervals (~1,553 sim days). The visual sky cover and gust may correlate but severe weather is not forced whenever gust strength peaks. Current classic-isometric integration drives rooted pollen/fireflies and stove smoke only while the opt-in flag is present. Other production integrations use this same field from their own renderer branches.

## Reproduce

From repository root, with the appropriate .NET 11 SDK and a full Godot 4.7.2 **.NET** installation already configured:

1. `dotnet run --project tools/landscape-wind/WindChecks.csproj`: tests production code in Fronglet.Core for limits, signed chunk and epoch boundaries, smooth wind veer, advection, order/sampling schedule, world RNG, transient/no-save-state and restored snapshot equivalence. Warming and counting managed allocations is not a GPU or FPS measurement.
2. Build the ordinary app first, then temporarily include the optional diagnostic script: `dotnet build Fronglet.csproj -p:CustomAfterMicrosoftCommonTargets="<absolute path to tools/landscape-wind/Proof.targets>"`. The app's normal project excludes this script. Import the project normally (`godot --headless --editor --path . --import`).
3. From a real displayed renderer, use `godot --path . --audio-driver Dummy --rendering-method gl_compatibility --resolution 960x640 res://tools/landscape-wind/wind-native.tscn -- --landscape-next --wind-out=<new-output-dir>`. Repeat without `--landscape-next` into a different directory for the original-presentation control. The fixture refuses to call a headless raster a native screenshot. It uses a disposable seeded model-free world, an existing restaurant, real full-frame viewport reads, and separately cropped smoke. It doesn't load an owner's save or contact a model service.
4. Rebuild normally (`dotnet build Fronglet.csproj -t:Rebuild`) to restore the stock runtime assembly without this optional diagnostic.

Native candidate proof intentionally compares the same isolated restaurant crop after re-entering the same saved timestamp, not two whole worlds with different IDs. Full-frame screenshots at different times also include other independent world effects. The mode-off control checks that the new wind emitters did not run; the old ambient clock is not expected to reproduce a wind sample. Hardware, Windows and export acceptance remain separate.
