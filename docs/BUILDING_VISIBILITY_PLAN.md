# Camera-aware building visibility — future HD2D feature

Owner direction, 2026-12-14. Planned; not implemented or visually accepted.

When inspecting a nearby 3D house, its roof should disappear smoothly. As the camera rotates, hide the near-side/camera-facing wall sections that obstruct the interior. Leave a short base strip so the building footprint and door/window positions stay readable; far-side walls retain room context. Doors must be clearly identifiable. Walls/roof return smoothly when the camera moves away or changes angle.

## Presentation requirements

- Determine close inspection from camera proximity/zoom/focus, with tunable ranges and hysteresis rather than a hard switch. Rotate the occlusion decision with the camera; do not hide every wall or reuse a permanently open front for all viewpoints.
- Preserve a low wall base/outline and readable doorway/threshold and window-position treatment. A low strip alone may not communicate a raised window; review sill/frame/position cues without floating architectural pieces. Exact height and cue style require native visual review.
- Fade roof and relevant wall body separately, keeping a stable house silhouette and coherent standing/sleeping occupants. Respect reduced motion and avoid flicker at angular/distance thresholds, sorting halos or floor-contact tricks.
- Treat roof, each facade/wall panel, low base and door/window framing as independent semantic visual parts. A future complete shell needs four facades, explicit door openings and a roof layer; the currently assigned roofless/open-front P0 kit remains a valid control, not a delivered implementation of this feature.
- Keep camera-driven color visibility separate from simulation geometry, navigation, picking, occupancy and action sockets. Roof/wall visibility must not silently alter physical sunlight or enable arbitrary rays through an opaque wall. Evaluate shadow-only/lighting behavior deliberately with real apertures and the window-light control.

## Compatibility and acceptance

Implement later as an isolated, versioned closed-shell/roof variant and presentation controller, preserving current frozen recipes and the existing 2D fallback. It must remain compatible with future pixel-filtered 3D Frong bodies/rigs. Do not revive rejected actor/furniture A/B/C cutaways or draw standing feet on furniture.

Acceptance includes a full camera rotation, near/far transitions, opposite doors/windows, adjacent houses, standing/walking and sleeping occupants, three occupied hall beds, selection, day/night and real window shadows/light. Compare native 1440×900 and 960×640 gameplay-scale views and motion; measure material/shadow-pass cost, frame pacing and tracked memory. Distance/angle ranges and final visual policy are not frozen by this note.

This future request does not expand the three returned Coda/Coda 2/Asse implementation units or authorize a production renderer migration, current-asset rejection, new physics, save migration or version bump.
