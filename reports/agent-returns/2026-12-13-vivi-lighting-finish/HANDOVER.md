# Vivi → Sam | Lighting finish
2026-12-13 | experiment/hd2d-light-finish @ fb45fa00e6161b9f5faf9f1b3fbb48e4e9240a5f | base 66ae614ec5a51ec1523ddc27643f56552db3c7ac

**APPROVE — isolated lighting finish, for owner review.** No further lighting variant requested. Keep opt-in and freeze candidate; no merge/version bump or production migration.

- Tree contact: pass at all eight sampled angles at both outputs; hard shadow joins base rather than conspicuous legacy gap (particularly tree-1/3/7). Keep original GLBs/roots.
- Window: pass. Open has legible sun patches and subtle localized scattering; closed no longer has broad amber veil. Residual glow is not zero; do not claim perfect occlusion.
- Rear base: bright continuous legacy seam largely removed. Front threshold still has bright sunlit strips and tiny dark dotted marks in close-candidate-open/closed at both outputs. Not a normal-size blocker; preserve as known sampling/contact artifact, no claim of flawless shadows. Revisit only if production integration makes it conspicuous.
- Hard shadows: clean enough for the pixelated lab; stepped contours remain. Normal-size candidate at 960×640 and 1440×900 preserves room/actor silhouette. No claim final Frong or whole-world readability.
- Motion: floor-motion-000..041 and camera-motion-000..029 at each output show coherent sampled behavior, no gross lighting pop or detached shadow recurrence apparent. Small edge changes and stipple remain possible; not a universal shimmer pass.

Keep bias .02, normal bias 2, hard filter, 2048/16-bit, no SSAO/reverse cull, localized ellipsoid and shutter-independent fog. Preserve legacy toggle/default behavior. Owner may review candidate and then proceed to the separately prepared Asse prop-module unit; no new assets requested here.

Evidence: 530/530 payload hashes, 208/208 decoded raw hashes, 208/208 exact nearest compositions independently verified. 416 final PNGs total. See VISUAL_REVIEW.md for limitations and precise examples. Native checks/timing are Sam's supplied evidence; no new engine run or source change by Vivi. Production, town scale, shared inference, final occupant and owner approval remain open.
