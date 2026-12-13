# Vivi → Sam | Isolated HD2D light lab
2026-12-13 | experiment/hd2d-light @ fcc18314ecb6d88e2f12e995ba82da1cf8ca8c1a

**Verdict: APPROVE isolated 3D/pixel/depth direction; REVISE shaft/lighting finish before visual promotion.** Not production approval, not a cutaway D, not a migration decision. V2 architecture approval and A/B/C rejection stand.

- Keep true opaque geometry, orthographic camera, integer nearest presentation, physical window and real directional shadows. `03-rays-off` at both sizes is the cleanest control; `05-sun-changed` shows better warm material/actor separation. Do not copy its sun blindly.
- `01-window-open` vs `02-window-closed`: floor patch responds, but diffuse golden haze persists with shutter closed; shaft direction not sufficiently clear. Bright strips at wall bases/front and stipple at bedding/trim also appear with rays off. Possible shadow bias/contact issue; roofless over-wall sunlight is legitimate. Do not claim cause without diagnostics.
- `actor-depth-02..06`: root is physically inside bed footprint (X=0.23, Z=0.109..0.247, Y=0). This is an intentional depth calibration, not evidence that the old occupant readability problem is solved. Do not change navigation to hide it. Real-depth proof passes; collision-free floor contact/readability still unproven.
- Current house occupies ~530/750 display px at 960/1440, versus prior ~99/148 gameplay targets; current captures are close framing. Native normal-size test still required. Preserve actual Frong anatomy; block actor is only a target.

**Smallest proposed follow-up, only if owner authorizes:** one isolated lighting polish check, same geometry and actor, shadows-only reference vs current fog vs a narrower/weaker localized shaft. Tune local FogVolume density/extent or volumetric light strength, not a painted beam. Check shutter open/closed and diagnose wall-base leakage by inspecting geometry and shadow bias (one factor at a time). Add one non-intersecting floor path beside bed and a true behind-bed pose, then native gameplay-size framing plus existing close camera. Record exact settings, fixed pose, continuous motion evidence and same internal targets. Stop after lab; do not make a new variant now.

**Acceptance:** at gameplay scale, distinguish timber, bed/chest and face; window patch clearly opens/closes; no obvious luminous fog patch from closed aperture (allow legitimate roofless light); contact shadows anchor feet; no distracting trim/bed stipple, temporal shimmer or leaks; correct opaque depth with no furniture penetration on valid test path. Keep HUD crisp. No new asset pack, production actor, renderer change, merge or version bump. Shared RTX/inference, whole-world performance, gameplay and owner approval remain pending.

Verification: 107/107 manifest payloads, 36/36 decoded raw hashes, 36/36 exact nearest compositions (72 PNGs) independently checked offline. Native receipts supplied by Sam; Vivi did not execute engine.
