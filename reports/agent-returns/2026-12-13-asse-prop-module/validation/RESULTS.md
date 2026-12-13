# Validation record · 2026-12-13

## Provenance and replay

Sam's packet SHA-256 is `d71ffa1c11d021f1d21532338ec275061a1e5b969b6910bb0c55c2da46df2795`. Verified all 23 payload hashes and all 17 Git blob comparisons. The isolated repository was based on `7e67e86a7c7b5474b7394959c1e0561b2208e892`, tree `551f18679a9cb2e724e273a82a0c42b348bb8438`. The live checkout had advanced. No integration into its newer HEAD was attempted.

| Patch | Local commit | Verified tree |
|---|---|---|
| 1 · Library, presets, tests and exclusion | `24160b6f8563e50588f1a8b8fef70f84f7bd8cdd` | `d4f463243d128cdeb1a380d3bd2279ed57ad90e3` |
| 2 · GLB export, gallery and usage | `55fcadcf5f54ca6ab0b9aa73c1ef6177e4f0bc17` | `1b094b564279d627a131b81b57d21eb68b545c41` |

Ran `git am --committer-date-is-author-date --whitespace=error-all` in patch order with the pinned repository's AI author identity, then `git diff --check`. Both commit and tree IDs matched. Different committer identities or times can change commit IDs. Compare tree IDs. [Changed paths](changed-files.txt) match the editable source mirror.

Asse (AI) adapted the original tree profiles from `experiment/hd2d-tree` at `66ae614ec5a51ec1523ddc27643f56552db3c7ac`. The approved control SHA-256 is `8a641386477f0a4f644565f7edfd1d830476dc5c5f704b22f763d2827f34e379`. The house sockets and furniture footprints came from the same commit's `house-source.json`, SHA-256 `d773476d684e64c878250f751016bcf786401412241908e5296c5ff0965c1741`. Original stone and bush forms use no external assets. No Python or Blender runtime dependency.

## Reproduced checks

Windows x64, .NET SDK 11.0.100, runtime 11.0.0. The game build used the cached Godot 4.7.2 packages in an isolated offline feed.

```powershell
dotnet run --project tools/prop-gallery/Tests -c Release
dotnet run --project tools/prop-gallery/Export -c Release -- work/samples 1 42 12
dotnet build Fronglet.csproj -c Debug
dotnet msbuild Fronglet.csproj -getItem:Compile -nologo
dotnet run --project tests/Fronglet.Tests.csproj -c Release
```

- [Module run](module-tests.txt) passed. Every family had 512 distinct measured bounding boxes across seeds 0–511. The fixtures pin the PRNG choices and recipe hashes on this runtime. Replay included changed presets, permuted JSON and reversed generation order. Invalid descriptors, geometry, access strips and overlapping slots were rejected. A capacity-two LRU test verified two hits, four misses and two evictions before editing a material.
- Rebuilt both scoped projects and the root game. Game build reported zero warnings and zero errors. None of the 58 game compile items came from the new projects. The replay produced matching SHA-256 values for all 19 catalog, descriptor and GLB files.
- The initial default core run hit a SQLite backup path of 258 characters before sidecars. A shorter fixture directory passed that check, then the sandbox blocked the loopback mock listener. The same Release binary passed **989/989** from the short fixture with loopback enabled. To reproduce, put the pinned tracked `config/` under a short scratch path, set that path as the working directory and run `dotnet "$checkout/tests/bin/Release/net11.0/Fronglet.Tests.dll"`. No live flags or personal data.
- Ran `./tools/prop-gallery/Gallery.ps1 -Godot $Godot -CheckOnly` and the rendering command in the handover. [Runtime log](gallery.log) and [receipt](native.json) show Godot 4.7.2 Forward+ with Vulkan on RTX 4070. Bounds, hashes, indices, normals, winding, material parameters, counts and identity transforms passed. The nine exports share seven opaque matte materials.
- Independent Blender 5.3.1 reimport and triangle BVH checks on these same nine GLBs found closed, positive-volume shells, no detached components and no nonadjacent self-intersections within a shell. Each tree has 20 shells, stone 2 and bush 10. Intentional overlaps join adjacent masses.
- The common-scale [raw 480 × 108 frame](../previews/scale-raw.png) was rendered separately from the close gallery. Every one of 466,560 pixels in the 1440 × 324 display matched its nearest source pixel. Columns follow seeds 1, 42, 12. Both previews show the standalone gallery, with no gameplay, house or lab integration.

## Geometry budget

Actual minima and maxima over 512 seeds per family. Attribute bytes count two float32 XYZ arrays per indexed vertex. Each triangle has three uint16 indices. These exclude file headers, padding, engine allocations and driver memory.

| Family | Height | Vertices | Triangles | Materials | Attribute bytes | Index bytes |
|---|---|---:|---:|---:|---:|---:|
| Tree | 0.329532–0.399787 | 1,712–1,758 | 1,228 | 3 | 41,088–42,192 | 7,368 |
| Stone | 0.040029–0.089540 | 192–204 | 112 | 2 | 4,608–4,896 | 672 |
| Bush | 0.095431–0.136062 | 656–696 | 480 | 2 | 15,744–16,704 | 2,880 |

Largest tree XZ radius was 0.145905, giving a conservative span bound of 0.291810. Foot radius reached 0.022000. The one-plot footprint carries no navigation claim. World-scale timing, VRAM and inference concurrency were not measured.
