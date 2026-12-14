# Evidence and limits · 2026-12-14

## Mechanical checks

| Check | Observation |
|---|---|
| Baseline and replay | 509 input files matched. Four patches reproduced all commit and tree IDs. Strict whitespace and clean status passed. |
| Legacy controls | 6,396 assertions, 1,536 seeded recipes and 144 boundary cases. All 19 original export files were byte-identical across the previous delivery, baseline, final code and replay. |
| Catalogue | 298 checks. All 34 P0 keys and 13 room positions, sizes, rises, source colors and visual centers matched the supplied CSV and JSON. Eight hall bed assignment masks, three cumulative site phases, invalid IDs, fixture refusals, replay, order and cache checks passed. |
| Independent audit | All 50 GLBs matched frozen position, normal and index bytes, material references, role transforms and mesh sharing. Replaying the commits and combining the independent source with the v1 controls each reproduced 101 files byte for byte. |
| Game and offline tests | .NET 11.0.100 Debug build, zero warnings and errors. 989 core checks passed. An initial SQLite backup failed at the long fixture path. A short working directory fixed it. The sandbox blocked the loopback mock listener, so the same offline assembly ran with local listener access. |
| Native | Godot 4.7.2 stable ed1daf0bf. Headless import and Forward+ Vulkan 1.4.351 on RTX 4070 both passed. The native receipt records topology, winding, AABBs, material checks, resource sharing, placement and capture data. |

The initial dry replay caught a newline-only Godot ignore file. Stage D now uses an empty marker. A fresh extraction passed the complete strict replay. No inherited file changed.

## Geometry and native images

The kit origin is independent of the lab floor lift. House sleep and chest visual centers export to approximately (0.23, 0.06698028, 0.165) and (0.50, 0.09568611, 0.48). Furniture envelopes and all indexed roles are checked separately. The fixed floor-space test expands occupied rectangles by 1.5 logical units per side and finds a reachable edge for each piece from the open corner. This is a geometric proxy with no engine reachability or collision authority.

The shared scene uses the supplied camera direction, a 0.6 × 0.6 floor, filmic tone mapping, warm directional energy 2.1, ambient energy 0.32, hard 2048 shadows, bias 0.02 and normal bias 2.0. The shadow range increases with framing. Room details and aperture tests also use the localized fog profile. The gallery has flat test grounds. No production renderer or owner world was launched.

| Requested image | Native 3D readback | Measured floor diagonal | Nearest check |
|---|---|---|---|
| 1440 × 900 | 480 × 300 | 147.90015 px | 3×, zero mismatches on both grounds |
| 960 × 640 | 480 × 320 | 98.60010 px | 2×, zero mismatches on both grounds |

All 34 IDs are present in each calibrated frame. All 50 variants appear across the 17 captures. The seven labeled guide sheets reuse the native images. The 14 block proxy checks include floor contact at both feet, no standing overlap with furniture bounds, bed contact at the seat and head, and work beside the bench. An early central mannequin pose put a hall head probe over a pillow seam. The final pose accounts for each pillow length and retains the supplied socket positions.

Two angled rays passed through imported window triangles at the clear spans. The central mullion stopped a third. The separate physical shutter stopped all three. At a 0.01 raw luminance threshold, opening the shutter brightened 5,901 pixels. Disabling local mist changed 4,574 pixels. Disabling shadows with mist off changed 27,933 pixels. These counts include the whole view. The ray test is independent of the image differences.

## Observed costs

Maxima by family across this sample set are below. The times are the highest per-selection p95 in each family, in milliseconds. Each method used four warmups and 32 in-memory single-thread runs. Results include validation where performed and exclude IO and engine upload.

| Family | Vertices | Triangles | Surfaces | Neutral bytes | Resolve p95 | Restore p95 |
|---|---:|---:|---:|---:|---:|---:|
| Woodland | 1,738 | 1,228 | 3 | 49,080 | 3.6890 | 6.7172 |
| Item | 218 | 128 | 2 | 6,000 | 0.0886 | 0.5321 |
| Furniture | 416 | 256 | 3 | 11,520 | 0.1833 | 0.8066 |
| Shared subkit | 936 | 576 | 4 | 25,920 | 0.3256 | 0.7026 |
| Construction | 728 | 448 | 4 | 20,160 | 0.2882 | 0.5366 |
| Room including roles | 3,246 | 2,000 | 23 | 89,904 | 1.3340 | 5.9027 |

The five room layers together use 1,690 vertices, 1,040 triangles, eight surfaces and 46,800 neutral bytes. No authored geometry target was exceeded. Each part's cost is in `validation/parts.csv`. Neutral accounting uses 24 bytes per vertex and six per triangle. All 116 part occurrences total 1,071,408 bytes. Grouping by 41 shapes yields 432,024 bytes. Grouping by 51 complete render keys yields 518,280 bytes. There are 32 paint keys. The 64-entry cache retained 50 selections, with 50 misses followed by 50 hits. Small-capacity and byte eviction were tested separately. Managed allocation observations are in `validation/timing.json`.

Native parse and scene generation over 50 files measured 0.573 ms median, 2.376 ms p95 and 20.732 ms maximum. This includes first-use overhead and excludes the separate file digest and verification. It does not bound first upload. The 1440 scale scene's shared 480 × 300 viewport reported 146 visible draws, 143 shadow draws and 16,752 visible primitives. After 12 warm frames the 60 samples gave CPU 0.206/0.217 ms, GPU 0.244/0.246 ms and post-draw intervals 0.510/0.532 ms at median/p95. The small offscreen host had VSync off. These timings exclude capture readback and guide composition.

Godot reported 124,275,824 video bytes, 98,189,312 texture bytes and 8,452,104 buffer bytes for that isolated process at the sampled point. These counters include engine and review resources. They are neither additive nor per-asset VRAM measurements. Device-wide memory, upload stalls, first-draw latency, sustained frame pacing, gameplay FPS, Bionic, continuous motion, navigation and shared-model load were outside this test. No production capacity claim follows from these numbers.
