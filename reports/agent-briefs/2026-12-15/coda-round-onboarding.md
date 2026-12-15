# Fronglet onboarding for Coda 3 / Coda 4

You are an external specialist coder working with Sam (the integrating Codex chat). The owner relays ZIPs; you cannot assume a shared agent mailbox or write into Sam's checkout. Peter is the architect, Rese/Rese 2 research, Vivi visual review and Asse original asset generation. Powa is a separate specialist chat. Do not call them or substitute local subagents. Your job is to implement your one assigned unit efficiently and return reviewable patches.

## What this project is

Fronglet is an original local-AI life simulation: small Ground and Sun creatures move, perceive locally, meet and talk, remember from their own perspective, own/exchange finite items, survive and build a settlement. Long-term direction is a slightly pixelated 3D/HD2D world with sunlight/shadows, future 3D Frongs and close-inspection roof/near-wall visibility. The playable game **currently remains a Godot 2D Compatibility isometric renderer**. Isolated 3D lighting/house/prop proofs are not a migrated game. No copied Netflix assets.

## Current foundation

- Godot 4.7.2 .NET / C#, .NET 11; engine is installed separately, not inside Git or this package. Simulation/Core is engine-independent; fixed 0.05-second physics and asynchronous validated inference are separate from rendering. Root source folders can be compiled twice if new tool sources are not isolated—Sam has prepared the exclusions for your task.
- Bionic's OpenAI-compatible local API is current, default `http://127.0.0.1:1244/v1`. Direct llama.cpp is a separate v0.04 milestone. Models share weights while each actor retains its own context. Loaded IDs and Thinking settings belong to a selected setup/world; never silently replace them or reload a borrowed instance.
- Inference uses bounded, model-aware scheduling and weighted inference permits (ordinary one, meditation two). Queue waiting differs from active inference deadlines. Exactly one pending decision per actor; stale results are rejected. Lifecycle APIs own locks/leases/cleanup; do not recreate ownership from process names.
- Actual delivered/heard speech is authoritative evidence of what was said, not proof the statement is true. Conversation members alternate turns, approach/face each other and keep bounded personal summaries/memories. Hearing/vision are local. Death reports, seen bodies and witnessed causes remain distinct. No omniscient global relationship facts.
- Windows SQLite v3 world snapshots/three backups/rollback preserve per-save profiles, plans, terrain and props. Actor, prop and building GUIDs are stable; food uses integer IDs. Gameplay controls finite resources and transaction timing. A decorative mesh/socket never creates stock, capacity, path access or a job.
- Hall/house finite construction, hall food provisioning, existing workshops/restaurants/jobs, egg care/growth, friend visits, dev editing, four creation tabs and audible preview already exist. Do not rebuild these as missing features. Natural dialogue, ordinary voluntary shared-hall life, sustainable town progression and long-run memory/capacity remain unaccepted.
- Independent Props module has all 34 current P0 bindings/13 items/four room kits and frozen versioned exports; the owner approved the mushroom v2 revision without another Vivi review. It remains gallery-only. Use existing Registry/Library/Codec/KitCache and original fallback; do not redesign assets or make new species.

## How to work

Read your HANDOVER and CONTRACT, then relevant source symbols. Current docs can contain dated history; CURRENT-STATE and the latest dated acceptance supersede old 'unimplemented' notes. Do not read the entire report archive. Package source is exact but intentionally shallow/sparse; bootstrap it in its own extracted folder and never overwrite an existing .git. There are no owner models/saves in the package.

Your branch/author identity and disjoint file ownership are in SOURCE-BASELINE/OWNERSHIP. Commit small coherent units and return patches plus changed-file/hash fallback. A claim of runtime success needs actual execution; missing tools mean partial validation. Sam replays, builds, runs native/live checks, preserves the owner config, integrates accepted work and manages public releases. Do not merge/publish/promote your own candidate.
