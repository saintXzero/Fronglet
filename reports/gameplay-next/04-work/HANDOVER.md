# Unit 04 | Bounded voluntary restaurant work

**Baseline:** `7e0dbf0f12b9b16808c670f59fb5e9898d290cf5`, tree `f624fc13e4ca041d9e5799558a87b483b736bdcc`. Independent worker: `gpt-6.2-astra`, reasoning `max`. This is opt-in development work, not a default policy or release.

## What was already in the game

The original source is the primary reference for this integration. [GameplaySystems](../../../src/Simulation/GameplaySystems.cs), particularly `TryStartWork`, already lets a generic model-selected “work” action claim a visible restaurant/workshop. The observer can also assign roles. The fish action equips a real rod, walks to a known/seen shore, spends work time and credits a raw fish. Cook walks to a kitchen, debits the allocated raw fish using [SharedInventory](../../../src/Simulation/SharedInventory.cs) and creates an actual served `Food`. The two-worker workshop, three-worker kitchen, manual jobs, designated forestry, existing recipes and finite hall/house construction are not new here. [TaskPrompts](../../../src/Inference/TaskPrompts.cs) previously described generic work only as “Work is available.” Generic workers stay assigned/restart; a creature couldn't select **one finite meal at a particular visible workplace** and go back to other decisions.

## Delta and limits

[AutonomousWorkKitchen](../../../src/Simulation/AutonomousWorkKitchen.cs) adds one separately selectable option identifying a local kitchen with capacity, no served fish in sight, an actual ingredient/tool source, approximate travel and a one-meal stopping condition. Local observation stays within the ordinary 50-unit inventory reach, field-of-view and walkable route. Only a personal rod or explicitly collected **real rod in that kitchen** counts, never another owner's pack or aggregate stock elsewhere. Vacancies bind only at selection; ingredients, pay, generic “town demand” and unobserved beliefs are never invented. Both species can choose it; there is no species weight or mandatory profession. Self-care, ordinary jobs and other alternatives retain their original indexes.

Acceptance rechecks the exact kitchen, free seat, source and stage; stale selection never targets a substitute. `StepWork` alone captures, debits, serves and records the food. The new wrapper does not produce items. The worker leaves after that one serving or on survival interruption, loss of tool/target/input/seat, cancellation or disabled reload. Already received resources stay in their real container. A shift is not an entitlement to a diner or a promised meal: unit 05 can observe and use only the ordinary `Food.Id/Kind/Portions` after service. This does not open autonomous founding of restaurants/workshops and does not claim that town progress, repeat employment or population-scale inference is solved.

## Dot-only wiring (no shared files in this unit)

1. On construction/restoration, set `world.AutonomousWorkCandidateEnabled` from explicit `--autonomous-work-next`. Never persist a preference or set it in normal play.
2. In `SimulationWorld.Capture`, wrap only the existing nonsocial settlement list: `WithAutonomousWorkOffer(creature, GetSettlementOffers(creature))`. The existing parser already formats, validates and maps this ordinary `settleN` response.
3. At entry to `AcceptSettlementOffer`: `if(offer.Action==AutonomousKitchenAction)return TryAcceptAutonomousWork(f,offer);`. The method rechecks all eligibility.
4. In `SimulationWorld.Step`'s per-Frong loop before the dead/held checks, call `CheckAutonomousWorkInterruption(f);`. Just before baseline `if(StepWork(f,dt))continue;`, call `if(StepAutonomousWork(f,dt))continue;`. Optional immediate pickup release: `InterruptAutonomousWork(f,"I stopped because I was picked up.");`.
5. No schema or global project edit needed. Existing `WorkplaceId/WorkerIds/WorkRole/Action/WorkProgress` store the bounded shift and phase. A default-off reload releases the special role without producing or rejecting stock. The separate tool references the existing core. Staged registration proof used a disposable exact input copy with steps 2, 3 and 4; the actor flag was set explicitly in fixture code.

## Evidence

See [RECEIPT.txt](RECEIPT.txt) and [runner instructions](../../../tools/settlement-work/README.md). Independently built and tested here using .NET SDK 11.0.101 and the Linux SQLite adapter. Guarded, isolated synthetic fixtures demonstrate a physical catch → cook → serve → different creature's actual pickup/consumption; they do not prove a real model elected that sequence. Stale/full/depleted/unseen/lost tool, hunger/sleep priority, refusal, cancellation, rollback and conserved stock are covered. No private inputs, weights, process inventories or saves are included.

No live selected GGUF/model, Windows native game, long soak, or natural-adoption result was obtained in this environment. See the exact local command for the counterbalanced live/staged opportunity protocol. Keep the candidate off pending Sam's prior/default versus candidate review.
