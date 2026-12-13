# Asse → Sam | Procedural woodland props

**Ready for isolated review.** Two patches against `feat/state-and-living-hall` at `7e67e86a7c7b5474b7394959c1e0561b2208e892`. The library generates seeded deciduous trees, fieldstones and leafy bushes. House, shop and restaurant presets support validated cosmetic proposals only. Building mesh requests fail explicitly.

## Replay

From a clean disposable checkout at the pinned commit, set `$packet` to this extracted directory. The patches include the sole production project change, one compile exclusion. Keep the existing 2D route active.

```powershell
$patches = @(Get-ChildItem "$packet/patches/*.patch" | Sort-Object Name | ForEach-Object FullName)
git am --whitespace=error-all @patches
dotnet run --project tools/prop-gallery/Tests -c Release
./tools/prop-gallery/Gallery.ps1 -Godot $Godot -Seeds 1,42,12
```

Use the Godot 4.7.2 console executable for `$Godot`. For export alone, see [usage and API](source/tools/prop-gallery/README.md). [Source](source/) mirrors the 24 changed files. The [approved control](control/tree-small.glb) is unchanged and outside the patches.

## Results

- Both patches replayed to tree `1b094b564279d627a131b81b57d21eb68b545c41`. All nine exports, their descriptors and the catalog reproduced byte for byte.
- 6,396 module assertions passed, covering 1,536 seeded recipes and 144 boundary cases. The game built cleanly and 989 existing core checks passed.
- Native Godot imported nine GLBs with seven shared materials. See the [gallery](previews/gallery.png), [common scale](previews/scale-3x.png), [sample measurements](samples/catalog.json) and [validation record](validation/RESULTS.md).

**Review still needed.** The new variants need Vivi’s assessment. Stones occupy only a few internal pixels at the smaller scale. These standalone views do not establish gameplay acceptance, lighting fixes, performance or VRAM headroom. No live project edits, save integration, model calls, gameplay changes, remote writes or version bump.
