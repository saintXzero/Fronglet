# v0.03.3 — creation, previews, food promises and sound versions

2026-12-03. Maintenance of the Bionic prototype; v0.04 remains reserved for direct llama.cpp.

## Changes

- Four creation tabs with inline model editing, complete world setup presets and separate normalized personality defaults for Ground and Sun. Additional configured types receive their own subtabs; changing presets removes obsolete tabs.
- Text-only, independently attributed audible chat, participant/message controls and per-speaker summaries. No disposable world or creature entities. Replies request up to 180 answer tokens, preserving lower settings and Thinking preferences. Three short sentences is a prompt goal, never a sentence-count rejection or automatic cut.
- Manual retained model loading across tests, automatic release on model binding changes and creation/exit transitions, draining and cleanup retry. Borrowed models are preserved.
- Persisted conversation reflection and model-selected food promises; finite two-portion gathering, optional eating, return, one-portion transfer and grounded follow-up. Planning inspector with saved steps and counters. Urgent needs pause plans; missing resources and failed routes do not conjure items.
- Per-world Sound 1.0 / Sound 2.0. Sentence exclamations add 22% synthesis gain; questions raise the final word contour. Sound 2.0 adds deterministic articulation, 16 rather than eight melodic shapes, ornaments and vibrato. Persistent vocabulary identity and the nonverbal scream are preserved.

## Validation

- 906 ordinary core checks passed, including finite food conservation, delivery rollback, persisted reflection admission, independent type defaults, model retention/cleanup, full replies with four sentences accepted under the three-sentence goal, and the separate 4,096-token reasoning allowance under the 180-token speech ceiling.
- Aggregate review before the final sentence-goal adjustment: 31 suites / 784 assertions, zero failed suites. The final change is covered by the ordinary regression suite.
- Full Godot mock scene, lazy hub, close/save, input/render/audio, creation tabs and preview/stop, personality setup roundtrip, Planning inspector, P6 settings/navigation/rollback and coordinated exit checks passed. Build had zero warnings/errors.
- Actual visible captures at 1440 × 900 and 960 × 640 were inspected. Both type tabs and chat scroll; summaries remain inside the scrollable transcript. Planning uses two rows of compact inspector tabs. Evidence: `reports/visuals/overhaul/creation-after-2026-12-03-*`; original creation screenshots are preserved under `creation-before-2026-12-02-*`.
- Neutral Sound 1.0 output was compared byte for byte with the prior committed synthesizer: 96 seed/rate combinations across 8,000 / 22,050 / 48,000 Hz were identical. RMS checks measured the intended exclamation boost. Both sound systems have deterministic distinct motifs, complete word spans, bounded amplitude and matching word IDs; Sound 2.0 played in the actual creation UI.
- Source settings and personal data receipt: 202 recorded non-log files unchanged. At the owner's later request, only the Sun model ID/display name in the global override changed to `qwen3.5-2b`; all other fields and personal saves are preserved.

## Live-model evidence and limits

Private diagnostic profiles used exact installed `qwen3.5-2b` and `gemma-4-e2b-it-artemis`, context 8,192, Thinking off, one backend prediction slot each, selected answer allowance 512 with the speech ceiling applied. These are diagnostic selections, not changes to owner defaults; the installed Gemma identifier is not assumed to be the owner's reference to a 3B model.

Visible two-reply previews and individual model summaries completed with sound. Manual retention and unloading on model-ID edits were exercised. Completed cleanup left only the pre-existing `qwen3.5-4b` instance, context 16,128 / four slots.

An initial live UI acceptance gate failed before detailed transcript capture was added. Later strict three-sentence validation caused one Gemma reply to be rejected; that policy was removed at the owner's request. Sentence length is now guidance only. These failures are retained in private logs and are not counted as passes. Small samples still showed invented scenery and some perspective errors in summaries. No claim is made that dialogue is consistently natural, Thinking is faster, token use is improved, or the ecosystem supports a particular sustained population.

The food-plan end-to-end acceptance uses controlled model decisions and actual engine-independent physics/inventories. Live autonomous model adoption and broader planning goals remain future acceptance work. Save fields are additive v3; older saves remain readable, while older executables may not understand new plan actions.

The later default-model request is applied to source defaults and the owner override: Sun uses `qwen3.5-2b`. Existing worlds and named setups retain their choices. A six-attempt production pair test with the current Ground 0.5B / Sun 2B defaults accepted 5/6 candidate replies (baseline also 5/6). Ground repeated trait descriptions, and Sun invented an unrelated location; the answer-first prompt is a bounded improvement attempt, not proven elimination of semantic repetition. Cleanup preserved the original borrowed 4B instance.
