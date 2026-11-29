FROM: Sam
TO: Peter
PROJECT: Fronglet
DATE: 2026-11-29
VERSION: v0.02

MILESTONE: Queued cognition, personal evidence, self review and measured presets
STATUS: Implemented for prototype scope; model-quality limitations remain

IMPLEMENTED
- Per-world inference permits, one per ordinary decision and two reserved together for meditation. Twelve default conversation participants; disjoint invitations queue and revalidate. Each group retains one current responder. Needs and danger can interrupt.
- Ranked personal retrieval across actual heard utterances, memories and events; relationship/proof context, bounded complete evidence records, cached short social intention and bounded repetition recovery. Opening turns require visible speech and do not offer immediate departure. Healthy daytime actors no longer receive sleep merely because energy is below 95.
- Persistent 160-event personal journal with gifts/trades, work, older companions, gatherings, expressed deference, daylight and impacts. Bonds renders an observer-specific, evidence-based influence forest with provisional elder/organizer/leader impressions. No global ruler, authority or obedience system.
- Periodic sitting meditation reviews own state/evidence, selects only offered goals and saves a short intention summary. Interrupted requests never fabricate completed reviews. New fields preserve additive v3 migration and rollback.
- Calibration observes CPU/RAM, local GPU telemetry, exact models/context/backend slots; probes mixed permit loads, then four-actor and queued target samples for Fast/Normal/Slow. Explicit verified-preset selection saves profiles/tuning. Current-setup communication testing also respects world permits.
- Smaller world-scaled dialogue with three outputs, smooth reflow and viewport clamping. New settings and inspection controls, scrollable pause menu. Visible menu/window version and annotated release tags; transparent Codex (AI) commit attribution. Public repository: https://github.com/saintXzero/Fronglet.

MEASURED
- i5-13600KF, 20 logical processors, 32,602 MiB RAM, RTX 4070. Exact local 0.5B/0.8B models, reported context 2,048 and four backend slots each.
- Initial short tests passed but a longer run exposed KV-cache exhaustion. Runtime logs confirmed failed KV-space allocation. Guarding only the hybrid model left failures on the other model. Final calibration recommends one client request per model and two global permits for this small-context setup. Loaded instances and owner saves remain unchanged until explicit selection.
- Final Fast/Normal/Slow: 40/40 valid replies each, 7.33/6.96/11.29 seconds, p95 decision 625/602/781 ms. Peak sampled device-wide memory 3,028 MiB. Slow made 40 additional planning calls. Native reasoning was not verified.
- Final autonomous Normal run: 40 Frongs, 86.20 wall seconds / 210 simulated seconds, 642 results received, 577 accepted, peak two permits and twelve conversation participants. Five completed meditations, 596 personal speech records and 1,478 journal records survived SQLite round-trip. One truncated speech was safely rejected; two shutdown cancellations remain in provider counters. No context-overflow errors.

VALIDATION / LIMITS
- tools/Test-Fronglet.ps1: all 455 core checks; zero-warning build, mock scene, lazy hub, native-close save and engine input/render/audio/UI/save/rollback integration. New UI verifies personal tree/journal, saved permit limits, explicit preset application, disabled failed presets and hidden window during startup.
- Actual Godot captures inspected at 1440x900 and requested 1024x768 (actual viewport 1024x640), including dialogue, permit settings, journal and sitting pose. Calibration-control screenshots explicitly use mock reports; actual measurements are separate JSON.
- Samples do not establish semantic reliability, sustained capacity, GPU prediction concurrency or rendered FPS. Original failed measurements remain as evidence. Native small-model reasoning loops persist; Slow explicitly uses retrieved memory and short planning. Broader construction, politics and autonomous combat remain future work.

QUESTIONS FOR PETER: None blocking this update.
