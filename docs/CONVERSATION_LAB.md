# Conversation laboratory

Open **Conversation Lab.cmd** in the current project. Bionic and the selected local models must be available. The lab runs separately from the game and writes a readable HTML transcript, Markdown and detailed JSONL under ignored `work/conversation-lab`. It holds the same backend workload lock as a live world. Close and drain any active world or Benchmark session first.

By default it tests `config/model-settings.json`, preserving model IDs, prompts, sampling, context, Thinking, backend slots and timeouts. To test a particular saved world instead:

```powershell
./tools/Test-Conversations.ps1 -World "$env:APPDATA\Godot\app_userdata\Fronglet\worlds\<world-id>\world.sqlite" -OpenReport
```

The SQLite source is read-only. Its profiles are copied to a new private directory; the owner save and model setup are not edited. A legacy save without embedded profiles needs an explicit `-ConfigDirectory` instead. For quick or focused trials:

```powershell
./tools/Test-Conversations.ps1 -ConfigDirectory ./config -Cases group -Turns 12 -Planning off -OpenReport
./tools/Test-Conversations.ps1 -ConfigDirectory ./work/my-private-profile -Cases probes -Planning social
```

`-Cases all` includes six matched single-response probes (introduction, preference, feelings, follow-up, topic fatigue, salient event), a pair and a three-person group. `pair`, `group` and `probes` select subsets. `-Turns` limits model response attempts in each free exchange, not guaranteed accepted dialogue length. Simulated playback/comprehension advances deterministically; real requests use production admission, timeouts, validation, hearing and memory delivery. One group member responds while the others listen.

Both builders receive the same starting snapshot. The baseline preserves the exact v0.03.1 **speech builder**, using current validation and transport; it is not an emulation of the entire historical game. Free runs diverge after the first response and are separate behavioral samples. Compare input tokens on matched probes, not totals from exchanges of different lengths. Sampling is stochastic; repeat before making a performance or quality claim.

The report includes errors, rejected visible JSON, profiles, Thinking budgets, real provider token counts, latency and backend cleanup evidence. Rejected response capture is an explicit private lab option; it is absent from ordinary gameplay telemetry. Hidden reasoning is never recorded as speech. Exact echo counters are diagnostic flags, not a naturalness score. Read the transcript for question answering, perspective errors, unsupported shared history, generic filler and semantic repetition. A syntactically valid reply can still fail that review.

Ctrl+C cancels the workload and drains its scheduler. Cleanup unloads only instances this process demonstrably owns and checks that pre-existing inventory remains unchanged. Partial JSONL survives failures; never run two labs against the same output file. The report can contain editable private guidance, so keep it out of public commits.

## Runtime behavior

Conversation requests now distinguish our earlier assistant turns from attributed user turns belonging to other Frongs. Only delivered, audible speech is eligible. The game supplies up to six recent delivered turns, and the request retains a bounded subset plus the latest addressed turn. Group replies follow the newest eligible utterance rather than preferring an older question over a later answer. Recent verbatim partner echoes and repeated own lines are rejected; short agreements remain allowed. A poor model can still produce paraphrased repetition or evade a question.

Friendship can offer the model a `seek_friend` action based on a remembered living friend, affinity, needs and last known position. Walking uses normal navigation, respects urgent needs, and does not track unseen movement. If available, the friend joins a real meeting and the model supplies the opening words. In developer mode, select a Frong's **DEV** control, choose a target and press **Walk over & talk**. The developer override may track its target; it still walks, observes capacity limits and checkpoints the pending visit. Visits and awaiting-model conversations survive save/rollback.

## 8K context / 4K reasoning target

These are not independent memory pools. An 8,192-token context must accommodate instructions, history, retrieved facts, reasoning and the final reply together. Reserving 4,096 for reasoning leaves roughly 4K for everything else. The host exposes a combined generation limit; the game requests the configured reasoning allowance but cannot enforce a separate hard reasoning partition or guarantee the model stops thinking.

The reasoning allowance currently applies per request, not as one pool shared across a whole conversation. Hidden reasoning is never added to later dialogue prompts. Each request is rebuilt from current state. After a conversation ends, its full active thread is absent from future prompts; summaries, selected attributed facts/questions and bounded personal memory remain. That does not issue a backend KV-cache erase. Bionic manages its own cache and prediction slots. Listeners update game memory without an LLM request, so three participants do not require three simultaneous generation slots. Population, inference permits, backend prediction slots and per-request context remain separate settings. Thinking-on capacity and semantic quality require their own measured lab runs.

Concrete partner echoes and impossible body claims get at most one grounded repair request. Scaffolding and unrelated validation failures keep their existing rejection policy. A second invalid repair is rejected, not spoken. This adds a request only when repair is needed; it is not a measured latency improvement.

The new reader accepts prior v3 saves. Pending friend visits are additive, and a conversation may now be saved before its model-generated opening. Older builds may reject that new awaiting-opening state; retain an older checkpoint when downgrading the application.


## v0.03.5 efficiency comparison

`./tools/Test-DialogueEfficiency.ps1 -Cases matched` runs four fixed cases × three seeds × every selected model, comparing exact v0.03.4 speech builders against current code and speech-only presence penalties 0, 0.6, 1.2 and 2. Context, Thinking and output allowances come from the selected profile. Explicit seeds/sampling variants are lab-only; saved settings stay unchanged. Fixed tasks use the same 100-character limit on both paths. All attempts, including repairs, contribute to provider token totals. Output must be a new private JSONL file; it can contain your editable guidance.

`-Cases group -Turns 16` or `-Cases pair` runs diverging production conversations, including complete candidate replies up to 512 characters. Those runs create HTML/Markdown transcripts. Compare naturalness by reading the actual turns; do not compare aggregate token totals between different conversation paths. The original conversation launcher remains available for the older v0.03.1 comparison.

Stable owner guidance comes first; recent delivered history appears once, with a bounded subset and latest question last. Optional evidence/history trimming removes whole records. Speech variety is configurable under model settings and defaults to 0. Strong penalties can make names, language or facts less reliable. Exact identity adoption and long context-copying get at most one repair; paraphrased repetition and indirect name confusion remain possible. No sentence-count rejection is used. Thinking allowances and permit scheduling are unchanged. See the [research and final measurements](../reports/2026-12-03-v0035-dialogue-efficiency.md).
