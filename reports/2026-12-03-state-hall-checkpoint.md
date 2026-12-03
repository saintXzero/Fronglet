# Partial checkpoint — conversation state and Living Hall

2026-12-03. Owner authorized the correctness → dialogue state → Living Hall plan, then clarified that larger delegation should go primarily to external Coda 2, Rese and Vivi rather than local subagents. All three local workers were interrupted. This branch is an integration checkpoint, not a release; v0.03.5 stays the playable baseline. No version bump, tag or remote update.

## Present implementation

- Shared inventory remains an aggregate of unallocated creative observer supplies plus non-hall building allocations; hall stock stays separate. Local transactional debits keep allocations aligned. Restore caps impossible legacy allocation claims without minting replacement stock, recording SharedAllocationRepairs. Manual worker capacities are enforced. Captured economy choices are revalidated by complete typed option rather than a reusable key.
- Work movement distinguishes moving/arrived/blocked internally, caches failed routes briefly and releases blocked work after bounded attempts. Autonomous vacancies/shores are local; designated trees are explicit observer hints. Nearby trade affordances still inspect carried items and require review of their knowledge assumptions.
- Given food stays fulfilled if follow-up admission times out or fails. Optional saved follow-up fields distinguish waiting/requested/admitted/spoken/unavailable; delivered speech requires actual hearing. Reflection coordinates use known meeting/belief locations, not unseen current companion positions.
- Derived conversation state tracks delivered questions, response attempts, topic and attributed self/peer facts. Retrieval is purpose-conditioned; ordinary unambiguous turns skip the optional social planner. Editable guidance, model IDs, Thinking settings and answer limits remain unchanged. The text-only preview derives state from accepted chat lines without a world. Exact v0.03.5 speech builders remain available internally for comparison.
- Living Hall is an ordinary model-selected physical goal: finite visible food → gather → travel → deposit → another resident can consume. It has additive v3 state, bounded reservations/cooldowns/routes, actual transfer memories, interruptible safety behavior and Planning inspector states. Urgent hall meals can cancel an incompatible delivery/promise safely.

## Evidence at this checkpoint

- Promise outcome regression reproduced before the fix; six targeted outcome/provenance checks pass afterward.
- Economy worker reported all ten original assertions failing on an isolated exact 5894860 source, then 13 focused candidate assertions passing. Integrated aggregate includes these assertions; isolated worker reports are not independent certification.
- Living Hall has 29 mechanical assertions including ordinary inference queue with a scripted provider, another resident eating, conservation, races, depletion, locality, full inventory, interruptions, urgent hall-only food and save/SQLite rollback.
- Current test project compiles. Aggregate: **36 suites / 861 assertions, zero failing suites**. The first aggregate exposed an existing complementary-evidence probe failing because derived facts repeated a quotation already in history/latest speech. Filtering that duplicate made the original unchanged probe pass. It was not weakened.
- All 166 recorded owner files are unchanged by SHA-256. No real model loaded/unloaded or inference sent in this task. A pre-existing Godot window and local API were observed; they were not stopped.

## Still required before acceptance

The complete ordinary suite, Godot build/native UI/input/save/exit checks and new Planning captures have not been run on this checkpoint. No fresh real-model adoption or dialogue semantic/token improvements are proven. No new matched evaluation runner was completed before the workers stopped.

Coda 2 should review integration/task precedence and exact persistence/ownership contracts, finish bounded comparison and adoption harnesses, add any missing focused regressions, and return small patch commits. Sam will execute unavailable runtimes locally after the owner relays that output. Do not proceed to construction logistics or the broader roadmap yet. Rese remains the research contact; Vivi remains the separate visual-direction contact.
