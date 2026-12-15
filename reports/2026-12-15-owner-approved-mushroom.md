# Owner-approved mushroom revision — 2026-12-15

The owner explicitly approved the revised mushroom's appearance and requested **no further Vivi review**. That instruction supersedes the pending-Vivi wording in Asse's original return, retained unchanged below. The narrow revision is technically validated and integrated; no new review package or approval request is needed.

## Change and compatibility

`Selection.MushroomV2()` requests generator revision 2 for `item.mushroom` only. It exposes a narrower warm-cream stem and a raised cap rim inside the original bounds. Apple, global palette, anchors/grip, scale and other designs remain unchanged. The frozen original and `Selection.For("item.mushroom")` remain generator 1 controls; old recipes are not reinterpreted. The new revision is available explicitly to future presentation integration. Current game rendering stays 2D and the prop library remains gallery-only.

Asse's two patches replay exactly to tree `78302c3d59cbc9db832cf6ed51329e0f7b9782ed` on the prior asset tree. All seven changed source/fallback hashes and 36 unchanged support files match. Integrated source head: `f93d354577e4ac10298ee800a43ec231f573eb39`. Original author metadata is preserved. [Original handover](agent-returns/2026-12-15-asse-mushroom/HANDOVER.md), [intake/integration](validation/2026-12-15-mushroom/intake-and-integration.json).

## Checks executed by Sam

- Module/tool builds pass with zero warnings/errors; **73 focused checks**, **298 catalogue checks** and **6,396 legacy assertions** pass.
- All **101 default catalogue exports** and **19 original v1 exports** retain their pinned bytes. All **eight pair exports** reproduce Asse's supplied samples exactly. [Parity](validation/2026-12-15-mushroom/parity-receipt.json).
- Fresh Godot 4.7.2 Forward+ / Vulkan / RTX 4070 imports three meshes/four paints, renders **four matched views** at 960×640 and 1440×900 on both grounds, and reports zero issues.
- Independent saved PNG CRC/decode/dimensions and all four exact integer-nearest pairs pass. The read-only geometry audit verifies glTF/frozen attributes, unchanged bounds/sockets/cap paint, explicit revision, preserved subpixel phase and captured stem evidence. [Pixel check](validation/2026-12-15-mushroom/pixel-receipt.json), [independent proof](validation/2026-12-15-mushroom/independent-proof.txt).

![Fresh native comparison: unchanged apple, legacy mushroom, approved revision](visuals/overhaul/mushroom-2026-12-15/pair-960-light-guide.png)

This is asset-only acceptance: the previous full game/core suite was not rerun because no simulation/inference/world implementation changed. No live model, navigation, gameplay FPS, town/shared-GPU capacity or new world renderer claim follows from these static views. The owner has closed the narrow appearance gate; the other scoped P0 static approvals remain intact. Real-world prop integration, roof/facade visibility, real 3D Frongs and live cognition gates remain separate backlog work.

Return ZIP SHA256: `b60116b7f8106b3253410689e02d1b7f0d8bbaf42efbf243fe855bfd67629f38`; all 82 payload pins/CRC pass. Original return and fresh evidence are archived. Owner configuration/model/save preferences, v0.03.6 and its tag are preserved; no remote writes or default/production activation.
