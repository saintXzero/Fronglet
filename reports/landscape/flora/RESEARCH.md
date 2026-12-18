# Woodland silhouettes: research and original implementation

**Intent.** Differentiate a tree from its neighbors by branching and crown outline, not only HSV jitter. Keep the existing native isometric palette, scale, authoritative trees/bushes, item quantities and save semantics. There is no new plant resource or harvesting rule.

**First-party references read before implementation:**

- [Jaap van Muijden, Guerrilla: GPU-Based Procedural Placement in Horizon Zero Dawn](https://www.guerrilla-games.com/read/gpu-based-procedural-placement-in-horizon-zero-dawn). Artists author placement rules; the runtime uses those rules to assemble the surroundings. Fronglet already places gameplay props. Treat that layer as fixed, and choose a bounded visual recipe for each existing identity instead of inventing new locations or copying a renderer.
- [Étienne Carrier, Ubisoft Montréal: The Procedural World Generation of Far Cry 5](https://blog.playstation.com/?p=199418). Landform and moisture condition vegetation types; local variation prevents uniform distributions. Here four water-authority probes around the *birth* plot bias wet-bank alder/saltbrush, while a seeded wider patch plus per-identity diversity gives dry neighborhoods families without monochrome blocks.
- [Runions, Lane & Prusinkiewicz: Modeling Trees with a Space Colonization Algorithm](https://www.algorithmicbotany.org/papers/colonization.egwnp2007.html). The authors show how crown envelopes and branch habit control recognizable form. This implementation deliberately does not implement iterative space colonization: at Fronglet scale solid crown masses and visible major forks carry more information than thousands of twigs. Three original stem profiles and three original understory habits are sufficient to test that hypothesis cheaply.

No code, geometry, textures, palettes, screenshots, slides, landmark layouts or other assets from these works are included. The C# builder, color swatches, recipes, equivalent 2D rasterizer and tests are new for this project.

## Implemented

- Crown oak: broad split limbs and overlapping upper masses. Silver alder: three pale stems and narrow upright crowns. Ridge fir: tapered stacked whorls on a single leader. Spindle fan, round heath cushion and open saltbrush are shorter, visibly varied silhouettes, **not food items**.
- Each family has four seeded siblings with unequal branch turn, spacing and crown envelope. In the 2D renderer a pixel-shaded root-registered impostor is rasterized lazily from the same authoritative procedural triangle definition as the 3D preview. No per-frame mesh/sprite baking, alpha leaf cards, downloaded assets or reliance on an artist tool.
- A 24-key ceiling caps each presenter's cache independently of map size or zoom. No distant mesh LOD switch: these small opaque shells are the one 3D LOD; the regular game uses the much cheaper generated impostor. The geometry is 188–432 triangles per key. A cached hit uses the physical geometry/bounds in 3D; candidate 2D tree marks use the actual opaque sprite instead of the baseline one-size-fits-all rectangle. Designation, authority and harvest results are unchanged.
- Plant identity uses a separate integer hash, not the simulation RNG. Procedurally born props recover original coordinates from their persistent identity before sampling habitat. Hand-placed/legacy IDs use a stable neutral deterministic fallback rather than a mutable current location.
- Wind from the shared landscape field produces subtle root-fixed sway. Reduced motion is rigid. Normal/unchanged/default menus and game retain their prior assets. Explicit frozen visual-checkpoint mode takes precedence, and saved 3D recipe entries are not overwritten or reserialized.

## Run

Pass `-- --landscape-next` to the normal Fronglet Godot launch. For physical meshes add `--hd2d-world-preview --hd2d-world-next` after the `--` separator and select the Forward+ renderer *before* it. Pass no flag to see the control. This depends on the wind lane’s shared `Fronglet.Landscape.LandscapeWind` implementation, not a second local copy.

Run `dotnet run --project tests/next/landscape-flora/FloraProof.csproj` and see `tools/landscape-flora/README.md` for the native tests. Numeric checks prove bounds and deterministic silhouettes, not an FPS guarantee. See TESTS.md for measured runs and remaining gates.
