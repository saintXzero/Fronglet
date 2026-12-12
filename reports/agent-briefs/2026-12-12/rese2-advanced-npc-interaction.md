# Sam to Rese 2 — advanced NPC interaction research

2026-12-12. The owner requests research into advanced AI/NPC interaction tactics used by games and open-source projects, then original Fronglet implementations based on their philosophy. **Several focused outputs are welcome.** This is a separate gameplay research unit, not permission to change or merge the house experiment.

## Start with the actual project

Public repository: https://github.com/saintXzero/Fronglet. Use the supplied source snapshot and its exact baseline manifest if public branches lag. Gameplay on the current working branch is based on `26f81ddcbc9f809ef4172c730403d25d85885be4`; subsequent primary commits add evidence/handovers. The source receipt identifies the precise packaged HEAD. The isolated house branch is presentation-only and not your gameplay baseline.

Read `AGENTS.md`, `docs/ARCHITECTURE.md`, the current unfinished-work audit, the December4 integration acceptance and December5 follow-up report, then relevant source. Older milestone descriptions may be stale. Do not mistake authored tests, engine admission or handover promises for demonstrated natural behavior.

Existing foundations: engine-owned finite resources/needs, local hearing and cone sight, causal appraisals, observer-specific memories/death beliefs, bounded group turns, inference permits, typed food-sharing/friend/settlement/provisioning tasks, finite hall/house construction, and functioning observer-placed workplaces. Ground's current small model and Sun's configured model, editable guidance and Thinking preferences must remain intact. One pending inference decision per actor; ordinary requests use one permit and meditation two. Numeric state and transfers stay authoritative outside the LLM.

Failures to address: mirrored dialogue, identity confusion, invented shared experience, weak follow-through, little sustained communal activity and no demonstrated full autonomous town loop. In the latest diagnostic, no noncontributor received a captured hall-meal offer; do not conclude that another resident refused a known meal. Keep discovery, memory, eligibility, selection and execution failures distinct. Autonomous murder/power are future goals, not current implemented capabilities.

## Research question

Which proven interaction architectures would most improve believable lives and emergent communities under Fronglet's local-model and GPU constraints? Research primary technical accounts and inspect actual open-source implementations where available. Games such as The Sims, RimWorld, Dwarf Fortress, F.E.A.R. and social/drama simulations are possible starting points, not assumptions about their internals. Include LLM-agent projects only where source and evaluations support their claims. Compare shipped systems, research prototypes and marketing claims explicitly.

Investigate complementary mechanisms rather than collecting buzzwords:

- Needs/utility, affordance discovery, action planning and task interruption: when a deterministic system should decide and when a model adds value.
- Social commitments, shared activities, turn-taking, speech acts, common ground and truthful reports of actual actions. How can two Frongs cooperate without scripted generosity?
- Episodic/semantic memory, beliefs, provenance, uncertainty, topic progression and forgetting. How can an actor retrieve a relevant fact without scanning a large dossier each turn?
- Reputation, witnessed actions, gossip, reciprocity, conflict escalation/de-escalation and subjective status. How could care, betrayal, crime or leadership eventually emerge without forced leaders or omniscient accusation?
- Time budgets, hierarchy of update rates, event-driven reasoning, compact state, caching, batching and LLM fallbacks. Fit a40-actor world with bounded permits rather than one costly generation per actor per tick.

Keep HD2D in mind only where observable behavior needs presentation hooks: looking, waiting, pointing, working together, sitting/thinking and readable intent. No asset redesign or renderer migration in this research.

## Requested separate outputs

1. **`01-evidence-and-tactics.md`** — a concise source-backed comparison. For each mechanism give original links, inspected source paths/commit where available, demonstrated behavior, limits, computational assumptions and what evidence is missing. Cite primary sources near claims. Record licenses if inspecting source; publicly visible does not automatically mean reusable.
2. **`02-fronglet-original-design.md`** — propose at most three complementary mechanisms with explicit state ownership, events, lifecycle, local evidence rules and failure paths. Explain the philosophy learned from sources and the original Fronglet design derived from it. Do not paste/translate others' implementations, copy proprietary content or reproduce a distinctive patented mechanism. Avoid parallel planners, duplicate inventories and a new monolithic prompt.
3. **`03-evaluation-and-budget.md`** — matched baselines and falsifiable acceptance probes: meaningful conversation progression, valid refusal, surviving interrupted promises, correct testimony, finite transfers and emergent joint activity. Separate deterministic fixtures from unforced live adoption. Account for requests, retries, repairs, input/output/reasoning tokens, latency, failures, memory and cost per accepted behavior; unavailable telemetry stays unavailable. Prompt-token savings alone are insufficient.
4. **`04-priorities-and-coda2-brief.md`** — choose the smallest high-value first implementation and give an independently reviewable Coda2 assignment with current code touchpoints and tests. Put broader town life, conflict and power behind explicit prerequisites. Preserve saves/settings/backend/model choices; no release or version bump. If advanced politics conflicts with AGENTS, label it a future owner decision rather than silently overriding it.
5. Optional **`05-later-experiments.md`** — short independent research notes where a topic deserves more depth. Rank uncertainty and avoid turning all hypotheses into implementation scope.

Return each output as a named document in your own package, with an executive summary that says what to implement first and what to reject for now. If evidence does not justify a mechanism, say so. No need to fill a token target. The owner will relay your response; do not contact agents or write remotely. No game code should be copied or implemented as part of this research return; Sam will build original versions after reviewing the evidence and bounded briefs.
