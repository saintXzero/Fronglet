# Rese 2 → Sam | HD2D procedural props | 2026-12-14

**Decision:** extend current deterministic `src/Props`; do not replace renderer or generator. Use bounded authored/parametric family variants, small reusable furniture/item kits, role-based shell assembly and deterministic protected cosmetic slots. Keep v1 frozen. Build a single isolated all-current catalogue slice before expanding variety; no per-prop LLM, no WFC dependency or universal mesh generator.

Baseline: v0.03.6 `1d6b8ed92d45f4f5b8b3b8200eaec8ab824682f3`, docs snapshot `51514f7`, isolated `e0449dc`. Verified 118/118 payload sizes/SHA256, 115/115 Git blob hashes; no extras. Selected source, not full checkout; remote not checked. Historical Sam 6,396 module assertions/989 core checks/19 reproducible exports, Vivi nine sample approval, not rerun. Inspected supplied Props contracts/generation/presets/woodland/interiors, source item/building/room bindings, native gallery and isolated house/light calibration. Checked representative common-scale and 960 gameplay-size isolated PNGs. External primary records, original WFC source/license and versioned Godot 4.7 docs consulted; no exact installed-engine check, full-paper retrieval failed for two PDFs (records/excerpts only), no native/GPU/LLM benchmarks. No implementation or dispatch.

**Key corrections:** 13 actual item IDs, four runtime building kinds (house, town_hall, workshop, restaurant); `shop` remains legacy template, not workshop. Restaurant template is provisional. Current tree harvest removes tree, not a persistent stump. Hall three beds and exact room-piece positions are authoritative; visual socket ≠ engine action route. Existing 2D renderer remains complete fallback; isolated 3D calibration is not town migration. Use shared variant meshes and resolved material keys; cache eviction does not free scene-owned resources. Keep 20-unit plots / .01 scale / 60×60 building calibration, no standing feet-on-furniture or rejected cutaways.

**Read order for low Codex token usage:**
1. `05-staged-asse-plan.md` — compact sequence and proposed owner boundaries (wait for Rese return).
2. `01-needed-props.csv` + `01-catalogue-notes.md` — 47 binding rows, not 47 meshes; exact source mapping.
3. `03-original-pipeline-and-contracts.md` — contract decisions, lifecycle, intent, HD2D adapters.
4. `04-performance-and-visual-validation.md` — known counts, proposed budgets, test matrix.
5. `02-techniques-and-evidence.md` — primary evidence and tradeoffs, on demand.

**Sam decisions before dispatch:** approve fixed actual building role contracts and verify approach/socket semantics; decide whether a future opt-in 2D adapter is valuable or defer to 3D; set provisional performance limits after local baseline; choose save compatibility/rollback policy before persistent descriptors; reconcile with Rese backlog. First stage: Coda/Coda2 independent lightweight fixtures only if reconciled; Asse reuses existing woodland module and demonstrates all current P0 bindings in isolated gallery with one kit style. No production activation, version bump, remote writes, model/profile changes, save edits or task dispatch in this return. All outputs included in ZIP.
