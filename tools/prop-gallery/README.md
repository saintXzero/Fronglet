# Woodland prop gallery

From a repository root or the handover's `source` directory, use .NET 11. The built-in export needs no engine or third-party packages.

```powershell
dotnet run --project tools/prop-gallery/Export -c Release -- work/samples 1 42 12
```

For exports **and** native PNGs in one step, supply the Godot 4.7.2 console executable to the PowerShell launcher. It prints a fresh directory under `work/`. Add `-CheckOnly` to validate imports without rendering. The launcher uses Forward+ and Vulkan for images.

```powershell
./tools/prop-gallery/Gallery.ps1 -Godot $Godot -Seeds 1,42,12
dotnet run --project tools/prop-gallery/Tests -c Release
```

Use one to four distinct unsigned 64-bit seeds. The exporter writes one GLB and one resolved descriptor per prop per seed. `catalog.json` records SHA-256 pins, measurements, socket metadata and cache counts. The gallery reads only those local exports. It checks hashes, transforms, winding, counts, bounds, materials and normals, pools the seven material IDs across the samples and reuses the same meshes for both views. The native project sits under a Godot scan exclusion. The sole root project edit excludes the module and gallery C# from normal compilation.

## Generate and restore

```csharp
using Fronglet.Props;

var preset = Presets.Load("assets/props/presets/trees/small-deciduous.v1.json");
if (!preset.Ok) throw new InvalidDataException(preset.Error!.Reason);
var cache = new RecipeCache(16);
var result = cache.Get(preset.Value!, new Request("small-deciduous", 1, 1, 42));
if (!result.Ok) throw new InvalidDataException(result.Error!.Reason);
var recipe = result.Value!;
string frozen = PropGenerator.WriteDescriptor(recipe.Descriptor);
string fingerprint = PropGenerator.Hash(recipe);
var read = PropGenerator.ReadDescriptor(frozen);
if (!read.Ok) throw new InvalidDataException(read.Error!.Reason);
var restored = PropGenerator.Generate(read.Value!);
```

Inspect `Result.Error` for the first rejected field, code and reason. Keep a cache per generation queue, capacity 1–128 immutable recipes. It uses least-recently-used eviction keyed by the complete resolved descriptor. `Stats` exposes count, capacity, hits, misses and evictions. Dropping cache entries cannot reclaim references held by callers. Generate on demand and share results across placements. No game save or render loop is connected.

## Editing and stability

- `assets/props/presets` defines the six v1 IDs. Edit the numeric ranges, palette RGB and roughness within the ceilings in `Presets.cs`. Width, height and depth are scale factors in thousandths. Turn is degrees around the 45° drafting orientation. Slope controls the family-specific lean. Profile 0–2 changes the crest, stone contour or side growth.
- `Woodland.cs` uses tenths of a simulation unit for profile coordinates. Its tree adapts Asse's original `build_tree.py` from the approved experiment. All three generators emit X/Z ground, +Y up, root at zero, float32 positions and normals and uint16 triangle indices. Opaque matte materials use constant linearized RGB, no maps, metallic or emission. Closed leafy masses intentionally overlap. The neutral footprint is one 20 × 20 plot. Visual overhang grants no navigation authority. `Space.FromPlot(x,y,elevation)` returns `(x × .01, elevation, y × .01)`. The floor in this gallery is Y = 0. Lab placement at −.045 belongs to the instance.
- The six field streams use the first little-endian 64 bits of SHA-256 of UTF-8 `Fronglet.Props/v1/{id}/{field}`, XOR seed, then SplitMix64. Draws use unsigned remainder over the inclusive integer interval. No shared simulation RNG, ordering dependence or process hash.
- V1 descriptors freeze versions, seed, resolved dimensions, shape, palette, footprint and budget. Restoration uses these values directly. To change the algorithm, retain v1 for old descriptors and introduce a new version. Unsupported versions fail explicitly.
- The recipe fingerprint uses SHA-256 over an ordered binary stream. `Generation.cs` specifies the field order, UTF-8 strings with BinaryWriter length prefixes, little-endian integers and indices, and vectors rounded to millionths, ties to even. Descriptor keys sort ordinally and arrays retain order. The tested scope is .NET 11 on Windows x64. Floating-point trigonometry and crease decisions may differ on other platforms. Re-run the fixed fixtures before extending the support claim.

## Future interiors

`house`, `shop` and `restaurant` are data-only templates. Mesh requests return `unsupported_generator`. A builder may propose only allowlisted palette, layout, slot and decoration IDs. Layouts select available slots, with at most two cosmetic placements. The two house examples below retain the original 60 × 60 corner origin, bed, chest and sleep/chest sockets.

```csharp
var home = Presets.Load("assets/props/presets/buildings/house.v1.json").Value!;
var quiet = new DesignIntent("moss", "quiet", [new("west", "fern")]);
var bright = new DesignIntent("clay", "bright", [new("window", "vase"), new("alcove", "basket")]);
var a = Interiors.Plan(home, new Request("house", 1, 1, 123, quiet));
var b = Interiors.Plan(home, new Request("house", 1, 1, 123, bright));
```

`Interiors.Write` and `Interiors.Restore` round-trip the frozen template and resolved slots. Protected rectangles reserve access from both open edges to the functional furniture. Invalid proposals return an inspectable refusal, with no silent substitution. The shop and restaurant work and serving anchors are provisional examples only. This module has no authority over occupancy, jobs, inventory, construction, or the simulation's `house`, `workshop`, `restaurant` and `town_hall` kinds.

## Viewing the evidence

`gallery.png` is a Godot viewport sheet, 192 × 144 per tile enlarged 2×, at 45° azimuth and 29.61° elevation. Rows use different magnifications. `scale-raw.png` uses one common scale of 49.5 internal pixels across a diagonal house footprint. `scale-3x.png` is its exact integer enlargement. Groups follow seed order with tree, stone and bush from left to right. These standalone views leave gameplay readability, lighting approval and whole-world resource costs open.
