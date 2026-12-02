# v0.03.2 — conversation laboratory, friend visits and shared runtime

2026-12-02. Implementation and regression validation completed. Semantic quality remains partial, especially on the installed 0.5B/0.8B pair. Bionic remains the backend; v0.04 is reserved for the direct llama.cpp migration.

## Changes

- Standalone conversation lab: exact-profile probes, pair/group exchanges, baseline speech-builder comparison, private readable transcripts, rejected visible JSON, usage and cleanup evidence. A selected save is read-only and its profiles are copied privately.
- Attributed chat roles, bounded delivered history, newest eligible group turn, conservative recent partner-echo rejection and one bounded repair for echoes/impossible bodies. Generic anatomy no longer leads every speech prompt. Physical constraints remain available when relevant and impossible abilities are rejected.
- Plain/direct speech contracts describe actual field values, avoiding the observed failure in which a 4B model returned the supplied schema. Validation is unchanged in authority; this does not prove universal transport reliability.
- Model-selected visits to a remembered friend; developer target selection with **Walk over & talk**. Existing navigation, needs and capacity apply. Visits and awaiting-model openings survive checkpoints/rollback. No fabricated greeting is played.
- Shared Godot discovery and one-time registration; canonical source/play, release and archive folders documented. Engine moved with all 82 files hash-verified. Existing download shortcuts forward to the canonical game.

## Validation

- **858 ordinary core checks passed.**
- **29 aggregate suites / 742 assertions passed.** Original Coda acceptance probes retained; added identity/echo, body grounding/repair, transport, friendship, group hearing and save fixtures.
- Shared-runtime resolver: seven precedence/path/rejection checks passed. Current and preserved v0.03.1 builds found the shared engine.
- Current Godot build: zero warnings/errors. Engine mock scene, lazy hub, native save-on-close, interaction/audio/render/UI checks, developer walking callback/checkpoint, P6 navigation/keyboard review and hub exit passed.
- **90 copied owner databases** loaded and round-tripped without failures, preserving identities, time, terrain, finite timber and vocabulary.
- **198 non-log owner files unchanged** by SHA-256, including settings and saves. Godot rotated five diagnostic logs. The owner world.json edit remains uncommitted. No personal profile or save was replaced.

## Real-model evidence and limits

Private evidence is under ignored `work/conversation-lab`; it is not included in public commits. All measured examples below used Thinking off. These are isolated samples, not sustained capacity or naturalness guarantees.

The installed Qwen2.5-0.5B / Qwen3.5-0.8B Artemis pair was tested through a read-only copy of the latest world's exact profiles. One candidate trial accepted 6/6 matched probes, 13/16 free-pair attempts and 10/11 group attempts. Transcript review still found perspective errors, evasion and semantic repetition. Syntax acceptance is not semantic acceptance.

That six-probe trial reported **2,236 candidate versus 1,990 baseline input tokens** (about 12.4% more). It supplied more explicit attributed history. This is not a token-efficiency improvement, and divergent free runs cannot be compared by total tokens. No Thinking-on improvement was measured.

A separate 4B comparison retained the pre-existing 4B instance and used isolated temporary instances with the selected diagnostic profile. Raw rejected capture exposed literal schema reproduction. After the typed-field contract change, both introduction probes produced valid replies. An intervening group trial exposed shell hallucinations, motivating the bounded grounding repair and regression fixture.

The final 4B group trial accepted **12/12 candidate speech decisions** and delivered every model line to all three participants; baseline also accepted 12/12. The candidate sample used 12 HTTP requests and needed no repair. It contained related follow-ups and disagreement, but drifted into awkward body/music talk. The earlier repair failure and this clean sample both remain in private evidence. There is no claim of a matched speed gain, elimination of hallucinations, or consistently natural tiny-model conversation.

Every completed lab run recorded preserved pre-existing inventory after cleanup. Final inventory contained only the original `qwen3.5-4b`, observed context 16,128 and four backend prediction slots. No lab-owned instance remained.

An 8K context / 4K reasoning allowance remains an unmeasured target. Reasoning, prompt/history and visible answer share the context, and the allowance is per request. Active dialogue is removed from subsequent prompts when the session ends; summaries and bounded attributed memories remain. The game does not claim to erase Bionic's backend KV cache.
