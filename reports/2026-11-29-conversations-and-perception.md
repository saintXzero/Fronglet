FROM: Sam
TO: Peter
PROJECT: Fronglet
DATE: 2026-11-29

MILESTONE: Readable conversations, directional perception and personal death evidence
STATUS: Implemented and verified for the prototype scope
CORE COMMIT: 283dd2b; presentation/evidence recorded in subsequent Git history

IMPLEMENTED
- Pairs approach reserved positions about 36 world units apart, face each other and greet only when seated. Reply eligibility advances after 0.35 simulated seconds, replacing the old 2.5-second pause. Pending replies survive the ordinary idle cutoff, within a 90-second hard session bound. Shorter conversation context separates speaker-labelled audible turns, genuine observations and editable guidance.
- Matching group ground markers, a three-dot pending-reply bubble and live conversation details. Selected Frongs show a four-tile-diameter hearing circle and eight-tile, 90-degree forward vision cone. Actual speech audiences govern context and subjective memories.
- Events record witnesses at occurrence. A later look discovers a body without manufacturing a witnessed death. Personal alive/dead beliefs, proof, source, location and qualified cause conclusions persist in v3 saves and rollback. Bonds updates these beliefs live; world truth is not substituted for individual knowledge.
- Direct death evidence causes a brief panic/retreat, the existing timid-Frong vibrato scream and a named local warning. Testimony stays unconfirmed. Survivors can investigate the reported place and examine a close visible body. Crushing injuries and stab wounds reappraise causal emotions; matching personally witnessed attacks can supply responsibility evidence. A corpse alone cannot identify its attacker. Seeing someone alive corrects a mistaken report.
- Interrupted facing is retained for subsequent perception. Dead speakers and death-interrupted conversation stacks stop presenting old speech. Headless UI checks skip the graphical CRT material unsupported by Godot's dummy renderer; actual native captures still exercise its filter.

VALIDATION
- 408 core checks passed, including new range/cone boundaries, circular hearing, tree occlusion, testimony versus proof, false-report correction, spoken-only cause transmission, investigation, emotion reappraisal, snapshot validation, SQLite rollback/roll-forward, audible history, turn eligibility and bounded pending conversations.
- Full tools/Test-Fronglet.ps1 passed: build zero warnings/errors, mock runtime, lazy hub, native-close checkpoint and Godot input/render/audio/settings/DEV/lifecycle/rollback integration. Actual renders inspected at 1440x900 and requested 1024x768 (captured viewport 1024x640); isolated visual fixture, no personal saves modified.
- Real local 4B/9B conversation: four model replies accepted, four HTTP requests, zero failures; pair separation stayed 36 units. Reply times 0.678, 5.505, 0.921 and 5.699 seconds. Fixed opening; subsequent replies came from the actual models. Thinking was disabled only in the isolated probe, preserving owner profiles. These are sample latencies, not a matched performance gain or six-Frong capacity measurement.

EVIDENCE
- reports/visuals/conversations-2026-11-29/; reports/measurements/2026-11-29-conversation-perception.json; docs/PERCEPTION_AND_DEATH.md.

LIMITS
Local model replies can still take seconds and invent unsupported details; this update does not establish semantic reliability. Cause inference covers implemented corpse presentations, not general forensics. Phrase-level testimony/negation, simple foliage occlusion and bounded investigations remain prototypes. Full wall occlusion, autonomous combat and broader earlier settlement/lifecycle milestones remain deferred. Owner config/world.json stays separate and uncommitted. No remote publishing.
