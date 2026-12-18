# What ran on Linux

This lane was based on Kitepost `66cba10e07df1334203b60f538386de3b894523a`. The flora production changes and proof sources are commit `cbf2ac6c0c1444c8f287b64fe578d12e82aaba24`; the build included the wind lane’s shared sampler. The landscape preview is opt-in. No provider, owner’s game, private save or external art was involved.

**Managed model and actual app compilation:** .NET SDK 11.0.101, 0 warnings, 0 errors. The test target ran 694 checks. Seed 4317 contained 187 genuinely generated tree/bush identities. Six families × four siblings produced 24 distinct stamps; the worst pairwise canonical-sibling silhouette overlap between two tree families or two shrub families was 0.624 intersection/union. All root origins, indexed triangles, finite normals, uncropped stamps, deterministic reruns, scale and resource bounds passed. Each recipe contains 188–432 triangles. All 24 stamps total 229,632 RGBA bytes, excluding engine texture/mesh/instance overhead. In 1,000 controlled identity samples for each test condition, 864 bank tests chose alder, versus 301 dry tests. These are selection-bias checks, not a population density or FPS measurement.

**Core regression:** A narrow build-glob exclusion at `55122dfb88a8adb3d245409c4e2fddda0913bb8b` keeps the standalone flora runner separate from the core runner. Both rebuilt with 0 warnings and 0 errors; the full default `tests/Fronglet.Tests.csproj` passed **1,100/1,100** checks, followed by the standalone **694/694**.

**Native rendering:** Godot 4.7.2 Mono, Linux software drivers. Tests created a fresh simulation (seed 4317, two mock adults, autosave off) and displayed the production PixelWorld over the densest naturally generated grove. The fixture did not hand-place props to improve the main comparison. Camera centre (1290, 330), 187 real plant identities and the counts in all 24 family/sibling slots matched across all three runs. With reduced motion on, drawing did not change the serialized simulation snapshot or random state. Moving a generated plant to a dry legal plot and restoring the snapshot preserved its family and sibling. Commands are in the [native reproduction instructions](../../../tools/landscape-flora/README.md).

| Route | Native checks | Original framebuffer screenshots | Machine-readable receipt |
|---|---:|---|---|
| Baseline 2D • GL Compatibility • 1440×900 | 8 | [Grove](evidence/control-2d-grove.png) · [Close](evidence/control-2d-close.png) | [JSON](evidence/control-2d-receipt.json) |
| Candidate 2D • GL Compatibility • 1440×900 | 9 | [Grove](evidence/candidate-2d-grove.png) · [Close](evidence/candidate-2d-close.png) · [24-stamp inspection sheet](evidence/candidate-2d-specimen-plate.png) | [JSON](evidence/candidate-2d-receipt.json) |
| Candidate 3D • Vulkan Forward+ / llvmpipe • 960×640 | 9 | [Grove](evidence/candidate-3d-grove.png) · [Close](evidence/candidate-3d-close.png) | [JSON](evidence/candidate-3d-receipt.json) |

The two matched 2D runs differ by ≥8 in at least one 8-bit RGB channel at 122,906 of 1,296,000 pixels in the grove view and 242,908 in the close view. This is a whole-frame A/B measurement, not an isolated plant mask or a quality score. The natural shots are unedited engine output; the explicitly labeled inspection sheet is not a gameplay screenshot. The 3D receipt separately checks a live plant's nonempty recipe digest and physical bounds.

**Still open:** Windows and target GPU frame pacing, memory under a larger population, artistic approval in motion, and integrated landscape comparisons with the other lanes. This lane does not change harvest rules, spawn counts, save formats or frozen visual checkpoints. No native GPU performance or universal playtest claim.
