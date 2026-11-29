FROM: Sam
TO: Peter
PROJECT: Fronglet
DATE: 2026-11-29

MILESTONE: Six-Frong failure diagnosis, CRT startup and GitHub Desktop visibility
STATUS: Implemented and verified. Thinking-on limitations are explicit.
IMPLEMENTATION: a19bb98 (request failures/deadlines), 5cee5a8 (CRT startup/recovery).

DELIVERED
- Added the existing C:\Users\GPT-CODEX\Documents\Fronglet repository to GitHub Desktop and selected its History tab. The owner chose local Desktop registration only; no repository was published and no remote added.
- World loading now becomes a green phosphor CRT: curved glass/text, scanlines, glow, fine grain and subtle flicker. Reduced motion disables flicker. Model setup/retry/back controls remain outside the warped display.
- Actual API checks, loaded-instance discovery, model loading, streamed CLI output and startup inference checks drive the terminal. Percentages come only from reported loader output; otherwise the terminal shows an indeterminate waiting indicator and elapsed time. Startup does not advance the simulation.
- One actual gameplay context per represented model profile is checked before entering the world. Failed startup stays visible and offers an explicit Use Thinking off and retry action. That action checkpoints the selected profiles through the ordinary backup path; preferences are not silently changed.
- HTTP failures now retain model, stage, status and the server explanation. Context overflow, transport failure, cancellation and deadline expiry are distinct. Each action/speech HTTP attempt receives its own deadline after client admission. Partial/cancelled model loads remain tracked for cleanup.

REPRODUCED / VERIFIED
- Original six-creature save: 0/6 decisions. Three 4B timeouts with Thinking on; three 9B HTTP 400 responses reporting Context size has been exceeded. The original generic exception names hid this explanation.
- Isolated copy of those six actual gameplay contexts with Thinking off: 6/6 decisions, 11 HTTP requests, zero failures, 23.73 seconds. Owner save/settings unchanged by diagnostics. This is not a sustained ecosystem/capacity or matched performance benchmark.
- Actual visible Godot startup of an isolated six-Frong world passed with real Bionic. A separate real recovery run deliberately reached the failure, invoked the actual recovery button, entered the world and verified saved Thinking-off profiles. Expected original-failure warnings remain in that diagnostic log.
- tools/Test-Fronglet.ps1: 366 core checks passed; build zero warnings/errors. Mock runtime, lazy hub, native-close persistence, existing gameplay/audio/rollback checks and CRT unknown/reported progress plus explicit recovery controls passed.
- Actual 1440x900 and requested 1024x768 CRT renders inspected. Real startup screenshot and explicitly labelled mock appearance/recovery previews are retained separately.

OWNER ACTION
Restart the running game. Load the affected world; if startup stops, choose Use Thinking off and retry. The selected world's profiles are then saved automatically. GitHub Desktop now lists Fronglet; History shows the implementation commits.

LIMITS
Thinking-on 4B/9B remains constrained by this host's context/time budgets. The startup check samples represented profiles, not every future population. Earlier extended gameplay/language work and its deferred systems remain documented in the previous dated report. Existing owner config/world.json changes remain separate.

VISUAL REFINEMENT
The owner's later reference prompted an explicit phosphor-cell/cross-mesh filter. Its grid curves with the text/glass; rounded tube corners, linear filtering and a four-sample resolve soften the edges. Actual 1440x900 and requested 1024x768 renders were inspected after a clean build, without shader errors or model calls. Before/after evidence: reports/visuals/crt-grid. See 2026-11-29-crt-phosphor.md.
