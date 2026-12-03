# v0.03.5 — dialogue efficiency and repetition controls

2026-12-03. Ground remains qwen2.5-0.5b-instruct; Sun remains qwen3.5-2b. Owner profiles, Thinking choices and personal saves are preserved. This update keeps Bionic; v0.04 remains reserved for direct llama.cpp.

## Research and resulting decisions

[Qwen's official 2B card](https://huggingface.co/Qwen/Qwen3.5-2B) recommends different sampling settings for different tasks, including presence penalty 2 for non-thinking text, and warns that high penalties can degrade language quality. Its small-model Thinking-loop warning also means larger reasoning budgets do not guarantee useful reasoning. We tested penalties 0, 0.6, 1.2 and 2 rather than applying a vendor recommendation to every Frong. Results were mixed across models and revisions: existing/default penalties remain **0**. An optional per-profile **Speech variety (presence penalty)** control is exposed. It applies only to speech; action and summary sampling are unchanged. Missing fields in older profiles default to 0.

[LM Studio's official API documentation](https://lmstudio.ai/docs/developer/openai-compat/chat-completions) documents presence penalties. The Qwen direct transport now also preserves this setting. [llama.cpp's server documentation](https://github.com/ggml-org/llama.cpp/blob/master/tools/server/README.md) describes prefix-cache reuse. Stable editable guidance now comes first, but no cache-hit or latency improvement is claimed: the current host controls cache behavior.

[Lost in the Middle](https://arxiv.org/abs/2307.03172) motivates placing the immediate task where it is easy to retrieve; its older-model experiments are not proof for these models. The latest delivered question is now last, with an explicit answer-first task. [Dialogue unlikelihood research](https://aclanthology.org/2020.acl-main.428/) distinguishes copying from context, self-repetition and frequent bland utterances. We use that distinction for evaluation and bounded inference-time checks; no training or fine-tuning was performed.

## Implementation

- Shorter state prompts retain identity, editable guidance, needs, causal feelings, relevant evidence and actual action outcomes. Body instructions are conditional on the topic. Personality is expressed as behavioral guidance before the actor's first non-question turn rather than repeated adjective lists.
- Own earlier lines appear once as assistant history. Other speakers remain attributed user turns. Removed the second verbatim copy disguised as a negative example. Whole optional history/evidence records are dropped when context is tight; the latest addressed question and owner guidance are retained.
- Direct dialogue instructions discourage third-person narration, question mirroring and reciting the prompt. Clear adoption of another participant's name and long copied passages can receive at most one grounded repair. Short natural agreements remain permitted. These are narrow checks, not a semantic repetition detector.
- Gameplay's old 100-character grammar ceiling could leave unfinished fragments in history. Complete replies now fit up to 512 characters, still capped at 180 answer tokens or the profile's lower allowance. Three short sentences remain a **goal**, never a rejection/retry criterion. Preview/world distinction is explicit rather than inferred from that limit.
- Complete longer utterances persist through delivery, social archives, summaries, save and rollback. Reflection transcripts select complete lines within their existing bound. Dialogue rendering retains three bubbles and wraps full text. Old saves remain readable; older executables may reject newly saved utterances longer than their former 120-character validation bound.
- Added a reproducible matched sampling sweep and production pair/group trials. Raw evidence stays private because it contains editable guidance. There is no extra critic request or mandatory planning request per sentence.

## Measured fixed-input comparison

Actual selected models, 2,048 context, 120 configured output tokens, Thinking off, three explicit seeds and four fixed contexts per model. The exact v0.03.4 speech builders are preserved for evaluation; both paths use current transport and validation. Fixed probes use the same 100-character task on both paths to isolate prompt changes. All provider counts include any repair requests. The five variants total 120 logical probes. Model caches/sampling can be nondeterministic despite explicit seeds.

| Model / builder, penalty 0 | Probes valid | Input tokens | Output tokens | HTTP attempts |
|---|---:|---:|---:|---:|
| Ground / v0.03.4 | 12/12 | 4,908 | 255 | 13 |
| Ground / compact | 12/12 | 3,867 | 270 | 13 |
| Sun / v0.03.4 | 12/12 | 4,698 | 263 | 12 |
| Sun / compact | 12/12 | 3,657 | 262 | 12 |

Combined: **9,606 → 7,524 input tokens (21.7% fewer)**; **10,124 → 8,056 total tokens (20.4% fewer)**. Output increased slightly, 518 → 532. These are 24 matched probes per builder, not sustained ecosystem, Thinking-on, GPU-capacity or general model benchmarks. Longer complete production replies can use more output tokens. Earlier intermediate builders achieved different reductions; the table identifies the final builder.

The narrow expected-word marker improved Ground 6→7/12 and stayed Sun 5→5/12. That tiny diagnostic is not evidence that conversations became natural. Penalty sweeps did not consistently improve these markers, and earlier runs showed question-only answers at stronger penalties. [Public aggregate counts](2026-12-03-dialogue-efficiency-counts.json) omit private prompts/transcripts.

## Live group review and limits

The final production group sample accepted 16/16 candidate turns versus 9 accepted / 2 rejected attempts before the baseline exchange ended. Different paths diverge: their total tokens and lengths are **not a paired performance comparison**. The candidate developed a topic about group symbols, but still produced generic agreement, an invented sky home and indirect name confusion. The checks do not catch every paraphrase, false belief or unsupported detail. Tiny-model semantic quality therefore remains partial; raising penalties or adding retries indiscriminately would not resolve it efficiently. No claim is made about reduced Thinking tokens or 40-creature capacity.

Owned test instances unloaded. Inventory afterward retained exactly the original borrowed qwen3.5-4b instance, context 16,128 / parallel 4. All **166 recorded owner configuration/save files** have unchanged SHA-256 hashes.

## Validation and reproduction

922 ordinary core checks; 32 aggregate suites / 800 assertions; full Godot build, mock scene, lazy hub, close/save, input/render/audio/creation/pause/rollback/exit checks passed. Native creation/settings and complete scripted dialogue were captured and inspected at 1440×900 and 960×640. Render captures prove layout, not model naturalness or performance. The prior same-size creation captures are retained for comparison.

- [Models, 960×640](visuals/overhaul/dialogue-efficiency-2026-12-03-960x640/new-world-1.png), [previous same-size models](visuals/overhaul/creation-after-2026-12-03-960x640/main-menu-tab-1.png).
- [Complete dialogue, 1440×900](visuals/overhaul/dialogue-efficiency-2026-12-03-1440x900/complete-dialogue.png), [960×640](visuals/overhaul/dialogue-efficiency-2026-12-03-960x640/complete-dialogue.png). Text is scripted to test layout and is explicitly not an LLM quality result.
- `tools/Test-DialogueEfficiency.ps1 -Cases matched` tests unchanged selected profiles with explicit sampling variants. `-Cases group -Turns 16` or `-Cases pair` produces readable free transcripts and token evidence. See [laboratory guide](../docs/CONVERSATION_LAB.md).
