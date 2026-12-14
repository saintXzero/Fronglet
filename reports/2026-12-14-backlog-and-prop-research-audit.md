# Backlog audit and two-stage research round — 2026-12-14

Source/document audit of v0.03.6 (`1d6b8ed92d45f4f5b8b3b8200eaec8ab824682f3`), not a new playtest or benchmark. The main project remains `C:\Users\GPT-CODEX\Documents\Fronglet`, branch `feat/state-and-living-hall`. Its gameplay is 2D Compatibility with Bionic. The isolated lighting/house/tree experiments are separately checkpointed; they are not the playable renderer.

## Current outstanding work

| Workstream | Implemented foundation | Outstanding work and dependency |
| --- | --- | --- |
| Natural conversations | Delivered-turn queue, audible/local history, summaries, retrieval, conversation preview, compact prompts and narrow copying guards | Semantic mirroring, wrong-person answers and fabricated experiences remain. Current capture still flattens GUID-attributed lines into name/delimiter strings (`Simulation.cs`, `ConversationMessages.cs`, `TaskPrompts.cs`). Rese 2 previously proposed typed transient transport; it remains a hypothesis, not a measured semantic fix. Preserve current controls and independently evaluate a bounded repair. |
| Voluntary shared-hall life | Finite harvesting/construction, stock, three hall beds, personal food and provisioning/meal offers | Demonstrate a real noncontributor beneficiary, legitimate refusal and conserved supplies. In the latest documented diagnostic, all six captured meal offers went to the contributor; no offer to another actor was captured. Diagnose discovery/eligibility/dispatch before changing willingness or forcing cooperation. |
| Sustainable town progression | Autonomous hall/house offers; observer-placed functioning workshops/restaurants; bounded saved food-sharing, friend and settlement tasks | Reliable unforced completion, multi-builder contention and a sustainable resource loop. Autonomous workplace founding, broader dependencies and coordinated production remain future work. Reconcile existing task authority before proposing a general planner. |
| Procedural props in the game | Separate deterministic module, six presets, three actual mesh generators, frozen descriptors, bounded cache, GLB export and standalone gallery | Expand coverage and connect it safely to placement/rendering, instance lifetimes, saved descriptors, state changes and interaction envelopes. Building presets are templates only. There is no live-world renderer/save/collision/harvest adapter or LLM builder integration. Research must precede the broader Asse assignment. |
| HD2D presentation | Isolated shared-source house and real 3D/pixel/shadow/window-light lab; nine sampled procedural props and bounded lighting finish reviewed by Vivi | Whole-world terrain/house/prop integration, occupant readability, moving-camera stability, town-scale rendering and shared-GPU measurements. Real 3D Frongs rendered through a pixel filter are the eventual target, not a delivered rig/animation system. Rejected A/B/C furniture cutaways remain rejected and disabled. |
| Sustained model capacity and memory | Inference permits, fair scheduling, admission/deadlines, ownership/cleanup, current-setup preflight/capacity lab; optional tracked graphics-memory readout | Long Thinking/mixed-model soaks, 40 moving actors, shared graphics/inference pressure and long memory/cleanup behavior. Godot counters are estimates, not total-device VRAM or available LLM headroom. No safe population follows from an old 50-context test. |
| Lifecycle, physical and social expansion | Egg care/hatching/juvenile growth, local hearing/vision, causal emotions, testimony/proof, personal inventories, finite barter, injuries/death and subjective influence | Reproduction/aging/Sun lineage; complete prop/wall routing and visibility; spontaneous trade; general forensics/fire response; eventual autonomous violence, institutions, gates and speaking platforms. Research these as dependent future work, not authorization to implement deferred politics or combat. |
| Runtime and delivery | Source launchers, shared Godot installation, per-world profiles, checkpoints/three-backup rollback and tested normal close | Direct llama.cpp is reserved for v0.04. Standalone portable/cross-platform packaging, wider DPI/input/audio testing and deliberate production promotion remain separate tasks. Do not mix the backend switch into this prop research round. |

## Existing features that must not be assigned again as missing

The five-action pause menu; save/load/settings; world/model/personality/conversation tabs; per-type personality defaults and dev editing; audible text-only preview; named setups and CRT model startup; eight-direction sprites, nearby tiny names and selection outline; persistent word sounds 1.0/2.0; local observation/death beliefs; friend visits, Planning inspector and rollback all exist. Egg care and finite hall/house construction also exist. Quality, broad device coverage and long-run behavior remain separate from implementation status.

## Prop catalogue: starting inventory, not an approved all-assets specification

| Family | Current source evidence | Research coverage needed |
| --- | --- | --- |
| Terrain vegetation/minerals | World prop kinds `tree`, `rock`, `bush` in `Simulation.cs`; procedural `small-deciduous`, `fieldstone`, `leafy` | Species/shape variation; harvest/depletion states such as stumps/logs where justified; visual bounds versus logical footprint. Reeds/flowers/ground clutter are candidates, not new resources. |
| Materials and handheld items | `ItemCatalog.Kinds`: timber, stone, axe, knife, weapon, fishing_rod, plus seven foods | Shared geometry/icons, world piles and future grip sockets; quantity and ownership remain simulation data. Decide which need procedural variation and which should be authored reusable pieces. |
| Food | apple, berries, mushroom, bread, raw_fish, cooked_fish, stew | Ground, carried and plated representations; no invented nutrition, stock or food-source links. A decorative bush is not automatically a berry supply. |
| Furniture/storage/workstations | Beds, chest, crate, meal/table, stove, anvil and tools in `RoomPresentation.cs` | Readable bed components, storage and workplace kits; preserve independent depth/occupancy and action sockets. Visual containers do not create storage capacity. |
| Building kits | Runtime house, town_hall, workshop, restaurant; procedural templates house, shop, restaurant | Shells, walls/openings/floors, foundations, interior kits and build states. Resolve `shop` versus `workshop` explicitly; a template is not an implemented gameplay building. |
| Construction and civic extras | Existing construction posts/material presentation; gates/platforms are future goals | Catalogue future needs without silently adding mechanics. Decide what can share primitives/kits and what is out of the first implementation. |

Characters/rigs, terrain generation, water, UI icons, particle/audio effects and static props have different responsibilities. A complete asset catalogue should cover their interfaces without forcing all of them through one mesh generator.

## Evidence and acceptance boundaries

- [v0.03.6 checkpoint](2026-12-14-v0036-progress-checkpoint.md): fresh build and lazy-hub/version check; previous subsystem tests are identified as historical.
- [December 5 follow-up](2026-12-05-agent-returns-review.md): semantic failures, contributor-only meal offers, accounting and unmerged cognition candidates.
- [Previous unfinished-work audit](2026-12-12-status-and-house-handover.md): gameplay source/evidence and older worktree status. Its house status is superseded by later reviews.
- [Prop integration](2026-12-13-prop-module-integration.md): 6,396 module assertions, 989 existing core checks, deterministic exports and native gallery. [Vivi approval](2026-12-13-vivi-prop-module-verdict.md) covers only three families at seeds 1/42/12.
- [Lighting finish verdict](2026-12-13-vivi-lighting-finish-verdict.md): bounded approval for owner review; not a whole-world renderer migration or shared-inference performance result.
- [Prior Rese 2 NPC recommendation](2026-12-13-vivi-rese2-intake.md): typed speech transport and independent hall-opportunity diagnostics are proposed, not implemented or semantically accepted.

## Requested sequence and ownership

1. **Now — Rese:** audit and prioritize the real backlog, reuse previous research, identify small useful programming candidates and their prerequisites. [Separate research brief](agent-briefs/2026-12-14/rese-backlog.md).
2. **Now — Rese 2:** research the complete needed-prop catalogue and a scalable procedural HD2D pipeline extending the existing module. [Separate research brief](agent-briefs/2026-12-14/rese2-hd2d-props.md).
3. **Wait for both returns.** Sam reconciles the recommendations and freezes shared boundaries.
4. **Only then:** issue independent light-programming assignments to external **Coda** and **Coda 2**, plus a staged broader procedural-generator assignment to external **Asse (asset)**. Do not dispatch these three implementation tasks in this round.

No local subagents, game code, assets, model/profile preferences, saves, renderer activation or version bump are part of this research preparation. Packages contain exact selected Git snapshots and evidence; they do not depend on an unpushed local revision being available on GitHub.
