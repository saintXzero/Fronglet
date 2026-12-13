# Procedural prop module — integration and acceptance, 2026-12-13

Asse's independent prop library and standard presets are integrated into the main project. The playable renderer remains on its existing art; generated 3D variants are **gallery-only; Vivi has approved the nine sampled examples** ([verdict](2026-12-13-vivi-prop-module-verdict.md)). No live-world construction, model calls, save-schema change, backend migration or release/version bump is part of this unit.

## Code and presets

- `src/Props/Fronglet.Props.csproj`: engine-independent .NET 11 library; stable per-field seeded streams, immutable resolved descriptors/recipes, geometry validation, bounded LRU cache and cosmetic interior validation.
- `assets/props/presets/trees`, `stones`, `bushes`: editable bounded v1 presets generating actual meshes. The six current preset IDs are allowlisted; new IDs/generator families require deliberate code/version support.
- `assets/props/presets/buildings`: house, shop and restaurant **template-only** data. Cosmetic palette/layout/decor choices validate against protected roles, exact reference bed/chest sockets and reserved access. Building mesh requests fail explicitly. No LLM is called and no occupancy, inventory, job or construction cost is granted by a recipe.
- `tools/prop-gallery`: exporter, standalone native gallery, API usage and module tests. The main project excludes these new C# trees from normal compilation. There is no live render-loop integration or per-frame generation.

Descriptors freeze choices, palettes, bounds contracts and versions; restoration does not consult the current preset or reroll a seed. This serialization API is tested independently; actual world-save descriptor storage/integration remains future work. Cache use is per generation queue and bounded (1–128 entries), not an implicit thread-safe global cache. Eviction releases cache references; scene/caller-held resources remain their responsibility.

Asse authored the delivery; supplied Git author metadata is preserved. Original patch commits `24160b6f` and `55fcadcf` replay to exact tree `1b094b564279d627a131b81b57d21eb68b545c41` at baseline `7e67e86`. Main integration commits are `5e0b16d` / `2cf6604b`; all 24 changed file blobs matched the tested replay at import. Sam subsequently added a report-source compile exclusion; the other 23 delivered files remain unchanged. The original source/control/provenance is archived in [Asse's return](agent-returns/2026-12-13-asse-prop-module/HANDOVER.md). Approved control GLB `8a641386477f0a4f644565f7edfd1d830476dc5c5f704b22f763d2827f34e379` remains unchanged.

![Fresh native seeded prop gallery, separate from gameplay](visuals/overhaul/prop-module-2026-12-13/gallery.png)

## Checks executed by Sam

- Both patches replayed with whitespace errors rejected; final commit and tree IDs match the supplied baseline replay. All 56 manifest payload hashes/lengths and the return ZIP CRC pass. The source mirror matches all 24 replayed files.
- **6,396 module assertions pass**, including 1,536 seeded recipes, 144 boundary cases, golden stream/recipe fixtures, generation-order independence, preset/descriptor round-trips, saved choices after preset edits, geometry/index/normal/budget rejection, cache reuse/eviction and protected interior/clearance/refusal cases.
- The game and core-test binaries build with **zero warnings/errors** using the shared local Godot packages. All **989 existing core checks pass**, from a fresh short scratch directory with tracked default config and loopback mock fixtures. No live inference flag or real model loading was used.
- Evaluated root Compile items: 58, with no module/gallery C# accidentally included. A final main-project inspection after archiving caught nine documentary C# copies in the default glob. Excluding `reports/**/*.cs` restores the intended 58-file compile list. The final main build also has zero warnings/errors; archived source cannot become gameplay code.
- Standalone Godot 4.7.2 Forward+ / Vulkan / RTX 4070 imports/renders nine props, validates the hashes, transforms, bounds, normals, winding, counts and opaque matte materials, and shares seven material IDs across these fixed-palette examples. All **19 GLB/descriptor/catalog exports reproduce byte-for-byte**.
- Sam's additional native fixture compares the original approved tree with three generated trees at identical close camera/light state, then renders stones/bushes and all samples at a common native scale. Directional/ambient inputs use the approved lighting finish; the gallery has its own continuous Y=0 floor/camera and no house/window/fog. This is not a full light-lab reproduction or a gameplay-world screenshot.
- **12 saved raw/output pairs** pass exact integer-nearest pixel equality. Eleven matched-fixture raw hashes match their native receipts; the original gallery's common-scale pair has no incoming decoded-hash pin, so its hash is recorded independently. Native gallery labels use full-resolution text and are not part of that pair count.

An initial local package-feed path was corrected before the successful build. Sam's first supplemental capture attempt targeted a sandbox-read-only worktree output; it was rerun into writable scratch and the accepted log is error-free. Neither was a module-source failure. Asse's Blender/BVH checks and alternate validation are preserved as supplied reports; Sam did not independently repeat those tools.

## Native review and remaining gates

[Actual approved-control/variant common-scale render](visuals/overhaul/prop-module-2026-12-13/common-scale-control-and-variants.png). Order: approved control; trees seeds 1/42/12; stones seeds 1/42/12; bushes seeds 1/42/12. The common frame uses 49.3 internal pixels per diagonal .6 house footprint and 3× nearest output. Close views use one fixed magnification per family; do not compare those family rows as equal-world-size illustrations.

Vivi has approved the nine sampled variants' silhouette, material/readability and coherence with the control in this isolated gallery. Small stone/bush readability on actual textured terrain and other seeds remain future checks. The old exact-tree approval does not automatically approve a new generated variant or the entire seed space. No full-town/LOD/shimmer, physics/navigation, moving-camera or shared-GPU/LLM capacity acceptance is claimed. Engine-independent array/index byte counts are not runtime VRAM. No performance gain was measured by Sam.

Current measured corpus: trees 1,228 triangles / 1,712–1,758 vertices / 3 materials; stones 112 triangles / 192–204 vertices / 2 materials; bushes 480 triangles / 656–696 vertices / 2 materials. No textures. Cross-platform floating-point stability is explicitly limited to the tested .NET 11 Windows x64 fixtures until revalidated elsewhere. Actual gameplay placement, harvesting/collision envelopes, persistent world descriptors and model-originated design plans are future integration tasks. Future renderer material pooling must account for complete resolved palette properties, rather than assuming a shared material ID always has the same edited color.

## Use

From the main repository root:

```powershell
dotnet run --project tools/prop-gallery/Tests -c Release
dotnet run --project tools/prop-gallery/Export -c Release -- work/my-props 1 42 12
./tools/prop-gallery/Gallery.ps1 -Godot 'C:\Users\GPT-CODEX\Tools\Godot\4.7.2-mono\Godot_v4.7.2-stable_mono_win64_console.exe' -Seeds 1,42,12
```

[API and preset editing](../tools/prop-gallery/README.md). [Example tree preset](../assets/props/presets/trees/small-deciduous.v1.json). [Validation and frozen-export evidence](visuals/overhaul/prop-module-2026-12-13/export-validation.json). Native source/receipt and full reviewed code are included in the separate Vivi package; no engine, caches, personal configs, saves or weights are included.
