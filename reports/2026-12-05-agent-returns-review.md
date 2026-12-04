# Agent returns: review and bounded next work

2026-12-05. Canonical gameplay is unchanged; v0.03.5 and Bionic remain in place. Research documents are proposals and evidence supplied by their authors, not executed implementation instructions. Coda 2 code is tested in isolated review worktrees. No local subagents or external agents were dispatched.

## Research received

**Vivi:** a complete source/screenshot audit, implementation brief, capture manifests, two actual-capture contact sheets and two clearly labeled schematic comparisons. Sam read both research/implementation documents and inspected the house and meadow concept boards. They are proposals, not engine renders or game-ready assets. [Original return](agent-returns/2026-12-05/vivi/README.md).

**Rese 2:** a compact house-asset pipeline specification. It proposes offline Blender/Python geometry rendered into layered pixel atlases, retaining the existing 2D game renderer, with a procedural 2D fallback. No generator, Blender export, production atlas, runtime proof or benchmark was delivered. [Original return](agent-returns/2026-12-05/rese2-house-pipeline.md).

**Rese:** `deep-research-report.md` is a cover note with a `sandbox:/mnt/data/Fronglet-Rese-Handover-to-Sam-2026-12-05.md` download link, not the complete report. The local companion export named `Rese Research Handover to Sam` also contains the cover note/search metadata, not that report. Sam could not find the full Markdown file locally. Its summarized recommendation is a commitment/dependency ledger and one autonomous settlement-production slice; the detailed design and acceptance contracts remain unavailable. [Cover note, explicitly labeled](agent-returns/2026-12-05/rese-cover-note.md).

The summarized source gap is real: current autonomous settlement offers found halls/houses, while workshop/restaurant buildings exist in gameplay but have no equivalent autonomous founding offer. A new commitment ledger must first reconcile the existing settlement goals, personal food plans, hall-provision plans, reservations, interruption and saved outcomes; a parallel task authority could reintroduce the conflicts already repaired. Do not implement a general planner or new political/combat system from a cover note.

## Common visual direction and next proof

Vivi and Rese 2 agree on retaining the current 2D Compatibility canvas, original Ground/Sun sprites, projection, simulation coordinates, picking, finite gameplay and saves. The small common implementation unit is one optional, reversible house presentation experiment. Other building types, terrain, global light/rays and cognition stay separate.

The source confirms the `.85/.42` projection, 20-unit plots, 60×60 house footprint, current house bed/chest anchors and separate room-piece/front passes. The atlas proposals are compatible in principle: Vivi's provisional 128×96 shell region can fit inside Rese 2's 128×128 cell. Neither dimensions/pivot nor the offline camera calibration is a delivered production contract; first calibrate actual projected corners, height and furniture anchors in a test asset. Preserve shell → sorted furniture/actors → front ordering and a complete old-art fallback. Do not fix occlusion by moving actors or drawing all actors on top.

Suggested sequence, pending a distinct implementation assignment:

1. Establish matched baseline captures and metrics, including normal zoom at 960×640, doorway/interior, bed occupancy, day/night, selection, all three hall sleepers and expansion controls.
2. Produce an original modular house proof and validation metadata, with independently reviewable asset-generation and cached-loader/presentation commits. Offline mesh baking is optional authoring tooling, not a runtime 3D migration. Compare the 2D fallback if it is clearer.
3. Inspect native before/after captures before generalizing the house kit. Then evaluate meadow clusters, finite shadows/local light and canopy rays separately. Keep the existing renderer path available.

The researchers' performance gates, palettes, atlas budgets and benchmark schedules are proposed targets. No new visual quality, shader compatibility, memory usage or performance result was measured in this review. A 40-actor/inference stress test belongs to implementation acceptance; it has not been run merely because a research brief describes it.

## Coda 2 follow-up

Both patches were replayed on the required combined review checkpoint `075064f8deb1678c207d62d0e562c6cca3865fe9`, not canonical gameplay. Original author attribution is retained. Dialogue-only full tree matches `5aa3e54bee1c25e2aa4c8156a0e4039ac10c0a3b`; combined matches `13ea9daea2549a4de208337c98fde6367b57da35`. The independent diagnostic patch changes only the evaluation harness.

Mechanical results: dialogue-only and combined each pass **1,008 core checks / 36 suites / 886 assertions**; diagnostics-only passes **1,007 / 36 / 885**. The combined full Godot script passes with zero build warnings/errors, both native Hall Planning sizes pass, and **111 previously copied owner databases** load and round-trip. No new native visual implementation is claimed. A per-response review rubric was recorded before inspecting the new live model outputs.

Matched live runs used the exact prior frozen worlds and unchanged private setup. The previous combined candidate was rerun alongside the follow-up; its fixed outputs/counts reproduced the preceding acceptance. All 32 original/free/targeted fixture hashes match across cells. This is not a new whole-game or 40-actor capacity test.

| Fixed candidate-arm probes | Canonical baseline, preceding receipt | Previous combined, rerun | Follow-up |
|---|---:|---:|---:|
| Original engine admissions | 17/18 | 14/18 | 15/18 |
| Original tokens/accepted, all attempts | 370.94 | 540.64 | 480.87 |
| Original retry attempts | 0 | 2 | 2 |
| Added engine admissions | 12/12 | 10/12 | 12/12 |
| Added tokens/accepted, all attempts | 363.33 | 521.50 | 328.00 |
| Added retry attempts | 0 | 1 | 0 |

Canonical figures are from the preceding matched receipt, not a fresh canonical run. The follow-up narrowly improves the added-probe admission/cost metrics, but original admissions remain below the17/18 target and original cost remains higher than canonical. Planning is off, so no planner-saving claim is possible. The predeclared rubric was applied to all 30 fixed candidate replies in an unblinded manual review, with subject/relevance/grounding/style and uncertainty recorded separately. No aggregate semantic score or automated semantic judge is claimed.

Naturalness/grounding still fails: the model describes the questioner instead of answering its own food question, treats its own name as a food taste, narrates answering, and invents squirrels, glowing moss or prior food experiences. Some replies correctly recall a partner's fishing preference or an explicit apple preference change. The free pair/group sessions continue to mirror meanings, narrate other speakers and invent shared scenery. Longer valid transcripts are not evidence of natural conversation. **The dialogue follow-up remains unaccepted and is not merged.**

One original 120-wall-second baseline-first diagnostic physical pair ran, approximately 96.80/96.50 simulated seconds; a reverse-order pair was not run. This diagnostic patch does not change model prompts/eligibility/transfers, and no new adoption improvement is claimed. Old wording offered provisioning 3 times, selected/applied once, deposited 2 real portions, and its contributor ate 1 portion, leaving 1 in the hall. Richer wording offered 3 times, selected 0 times; both portions were consumed directly. Both arms conserve food and have zero other beneficiaries.

Crucially, the old arm captured 6 meal-offer contexts; all 6 were verified in dispatched prompts, and all belonged to the contributor. One meal goal was selected/applied and one real meal occurred. **No noncontributor received a captured meal offer.** The richer arm had no hall meal offers. This sample therefore does not demonstrate another resident refusing available hall food; eligibility/perception/needs/opportunity must be investigated before attributing non-adoption to unwillingness. Final stock/actor state, chosen/applied goals and actual meals are logged distinctly. No food, cooperation or outcome was forced.

All 238 recorded owner files remain byte-identical. All 5 live runner invocations restored their initial empty model-instance inventories. The complete [accounting and per-reply review](measurements/2026-12-05-coda2-followup.json) retains historical control arms, free sessions, rejected/retry attempts, nullable telemetry and the corrected historical meal counts. Reasoning is reported zero for known completed attempts; cache telemetry is unavailable. Actual logs and private setup remain in ignored work folders. No Thinking-on, sustained capacity or visual-performance result is claimed.


## Historical evidence correction

Coda 2's audit of the preceding acceptance traces was reproduced exactly. The 2026-12-04 report incorrectly said there were no hall meals in all four physical runs. The combined old-wording arm contains **two meal events, two portions, both eaten by its contributor**. There were no distinct other beneficiaries; full adoption remains false. The original sanitized numeric receipt already records those meals. Sam corrected the prose and retains the correction explicitly, without rewriting the trial data or counting contributor meals as cooperation with another resident.

## Reproduction and privacy

Private logs, the predeclared rubric, exact setup and preserved frozen fixtures are under ignored work folders. The follow-up live runs use the unchanged Ground0.5B/Sun2B setup with 2,048 context, 120 output, Thinking/Planning off; the new export matches the previous setup apart from its generated ID. All failures/retries/cancellations and missing telemetry must be counted. Context/prompt shortening alone is not efficiency acceptance. No owner profile, save, model backend, art or version change is authorized by the attached documents themselves.
