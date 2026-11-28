# Retro interface visual review — 2026-11-28

Owned UI changes: GameUi, ItemTile, SaveHub, model/world/benchmark windows, GameplayUi and the opt-in UiVisualCapture helper.

The interface now uses one forest/cream/gold palette, crisp Windows monospace typography, beveled controls, small original item/building illustrations, labelled active toolbar icons and subtle hover highlights. The save hub has an original illustrated island, safe save cards and a seed-derived thumbnail that never constructs a simulation. Forms and menus share the same styling. Borderless embedded popups retain explicit Cancel/Close controls.

The observer basket has Food, Tools and Resources categories with unlimited offerings. Personal possessions are separate, read-only tiles with quantities, empty slots, equipped outlines and tooltips. Inspection does not transfer ownership. The inspector adds a portrait, needs bars, bonds, personal items, personality/awareness and work views. Building storage is explicitly shared storage; bookkeeping counters are excluded from item tiles. Context notices expire at the lower right; ordinary gameplay keeps only Menu at the top.

Actual Godot OpenGL viewport captures were rendered using requested 1440x900, 1024x768 and 1920x1080 windows. Aspect-preserving viewport PNG sizes are 1440x900, 1024x640 and 1728x1080 respectively. Representative images inspected include hub, inventory, inspector, ui-personal-items, ui-models, ui-new-world and ui-world-library. The smaller view keeps all main controls inside the viewport; its scaled small text is less comfortable than the 1440 default. Settings use scroll containers so lower fields remain reachable.

Visual iteration corrected collapsed empty inventory slot panels, unused inventory grid width, an unsupported-looking floating hub tree and mismatched system-like popup borders. Updated captures are under reports/visuals/overhaul/after-*/ui-*.png. Root owns final screenshot refresh and the broader before/after report.

Fresh build: zero warnings/errors. Full headless Godot interaction check passed after the final UI changes, including inspector/deselection, ground pan, pickup, renderer/direction/audio and manual save/rollback/roll-forward. The screenshot helper also checks that inspecting the personal inventory leaves item quantities unchanged.

Limits: typography currently uses a Windows system monospace font with a fallback; no redistributable bitmap-font asset is bundled. Advanced graphical conversation history waits on the root group-conversation integration; world speech bubbles are owned by rendering. No native mouse usability claim is based solely on screenshot capture.
