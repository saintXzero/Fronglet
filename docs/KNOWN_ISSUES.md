# Known issues and limitations

- The current adult population is a development fixture. The single-egg opening, hatching, care/cleanliness/play, growth and reproduction remain planned.
- Houses, workshops, restaurants and gathering are basic functional systems. Buildings appear immediately when placed; Frongs do not yet plan/build cities themselves. Gates, gathering halls, speaking platforms, self-created hierarchy and observer awareness remain future work.
- Weapons can be crafted, but autonomous attacks from anger are not implemented. Knife bleeding and dropped-stone deaths are implemented with distinct corpses.
- Small real models can choose poorly or produce awkward speech. Valid schema and a passed smoke test do not establish survival intelligence, social quality or emergent civilization. Conversation summaries are engine-written extracts of actual dialogue, not long-term model reasoning.
- Navigation avoids water/void, but decorative props and building walls are not solid routing obstacles. Roofs are open for observation. Wider resolution/DPI and subjective pickup/audio feel still benefit from owner playtesting.
- The island supports up to 64 loaded chunks. Cached expansion was measured on this system, not certified for every population or machine. No sustained FPS gain or infinite streaming claim is made.
- Backend context and prediction-slot settings require model reload in Bionic. Client concurrency alone does not reconfigure existing models. Local optional auto-load uses the default endpoint and existing CLI only; other endpoints rely on their host.
- The 50-context communication benchmark is separate from 50 rendered autonomous creatures. Device-wide GPU telemetry can include other applications and does not prove 50 simultaneous GPU predictions or model weight placement.
- Manual and automatic checkpoints share the last-three backup rotation. Frequent important events can rotate older points. Native window close can lose changes since the latest checkpoint; use Save and exit. Visual pickup height is transient and is not persisted as an airborne simulation state.
- Voices are original synthesized meows, not extracted proprietary audio. Sound-name reproduction, persistent volume/translation preferences and polished audio mixing remain future work.
- Saves use Windows-provided SQLite. No packaged cross-platform export is claimed. Fixed-step catch-up is bounded; asynchronous inference/replay is not deterministic.
