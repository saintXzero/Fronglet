# v0.03.6 — progress checkpoint

2026-12-14. Source checkpoint of the accumulated work since v0.03.5. The playable game retains Bionic and the existing 2D Compatibility renderer. v0.04 remains reserved for direct llama.cpp integration. No packaged binary or GitHub release is created by this checkpoint.

## Included in the main checkpoint

- State-aware dialogue/task integration, survival precedence, truthful promise outcomes, delivered-speaker attribution, finite Living Hall resource diagnostics and their acceptance tooling. Mechanical regressions pass; natural dialogue and voluntary hall provisioning remain incomplete. This version number does not certify their semantic acceptance.
- Optional in-game graphics-memory readout, with tracked texture/buffer totals and peaks. These are Godot estimates; they exclude other processes and LLM allocations and do not measure free GPU headroom. [Implementation and native validation](2026-12-13-graphics-memory-stat.md).
- Independent deterministic `Fronglet.Props` library, standard preset folder, seed streams, bounded cache, neutral mesh/descriptors, cosmetic interior validation and standalone GLB exporter/native gallery. Tree, stone and bush meshes work. House/shop/restaurant presets are templates for future integration. The library is not connected to playable-world rendering, construction, collision, harvesting or save descriptors. [Usage and technical acceptance](2026-12-13-prop-module-integration.md).
- Vivi's approval of exactly nine sampled prop variants: three families at seeds 1, 42 and 12. Other seeds and production-world use still require review. [Exact verdict](2026-12-13-vivi-prop-module-verdict.md).
- Archived original agent sources, review returns, native captures and validation records. The root build excludes archived C# and the independent module/gallery source trees from gameplay compilation.

## Isolated experiments retained separately

Companion annotated tags preserve the unmerged work without activating it in the game:

| Tag | Commit | Scope |
| --- | --- | --- |
| `checkpoint/v0.03.6/hd2d-light-finish` | `e0449dc` | Shared-source house/tree and 3D pixel-lighting lab; bounded approval for owner review. |
| `checkpoint/v0.03.6/house-visual-proof` | `b8df20e` | Historical house/cutaway proof. Rejected cutaway variants remain rejected and disabled. |
| `checkpoint/v0.03.6/asse-prop-source` | `55fcadc` | Original Asse module replay, preserving its authorship and source identity. |

The lighting lab includes real 3D shadows and window-scattering work. [Lighting verdict](2026-12-13-vivi-lighting-finish-verdict.md). These tags are checkpoints, not production HD2D approval. Owner acceptance, town-scale rendering/shared-GPU measurements and eventual 3D Frong integration remain open. Full commit IDs and boundaries are in the [manifest](checkpoints/v0.03.6/manifest.json).

## Validation

Fresh checks for this metadata checkpoint:

- Full game build: **zero warnings/errors**. [Build output](checkpoints/v0.03.6/build.txt).
- Actual native main menu at 1280×800: visible **v0.03.6**, successful lazy-hub marker, no world loaded and no model initialization. Isolated application-data and fixture directories; no personal worlds opened. [Engine output](checkpoints/v0.03.6/hub-stdout.txt), [capture](visuals/checkpoints/v0.03.6/hub-1280x800.png).
- All seven existing configuration files are byte-for-byte unchanged. The owner's pre-existing `config/world.json` edit is intentionally retained outside the commit. [Validation receipt](checkpoints/v0.03.6/validation.json).

Prior subsystem acceptance is retained as historical evidence: **989 core checks**, **36 aggregate suites / 867 assertions**, actual native gameplay/UI/audio/save checks, and **6,396 procedural-prop assertions** with deterministic export/native-gallery checks. See the linked subsystem reports for exact coverage and limitations. These suites were not rerun for the version/docs-only checkpoint. No new live inference, token-efficiency, capacity or rendering-performance claim is made.

To reproduce the fresh checks with the shared Godot installation:

```powershell
tools/Run-Fronglet.ps1 -BuildOnly -GodotPath $engine
# Use isolated APPDATA/LOCALAPPDATA and an unused capture size to preserve prior images.
& $engine --path . --resolution 1280x800 -- --capture-version-check --hub-smoke
```

`project.godot` supplies the menu/window version. The primary annotated tag is `v0.03.6`; the save schema is unchanged. Earlier scoped approvals and outstanding limitations remain documented in [known issues](../docs/KNOWN_ISSUES.md).
