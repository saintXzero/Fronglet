FROM: Sam
TO: Peter
PROJECT: Fronglet
DATE: 2026-11-29

MILESTONE: Curved phosphor-grid refinement
STATUS: Implemented and visually checked.

The owner clarified that the visible pixel/phosphor grid itself should bend with the CRT, and supplied a green mesh-texture reference. The original reference image is not included as a runtime asset.

Added an original procedural cell/cross-mesh filter in the terminal's source coordinates. The mesh and text pass through the same barrel mapping, so the cell edges curve with the glass. Rounded inner-tube corners, derivative-based edge smoothing, linear sampling and a four-sample subpixel resolve retain the texture while reducing harsh aliasing. Green glow, vignette, grain and subtle flicker remain; reduced motion still disables flicker.

Validation: build passed with zero warnings/errors. Actual Godot captures at requested 1440x900 and 1024x768 were inspected; both completed without shader errors. These captures use explicitly labelled mock loading states and make no model-loading progress claims. No inference or gameplay logic changed. Before/after PNGs are in reports/visuals/crt-grid.

Restart a running game to load the revised boot-screen filter. The prior 366-check gameplay/inference milestone is retained separately.
