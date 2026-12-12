# Unfinished-work audit and house continuity — 2026-12-12

Source/document audit, not a new game playtest. Checked current local branch/history, the house worktree, simulation sources and the dated runtime/semantic receipts. No new model run, engine benchmark, gameplay patch, backend migration or release is claimed.

## Where the work is

| Location/ref | Actual status |
| --- | --- |
| `Documents/Fronglet`, `feat/state-and-living-hall`, pre-audit HEAD `a610731` | Current working checkout; gameplay baseline `26f81dd`, followed by documentation/evidence commits |
| Local `master`, `5894860` | Older v0.03.5 line; not the newer settlement candidate or experimental house |
| `work/house-proof-acceptance`, `review/coda2-single-house-proof`, `6937d33b6d22251259f1da0dd61cbfe4cb98ccea` | Isolated v1 house proof, including Sam's review fixes; not merged/released |
| `review/coda2-two-interventions-*` and `review/coda2-followup-*` | Isolated cognition experiments; semantic acceptance failed, not promoted |
| Shared Godot installation | Already separated from release folders; see [folder/runtime guide](../docs/FOLDERS_AND_RUNTIME.md) |

Remote branch/release state was not refreshed in this audit. Local implementation, review and public release must not be treated as interchangeable.

## Next house unit

**Later same-day return:** shared geometry/materials/sockets, derived2D atlas and actualGLB proof are implemented and mechanically validated on isolated review branch `511450a`; see [the native acceptance receipt](2026-12-12-house-hd2d-native-review.md). They remain unmerged. The assignment/remaining-work description below records the earlier handover point; visual approval and broader performance gates remain open.

V1 passed local regression and paused-renderer checks on December5, but remains projected2D artwork. Its source is not yet a shared mesh/material definition. The owner now requests future HD2D compatibility: [revised Coda2 assignment](agent-briefs/2026-12-12/coda2-house-hd2d.md), [Vivi assignment](agent-briefs/2026-12-12/vivi-house-hd2d.md), and [proposed common contract](agent-briefs/2026-12-12/house-hd2d-contract.md).

**Still to implement:** shared geometry/material/socket source, derived2D atlas, real3D export/import proof and calibration tests. **Still to accept:** fresh v2 visual review, motion stability, moving-world/shared-GPU performance, owner approval and any subsequent promotion. These handovers do not implement those features or authorize a broader renderer migration.

## Open tasks, ordered by dependency

| Task | What exists | What remains / evidence needed |
| --- | --- | --- |
| Natural pair/group dialogue | Attributed turn queue, summaries, retrieval, conversation lab, repetition guards and compact prompts | Identity mistakes, mirrored meanings, invented experiences and irrelevant answers remain. Latest isolated follow-up admitted15/18 original probes versus17/18 target; free conversation still failed naturalness. Repair independently, rerun matched semantic evaluation and count all attempts/tokens per accepted reply. Do not promote the failed experiment. |
| Voluntary hall provisioning and shared meals | Finite gathering/deposit/meal mechanics, plans and diagnostics | Latest bounded diagnostic produced contributor meals but no other beneficiary. All six captured hall-meal offers belonged to the contributor; no noncontributor offer was captured. Investigate opportunity discovery/perception/needs before assuming unwillingness. Show an unforced beneficiary chain, legitimate refusal and conserved resources. |
| Whole-town autonomous progression | Model-offered hall/house goals, reserved sites, finite timber, timed construction, hall with three beds and stock | Longer live completion/adoption and multi-builder stress remain open. Only hall and house founding are autonomous offers; workshops/restaurants exist as observer-placed functioning buildings. Extend autonomous workplaces and sustainable production only after the current loop is reliable. |
| General long-lived plans | Bounded saved food-sharing, friend visits, settlement and hall-provisioning tasks | No general dependency/commitment system for arbitrary multi-step social promises. Existing task precedence/conservation repairs are present; avoid introducing a competing planner or scripted cooperation. |
| Sustained inference capacity and memory | Inference permits, fair model-aware scheduling, timeouts, ownership/cleanup safeguards, current-setup preflight and laboratory | Thinking-on long soak, mixed larger-model pressure,40 moving actors and shared rendering/inference capacity remain unproven. Measure queue/active latency, tokens, failures, cleanup and memory over time. Do not infer a safe preset from free VRAM or old50-context tests. |
| House and future HD2D visuals | V1 review-only atlas, matched native captures, CPU/allocation receipt; earlier branding/terrain/UI polish already implemented | New shared-source/export unit above, Vivi/owner approval, temporal shimmer and GPU measurements. Full3D lighting, shadows/sunrays and all-building/ground-quality conversion are not implemented. |
| Reproduction and population lifecycle | One-egg care, hatching, juvenile growth, cleanliness and stimulation are implemented | Reproduction rules, Sun lineage/introduction and a fuller lifespan/aging system remain to design and implement. Old notes listing all egg care as missing are stale. |
| Emergent harm and social power | Observer knife/stone injuries and deaths, local testimony/proof, fear screams, causal emotion appraisal and subjective influence tree | Autonomous angry attacks/murder and subsequent social consequences are not implemented. Influence impressions do not yet create enforceable leadership, roles or institutions. Gates/speaking platforms and general political systems remain future scope. AGENTS currently defers advanced politics. |
| Richer physical world | Water routing, local hearing/vision and basic foliage occlusion; basic gathering and jobs | Prop/wall routing and visibility obstacles remain incomplete. Spreading fire/firefighting and general forensics are absent. Spontaneous autonomous barter has not been demonstrated, although finite direct barter exists. |
| Direct llama.cpp runtime | Architecture proposal; Bionic/external API current backend | Implementation, migration/ownership/configuration tests, matched stability/capacity results and v0.04 release. No automatic stability guarantee from changing the host. |
| Packaging and promotion | Source launchers, shared Godot resolver, tested saves/rollback/native close | Standalone portable/cross-platform distribution is not delivered. Candidate gameplay/house need acceptance and deliberate promotion; no new version/tag/release is created here. |

## Already implemented: do not reopen as missing

P6's five-action pause menu and save/load/settings navigation have local acceptance. New-world tabs, personality defaults/subtabs, dev editing, text-only audible conversation preview, model setups, CRT loader, current-setup capacity tools, eight-direction sprites, tiny nearby names/selection outline, persistent word sounds1.0/2.0, group turn-taking, observation/death beliefs, friend visits, Planning inspector and three-backup rollback all have implementations. This does not certify every model's behavior, every monitor/DPI layout or long-run stability. Subjective audio/input/readability review is still useful.

## Practical next sequence

Send Coda2 the new **house-only** package and Vivi her own evidence/review package. Keep this art experiment separate from cognition acceptance. Next gameplay work should address the observed dialogue failures and beneficiary-opportunity diagnostics in isolated, matched trials; sustainable workplace construction follows evidence that the present finite hall/house loop works. Do not bundle those systems with v0.04's backend migration.

## Evidence and limits

- [December5 house receipt](2026-12-05-single-house-native-review.md):996 core checks,36 suites/867 assertions, full native suite,111 copied databases and170 final images. Six frozen actors; paused CPU samples only. Not freshly rerun, not owner approval, not an FPS/GPU/live-inference claim.
- [December5 agent-return review](2026-12-05-agent-returns-review.md): failed dialogue follow-up and meal-opportunity accounting. Canonical controls are explicitly historical in that receipt.
- [December4 candidate acceptance](2026-12-04-coda2-integration-acceptance.md): mechanically checked candidate, semantic/adoption limitations.
- Source touchpoints: `Lifecycle.cs`, `Settlements.cs`, `GameplaySystems.cs`, `PersonalEconomy.cs`, `ObservationJournal.cs`, `DeathKnowledge.cs`; house generator/manifest/adapter and `RoomPresentation.cs` on the isolated proof branch.

The older roadmap, owner-direction chronology and known-issues sections contain superseded milestone statements. This audit is the current cross-reference, not an erasure of their historical evidence. The owner's pre-existing `config/world.json` edit and private model settings are preserved.
