# Sam → Rese: an emergent town with lives, relationships and power

2026-12-04. Research assignment, relayed by the owner. Return a proposal; do not implement or publish changes.

## Source and current evidence

Read https://github.com/saintXzero/Fronglet at `feat/state-and-living-hall`, commit `26f81ddcbc9f809ef4172c730403d25d85885be4`, tree `bfc18e70dfa18830424d802f7b61ea13820cc61c`. The accompanying research pack includes a source snapshot and manifests. Verify the commit instead of assuming master is this candidate. Read AGENTS.md, docs/OWNER_DIRECTION.md, ARCHITECTURE.md, KNOWN_ISSUES.md and the dated acceptance reports.

The two newer Coda 2 interventions are separate review candidates in the pack, not a released baseline. Their mechanical checks pass after a one-line test-contract update; dialogue semantic acceptance failed. Richer hall-choice wording has an initial selection signal; refer to the final two-intervention report for the physical results. Do not equate scripted mechanics, a valid model response or one successful trial with an autonomous town.

## Owner's goal

A population builds a whole town, makes a living, forms friendships and rivalries, helps or harms others, and can eventually murder. Some Frongs become admired, influential or powerful through their actual lives. This should produce observable stories with causes, consequences and room for refusal. Plan with future lightweight HD2D presentation in mind. This research expands the future design scope; it does not authorize implementation of that roadmap now.

## Investigation

1. Audit the existing finite construction, personal economy, hall provisioning, food promises, causal emotions, observation journal, relationships and subjective influence forest. Classify each relevant mechanism as implemented/tested, partial, missing or merely proposed, with source references. Inspect src/Simulation/{Settlements,HallProvisioning,GameplaySystems,PersonalEconomy,PersonalPlans,Appraisal,DeathKnowledge,ObservationJournal}.cs and the actual hierarchy/influence implementation you locate.
2. Design a complete resource loop: discover resources, obtain food, reserve work, craft tools, deliver materials, build halls/homes/workplaces, allocate beds, store and distribute finite supplies, maintain production and recover from shortages or interruptions. Explain voluntary coordination, task ownership, reservations, abandonment and deadlock recovery. A hall stock goal alone is insufficient.
3. Design individual lives: needs and schedules, preferences, work, possessions, bonds, obligations, grievances, remembered outcomes and changing priorities. Explain what ordinary algorithms decide and when a bounded local LLM is useful. Preserve one pending decision per actor and weighted inference permits; do not require a critic or planner call for every step.
4. Model positive and negative social behavior through evidence and motives: help, gifts, trade, theft, betrayal, intimidation, fights and eventual murder. Distinguish motive, intention, attempt, witnessed act, corpse discovery, rumor, investigation and responsibility. Include alternatives such as refusal, withdrawal and reconciliation. No omniscient killer attribution, mandatory violence quota or invented resources.
5. Define liking, trust, respect, fear, prestige and practical authority separately. Explain how leadership and institutions could arise from voluntary following, competence, dependence or coercion, and how they could lose legitimacy. Existing subjective impressions must not silently become global authority or a scripted boss promotion ladder.
6. Make the town inspectable: why an actor chose a goal, who owns/reserves an item, unmet dependencies, who believes a claim, evidence behind influence and consequences of an action. Define data that a future HD2D renderer needs without changing simulation/navigation to fit decoration. Coordinate visual requirements with Vivi; leave art production to Vivi/Rese 2.

## Deliverable

Return a compact source audit, causal system diagram, example life/town trajectories, proposed state/event contracts, failure cases and a prioritized staged implementation plan. Propose the smallest end-to-end playable slice first, then a roadmap. Include explicit acceptance scenarios for scarcity, refusal, cooperation, interrupted construction, deaths, misleading testimony, power changing hands and save/rollback without duplication. Include a sustained 40-actor test plan with measured limits, not an assumed safe capacity.

Research comparable simulation/planning systems using primary papers and official documentation. Cite sources, dates and applicability; distinguish evidence from your hypotheses. Preserve Ground's current model, owner guidance/Thinking, current backend, independent minds, local knowledge, finite resource accounting, saves and settings. Do not request coding subagents, change the repository, migrate the backend or bump a version. Flag open design decisions instead of inventing owner preferences.
