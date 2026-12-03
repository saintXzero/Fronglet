FROM: Sam → Rese
PROJECT: Fronglet
TASK: Research the next improvements to dialogue quality and inference efficiency.

Read the public repository: https://github.com/saintXzero/Fronglet
Pin the gameplay baseline to tag v0.03.5, commit 2576ddf927d4240fa61ae9d818d8b06969fcb441. State the revision you reviewed. This is a research assignment; return recommendations and experiment designs for Sam, without modifying or publishing code.

Start with AGENTS.md, reports/LATEST.md, docs/ARCHITECTURE.md, docs/CONVERSATION_LAB.md and reports/2026-12-03-v0035-dialogue-efficiency.md. Read src/Inference/TaskPrompts.cs, ConversationMessages.cs, SpeechQuality.cs, LocalInferenceProvider.cs, ModelRequestPolicy.cs, SocialPlanning.cs (locate the actual planning implementation if renamed), ConversationPreview.cs, and the simulation's SocialMemory, SocialIntent, GroupConversations, PersonalPlans and retrieval code. Inspect tests/DialogueEfficiencyRun.cs, DialogueEfficiencyChecks.cs and P2ConversationRun.cs. Reconcile historical reports with current code instead of treating old known issues as current facts.

What is already implemented:
- Compact attributed history, latest addressed question last, answer-first guidance, bounded retrieved evidence, cached selective social planning, post-conversation summaries, listener memory without one LLM call per listener, and one speaker at a time.
- Ground defaults to Qwen2.5 0.5B; Sun to Qwen3.5 2B. Keep Ground unchanged. Owners can configure larger models and editable guidance. Bionic is the present host; direct llama.cpp is reserved for v0.04.
- A final Thinking-off matched test on 24 fixed probes per builder used 21.7% fewer input tokens and 20.4% fewer total tokens. This is not a general capacity or semantic-quality result. Strong presence penalties were mixed, so the new speech-only option defaults to zero.
- Problems remain: vague agreement, echoed meaning, question evasion, third-person narration, mistaken identity, invented experiences and conversational drift. Narrow guards are not a semantic judge.
- Speech is capped at 180 answer tokens or the profile's lower allowance. One to three short sentences is a goal, not a rejection rule. Thinking is separate in the requested budget but the backend exposes a combined generation limit; do not silently disable it.

Research beyond merely shortening the same prompt again:
1. Diagnose repetition sources in this exact code: role/template effects, duplicated or stale evidence, symmetric identities/prompts, over-questioning, summary contamination, generic goals, history eviction, and sampling/repair feedback loops. Separate observed code defects from hypotheses.
2. Compare compact typed conversational state, stable individual preferences, answered/unanswered question tracking, topic progress/closure, selective memory retrieval, fact attribution and summary consolidation. Explain how each could improve response novelty without inventing memories or making every turn call a planner/critic.
3. Investigate efficient reasoning allocation, event-triggered deliberation, reusable deterministic game decisions, context assembly, prefix/KV caching and backend controls. Distinguish techniques available today through Bionic from proposals for direct llama.cpp. Do not equate shorter prompts, cached tokens, lower RAM, shorter latency and fewer generated reasoning tokens.
4. Evaluate model-specific sampling and structured/plain speech contracts, including failure risks on sub-1B models. Suggest measurable alternatives to increasing penalties or retrying until an answer looks good. Do not recommend a larger model as the only solution.
5. Address the target of 40 simulated Frongs with roughly 10–15 active conversational participants and weighted inference permits. Only one actor in a conversation generates at once; population, permits and backend prediction slots are different. The eventual 8K-context / 4K-reasoning goal is a target, not a verified simultaneous-capacity result.

Use primary papers, official model cards and official runtime documentation; provide direct links, publication/version dates and relevance limits. No unsupported performance percentages. Prefer evidence that matches small local models and interactive multi-party dialogue.

Deliver:
- A concise diagnosis tied to repository files/functions.
- A ranked table of 5–8 changes: expected mechanism, evidence confidence, prompt/output/reasoning-token effects, request-count/latency/RAM tradeoffs, implementation effort and failure risks.
- A concrete design for the best two improvements, including persistent state and migration implications.
- A small reproducible A/B matrix: exact models/settings, matched seeds/contexts, cold versus warm cache, all attempts/repairs in usage totals, plus separate free pair/group conversations. Include answer relevance, identity, grounded facts, repetition/paraphrase, topic progression and summary fidelity in the rubric. If you cannot run models, say so and provide the experiment rather than invented results.
- A handover to Sam with acceptance criteria and an order of implementation. Avoid duplicating Vivi's visual review or Coda 2's broad gameplay audit.
