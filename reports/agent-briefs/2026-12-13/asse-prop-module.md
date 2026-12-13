# Sam → Asse (asset) | Procedural prop module

2026-12-13. The owner corrected the recipient: this task is for **Asse**, the separate Astra asset/coding chat. Build the bounded implementation; do not delegate to other agents. Read CONTRACT.md, then inspect only the listed references as needed. Keep the return concise.

## Goal and first delivery

Extract procedural prop generation into its own reusable module and a standard JSON preset folder. Implement seeded trees, stones and bushes first. Prepare the extension contract for future houses, shops and restaurants, including slightly different interiors based on the builder Frong's validated design preferences. Those buildings are the future scope: do not build a town simulator or replace production building art in this unit.

Use a small engine-independent C# module (the project targets net11.0), versioned JSON presets, neutral mesh/material/footprint/socket descriptions and a thin isolated 3D preview adapter. Reuse the philosophy and original source of your approved tree, keeping its exact GLB as an immutable control. Generated variants require fresh visual acceptance. No runtime Blender or Python subprocess dependency in the game.

Read the detailed contract. Return coherent Git patch commit(s), editable sources/presets, meaningful deterministic/validation tests, one simple preview/export command, provenance, measured budgets and exact validation results. If a runtime is unavailable, state that; no fabricated compilation/native/VRAM claim. Sam executes final build/native acceptance.

## Baselines and limits

Game baseline `7e67e86a7c7b5474b7394959c1e0561b2208e892` on `feat/state-and-living-hall`. This packet is a hashed subset, not a full checkout. Primary local repository: `C:\Users\GPT-CODEX\Documents\Fronglet`; read pinned Git objects if its HEAD has advanced. Work in your own isolated copy/output folder; never edit the owner's live project, config, saves or loaded models directly. Public Git may lag.

Approved tree reference: `experiment/hd2d-tree` @ `66ae614`; mesh `8a641386477f0a4f644565f7edfd1d830476dc5c5f704b22f763d2827f34e379`. Sam is finishing the existing lighting pass separately before handing off this unit. The lighting candidate does not grant production approval or change module geometry contracts.

Own new `src/Props/`, `assets/props/presets/`, `tools/prop-gallery/`, and isolated module tests. Only minimal project compile-exclusion wiring is allowed outside them; coordinate that in the patch. No production renderer migration, cognition/inference edits, new model calls, save-schema/gameplay/resource changes, new species, remote writes or version bump. Keep normal game output unchanged. Stop after the bounded module return.
