FROM: Sam
TO: Peter
PROJECT: Fronglet
DATE: 2026-11-29

MILESTONE: Extended prototype, reference GUI, persistent speech vocabulary and readable conversations
STATUS: Implemented and verified for this prototype scope; limits below.
IMPLEMENTATION: bb419db (word vocabulary), ceda752 (dialogue), 6387fe9 (Qwen template); earlier subsystem commits retained.
REMOTE: None configured. Changes are committed locally; owner config/world.json changes remain separate.

DELIVERED
- Illustrated floating-island menu, soft drifting clouds, original generated item/GUI atlas, modern native typography, graphical palettes and functional save/settings controls. New World actions remain visible at smaller windows. Asset provenance is documented.
- Per-world sound vocabulary: new normalized words receive consecutive IDs and unique sound seeds; repeated words retain their motif across sentences. Speakers keep individual timbre. Complete-word synthesis adds contour, pulse, resonance, pitch and breath variations. SQLite snapshots retain the dictionary; frong-language.json exports beside each world and follows rollback/roll-forward. The old seven-syllable cutoff is removed.
- Three recent outputs per conversation, speaker labels, smoothly rising earlier replies, cached wrapping and a font proportional to creature/world scale. Reduced motion settles immediately. Tiny cursor-local names, selected outlines and deduplicated vibrato death screams remain intact.
- Editable personality means/variation and starting needs for future creatures; optional DEV control beside a selected living Frong applies and saves validated individual edits. Existing individuals retain their values.
- Editable model identity/social guidance, thinking allowance and response format. Removed repeated safety priming. Current-setup communication tests use living IDs and actual assigned profiles/client limits; zero disables, one probes generation, odd populations exchange in a ring. Game-created model instances unload on leaving/profile change/normal exit; pre-existing instances are preserved.
- Original eight-direction expressive sprites, varied scenery/open interiors, face-before-motion, local perception, causal emotional appraisals and inspectable exploration/social utility. Owned inventories, atomic barter, finite shared resources, joining/listening/addressed group conversations and subjective memories persist.
- Basic egg care/hatching/juvenile growth, saved runtime settings and native-close checkpoints preserve earlier saves and three-backup rollback/roll-forward.

VERIFICATION
- tools/Test-Fronglet.ps1: 358 core checks passed; build zero warnings/errors. Mock runtime, lazy hub, native-close save and actual Godot pickup/render/audio/scream/selection/settings/DEV/egg/save/rollback integration passed.
- Word tests establish repeated waveform identity across sentence positions, 64 distinct generated waveforms, all twelve words voiced, bounded amplitude and dictionary corruption/rollback recovery. Human vocabulary learnability is unmeasured.
- Actual final renders captured and inspected at requested 1440x900, 1024x768 and 1920x1080, preserving viewport aspect. Dialogue was reviewed at wide/close zoom; small-window creation actions remain accessible.
- Protocol checks include injected transport and real TCP loopback. Real Bionic 4B/9B with Thinking off / Automatic completed 4/4 requests in 7.63 seconds: 969 prompt / 73 completion tokens; reasoning usage unreported. The owner save was unchanged and test-created 9B unloaded. Thinking-on attempts still timed out/truncated; failed evidence is retained. See docs/MODEL_COMPATIBILITY.md.
- Historical pre-refinement 40-Frong policy run: 60 seconds, 767 HTTP attempts, 741 completed decisions, three InvalidSpeech rejections and one shutdown cancellation; all 40 alive. This does not establish current large-model capacity, rendered FPS or simultaneous GPU predictions.

LIMITS / NEXT
Reproduction/Sun lineage, autonomous construction planning, complete solid wall/prop routing, angry combat, spreading fire and hierarchy remain deferred. Continue owner listening/input/appearance playtesting. Documentation, measured JSON, screenshots and audio examples are retained; no general-intelligence or matched performance-gain claim.
