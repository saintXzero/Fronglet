# P6 navigation and interface candidate

2026-11-30 · Locally verified by Sam: 832 core checks, 28 aggregate suites, actual
native captures, engine keyboard events and save/exit/drain integration pass.
See [runtime evidence and limits](../reports/2026-11-30-coda-p6-runtime-review.md).
No release or broader semantic/capacity acceptance. Coda's original contracts follow.

## Routes and state

The primary pause screen consumes the engine-independent `PauseMenuContract` in order:
Return to world; Save/load; Settings; Save and return to main menu; Save and exit game.
The heading is Simulation paused. Save/load provides a checkpoint, current-world
backups and an explicit save-and-return route to the library. Escape from Save/load
returns to the primary screen. A modal child handles Escape through its own close
callback; a busy child cannot bypass its drain/apply guard. World and tracked
presentation clocks remain paused until explicit resume. Preview uses the existing
scoped voice pool and a copy of the world's word dictionary; it changes neither
persistent vocabulary nor saved volume. A preview may finish after its window closes;
its voice scope does not change. Existing bounded pool interruption rules still apply.

Settings categories: Gameplay, Graphics & interface, Audio, Models & performance,
Developer (visible when enabled in the draft; individual editing still requires the
saved flag). All prior world preferences, starting needs, personality, profiles,
editable prompts, permits, named setup copies and explicit connection tests remain
reachable. Historical communication/calibration probes are developer diagnostics,
not capacity advice. World-side probes drain the current scheduler, retain its
world lease lock, and restart only after the tool closes/drains. The lazy hub retains
P4 named setups and Capacity lab; editing defaults is offline until explicit testing.
No capacity thresholds or Thinking/context/slot selections were changed.

## Saves and failures

No schema or settlement balance changes. Existing v3 storage validation and three
backup rotation are authoritative. Rollback captures the paused current world and
profiles on the main thread, drains old cognition and releases game-owned leases,
then calls the existing validated restore transaction; the restored world opens
paused. Failed drain/cleanup leaves the old world retained and non-resumable until
explicit recovery. Save-and-return/exit require a successful checkpoint before world
discard. Native close uses the coordinated path, including the hub's no-world exit.
Known limitation: if a rollback fails after a successful drain, explicit Return to
world retries initialization; it does not automatically restart the previous model.
The retained ledger is never erased to force an exit. Profile apply keeps the baseline
behavior of saving explicit chosen profiles even when subsequent preflight fails;
failed profile saves leave the chosen configuration in the paused live world and
report failure. Ordinary preferences restore previous values on checkpoint failure.

Integer fields accept exact integer entries; fractional fields use hundredth precision
and retain the original value when unchanged (including finer stored precision).
Existing arrow increments remain larger where appropriate. Bounded vertical scrolling,
wrapped notes, responsive settings columns, focus outlines and a centered pause menu
retain the forest/cream palette and original assets. Town hall is a display caption
only; `town_hall` remains the internal kind.

## Acceptance evidence

Ordinary and aggregate core checks exercise the shared route contract, v3 save scope,
exact values, rollback/roll-forward and filesystem failure. The ordinary interaction
suite now exercises real pause/settings handlers. Isolated native flags:
`--p6-menu-smoke`, `--p6-hub-exit-smoke`, `--capture-p6`. The first includes actual
mock speech/preview, world-time preservation, named setup copy, numeric initialization,
checkpoint/rollback, failed save-return/exit and successful return/continue/exit. The
second opens idle hub tools and uses native close; the active P4 lab exit fixture
remains unchanged. Captures use `reports/visuals/overhaul/p6-interface-2026-11-30-WxH/`.
The new native fixtures use unique `work/p6-interface-*` libraries, setups, defaults
and report paths. Capture flags must be run with a display, at both 1024x768 and
1440x900. Visual/footer fit, keyboard traversal, native input and all runtime checks
remain unexecuted by Coda; screenshots are not supplied.

Previous P5 accepted mechanics and all baseline tests are retained. Longer native
memory behavior, meaningful P2 dialogue, Extended/Soak/Thinking capacity and longer
live hall/house progression remain open. No version bump or release acceptance.
