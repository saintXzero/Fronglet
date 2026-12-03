# Creation, conversation preview and personal plans

Sun defaults to the exact installed `qwen3.5-2b` identifier for new worlds. Existing saves and named model setups keep their saved profiles.

New World has four tabs:

- **World:** name, seed, opening, population and map size. Save setup / Load setup stores the complete draft, including model profiles and personality defaults.
- **Models:** API addresses, exact model IDs, generation settings and editable creature guidance, directly in the tab.
- **Personality:** separate Ground and Sun defaults. Traits and individual variation use 0–1 sliders. Starting needs remain below the traits. The type editor also accepts additional configured type keys; it does not edit individual preview speakers. Defaults apply to future creatures, preserving existing individuals.
- **Conversation:** a scrollable text-only chat using those models and personality distributions. No world, creature entity or save is created. Participants and message count are configurable; sound is enabled by default. Each participant writes a personal summary after the delivered exchange.

Spoken replies request **at most 180 answer tokens**, or a lower selected allowance. They aim for one to three short sentences. Sentence count is guidance: a complete four-sentence reply is accepted without trimming, rejection or an additional request. Thinking preferences remain unchanged. As elsewhere, compatible hosts share a combined generation allowance; a separate hard visible/reasoning split cannot be guaranteed by every server.

**Keep models loaded** manually loads the selected local models and reuses their weights across tests. Sampling and guidance edits can reuse the loaded models. Changing model IDs, API endpoints, load context or backend prediction slots releases the previous preview lifecycle. Stop cancels the exchange; leaving creation, creating the world or exiting drains the preview before releasing owned models. Existing borrowed instances are preserved. Cleanup failures retain the workload lock and expose Retry cleanup.

## Sound systems

Choose **Sound 1.0** or **Sound 2.0** in Conversation, or in Settings → Audio. The choice is saved with the world and complete world setups. Settings voice preview can audition the selected draft sound without changing paused world speech.

Sound 1.0 preserves the original neutral seeded word motifs. An exclamation gives its sentence a modest volume increase; a question raises the ending word's pitch. Sound 2.0 adds more seeded melody shapes, articulation, ornament and vibrato. Both use the same persistent word IDs and seeds. Switching the sound system does not rewrite the saved language. The nonverbal fear scream and the bounded voice pool remain separate.

## Planning

Select a Frong and open **Planning** to see its current or latest personal plan, progress and outcome.

The first supported goal is a promise to gather and share food. After an actually heard conversation, the promising speaker can choose that goal while summarizing. The simulation requires an explicit own commitment, an eligible recipient, a visible reachable source of at least two finite food portions and inventory capacity. A question or another speaker's promise cannot grant a plan.

The Frong walks to the source, takes two portions, eats one if hungry, returns to the companion's last known location, transfers one portion and attempts a fresh conversation. The new response receives the actual outcome as evidence. Group-wide promises do not invent a single recipient; an addressed promise can target the person who heard it.

On reaching the last known location, the Frong can spend up to six seconds looking around. This uses its real vision cone; it does not track hidden companions. The scan deadline is saved and resumes after reload.

Urgent needs, injury and ongoing conversation pause the promise. Missing food, an unreachable route, a missing companion or a deadline produce an honest failure with remaining belongings retained. Delivery uses the existing finite inventory transfers. Plans and pending summaries persist through saves and rollback, including exactly which transfers have already occurred.

This is a bounded first planning goal, not a general-purpose planner for arbitrary tasks. The model's adoption of a goal and its conversational naturalness remain model-dependent. Successful JSON and physical regression checks do not prove semantic quality or sustained population capacity.
