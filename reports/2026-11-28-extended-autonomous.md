Historical checkpoint before the later GUI/model/language refinements. Superseded by 2026-11-29-language-dialogue.md.

FROM: Sam
TO: Peter
PROJECT: Fronglet
DATE: 2026-11-28

MILESTONE: Visual overhaul, causal awareness, personal ownership, group communication and lifecycle
STATUS: Substantial runnable prototype update implemented and verified; deferred systems listed below.
IMPLEMENTATION: c935583; exit cleanup 94795a0; independently reviewable subsystem commits retained.
REMOTE: None configured. No push or remote commit links are available. Local commit list: reports/2026-11-28-extended-commits.txt.

DELIVERED
- Original expressive eight-direction sprites, eleven action/expression variants, varied meadow/scenery materials, shoreline detail, bounded water/foliage/mote/fire/smoke animation, furnished open rooms and day/night tint. Logical water geometry and old terrain stay intact; chunk caches remain incremental.
- Owner-reference illustrated menu and functional grouped Settings, graphical personal/shared inventories, creature inspection, consistent typography/icons/tooltips and saved preferences. Original generated menu illustration and full prompt are documented in docs/ASSET_PROVENANCE.md; interactive controls and live-world art are native code.
- Tiny cursor-local names and selected silhouette outlines. Easily frightened death witnesses/discoverers produce a short original vibrato scream, deduplicated across saves.
- Intended direction/facing/anticipation precede movement. Small route changes avoid oscillation; walk frames follow actual distance.
- Local evidence, corpse/injury recognition, attributed hearsay, observer trust/discomfort and persistent event deduplication. Causal appraisals retain threat/loss/injustice/reward/novelty/certainty and derive emotion views with distinct decay. Exploration/social proposals rank needs, memory, risk, novelty, affinity and travel effort; Mind inspection explains causes.
- Owned stack inventories, equipped tools, corpse belongings, atomic gifts/barter, expiry/cancellation and duplication checks. Observer supplies stay unlimited. Unassigned work is a model affordance, with already-claimed trees filtered out.
- Dynamic groups: joining seats, listeners, voluntary/survival departure, addressed/broadcast speech, one responder per turn, concurrent groups and saved heard ranges. Late arrivals cannot read earlier dialogue.
- Cared Ground egg opening, stable child identity, hatching, juvenile maturation and actual care controls. Existing adult saves retain their state. Native close checkpoints before quitting and reports failures without discarding the scene. Three-backup rollback/roll-forward remains intact.

VERIFICATION
- tools/Test-Fronglet.ps1: 289 core checks; build zero warnings/errors; mock runtime, lazy hub, native-close save, actual Godot input/render/audio/selection/settings/egg-care/hatch/save/rollback checks pass.
- Real Bionic --live-smoke passes. New provider protocol tests use an injected HTTP handler; the existing benchmark tests also use real TCP loopback. A separate real HTTP conversation check completed 36/36 decisions, 8,394 prompt / 1,381 output / 0 reasoning tokens.
- Actual before/after PNGs captured and inspected at wide/normal/close zooms and requested windows 1440x900, 1024x768 and 1920x1080. Viewport images preserve aspect (1440x900, 1024x640, 1728x1080). Selection checks cover 64 masks and cursor radius; ambient/reduced-motion rendered checks pass.

REAL ECOSYSTEM MEASUREMENTS
- Earlier increasing-population runs: 2/10/20/40 Frongs for 30/45/60/90 seconds, with finite food and actual models; original invalid responses are retained in the historical data.
- Instrumented 40-Frong run: 120 seconds, 1,834 chat HTTP attempts, 1,801 completed decisions, no completed response failures, five shutdown cancellations; six simultaneous groups, largest five; all 40 alive.
- Final work-policy run: 60 seconds, 767 HTTP attempts, 741 completed decisions, three InvalidSpeech failures safely rejected, one shutdown cancellation. Eight groups peak, largest five; all 40 alive. Physics+scheduling mean 0.483 ms, p95 1.375 ms. No autonomous trade offer occurred.
- These are isolated ecosystems without rendered FPS measurements. Missing usage on cancelled requests remains unknown; known output subtotal is reported separately. No simultaneous-GPU-prediction or matched FPS improvement claim.

LIMITS / NEXT
- Reproduction/Sun lineage, autonomous construction planning, solid wall/prop routing, angry combat, spreading fire and advanced hierarchy remain deferred. Small-model behavior still needs tuning; technological ambition does not establish general intelligence.
- The owner configuration changes were preserved separately. Continue owner playtesting of appearance, care, voice feel and autonomous choices.

