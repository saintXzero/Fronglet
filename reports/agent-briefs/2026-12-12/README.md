# House continuity handovers — 2026-12-12

Later same-day return: [V2 native validation](../../2026-12-12-house-hd2d-native-review.md) is complete on the isolated review branch. Fresh Vivi and separate Rese2 packages are recorded in [the return-delivery receipt](returns-delivery.json). [Rese2's new assignment](rese2-advanced-npc-interaction.md) requests several research/design/evaluation outputs for original NPC interaction systems. The original assignment details below are retained as history; no production promotion is implied.

Owner request: make the single-house proof reusable for future HD2D, remake the handover, and audit unfinished work.

Send each agent its own package; the owner relays the responses. No agent has been contacted automatically.

- **Coda 2:** [implementation assignment](coda2-house-hd2d.md). Extend the reviewed house at `6937d33b6d22251259f1da0dd61cbfe4cb98ccea`, preserving Sam's fixes. Deliver an actual shared asset definition, current 2D adapter and independently inspectable 3D export. A promise of future conversion is insufficient.
- **Vivi:** [visual review assignment](vivi-house-hd2d.md). Review present native evidence and the proposed shared-source contract; identify the smallest visual corrections. Final v2 acceptance requires new native captures from Coda/Sam.
- **Both:** [proposed asset contract](house-hd2d-contract.md). This is an assignment, not a feature already implemented.
- **Owner:** [unfinished-work audit](../../2026-12-12-status-and-house-handover.md), distinguishing implementation, live quality, review and release status.

Expected Downloads packages: `Fronglet-Sam-to-Coda2-house-HD2D-2026-12-12.zip` and `Fronglet-Sam-to-Vivi-house-HD2D-2026-12-12.zip`. Each contains its own README, baseline receipt, file-hash manifest and selected native evidence. The Coda package also includes exact tracked source files (unrelated report images omitted and accounted for in a full blob manifest) and an incremental Git bundle requiring Coda's previous `26f81dd` baseline. The existing full 170-frame review packet remains valid historical evidence; the smaller new packets include selected frames only.

Do not treat the supplied December 5 results as a fresh runtime run. No game code, owner settings, personal saves, backend, version or release is changed by these handovers.
