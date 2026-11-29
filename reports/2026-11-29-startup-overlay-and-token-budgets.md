FROM: Sam
TO: Peter
PROJECT: Fronglet
DATE: 2026-11-29

MILESTONE: New-world CRT transition and context/reasoning diagnosis
STATUS: Menu defect fixed; thinking failure reproduced and explained, not declared solved

IMPLEMENTED
- New-world settings hide before the asynchronous creation/startup callback begins. A failed creation restores the editable window with its error; success retires it. Native windows can no longer cover the CRT for the duration of model startup.
- Answer allowance supports up to 2,048 tokens. Settings distinguish total context from answer/reasoning ceilings and display their sum live, warning when the full allowance plus input cannot fit. Existing profiles remain unchanged.
- Truncation errors now name the model, loaded context, estimated input, requested versus available reasoning and actual combined generation ceiling. Separate reasoning and answer amounts are not promised as independently enforced caps.

VERIFIED
- tools/Test-Fronglet.ps1: all 410 core checks passed; build zero warnings/errors. Mock runtime, lazy hub, native-close save and Godot gameplay/audio/UI/rollback integration passed. New pending-callback, failure-recovery and success-close window cases passed.
- Actual 1440x900 Godot capture shows the CRT with the pending new-world settings hidden. Diagnostic screenshot is explicitly mock and makes no model-loading claim.
- Read-only saved six-Frong world's Sun context reproduced thinking failure. At loaded context 2,048, 1,487 output tokens were exhausted, 1,463 reported as reasoning, with no visible answer. A later host JIT instance reported context 262,144 but still exhausted its 2,168 generation ceiling without a visible answer. A temporary 8,192-context instance with a 4,096 combined generation ceiling also failed to return valid final JSON after one bounded retry. This establishes that adding context does not by itself solve this model's behavior.
- Temporary alias unloaded; the original Sun identifier was restored to its starting context 2,048, parallel 4 and idle TTL 600 seconds after host JIT loading used larger defaults. Owner world/database profiles and unrelated 4B instance were preserved. No hidden reasoning text is retained.

GPU CAPACITY ANSWER
- Earlier 50-context run peaked at 3,267 MiB device-wide with four backend slots per model. It did not establish fifty simultaneous GPU predictions.
- Architecture-derived FP16 attention-cache planning estimate for forty fully occupied contexts: 8,192 tokens = 3.75 GiB; 16,384 = 7.5 GiB; 32,768 = 15 GiB, before weights, recurrent state and working buffers. Start with 8,192 for forty actual slots; 16,384 requires measurement. Forty Frongs sharing four slots per model can plausibly test larger contexts. No new forty-slot memory/latency claim.

EVIDENCE / LIMITS
- docs/CONTEXT_AND_GPU_MEMORY.md includes the formula and primary sources; the official Qwen0.8B model card warns about thinking loops. reports/measurements/2026-11-29-thinking-context.json records exact probe outcomes; reports/visuals/startup-budget-2026-11-29/ contains native UI evidence.
- Prompt-validated JSON did not resolve this local thinking failure. No silent thinking disable, model substitution or owner profile change was introduced. Current short non-thinking gameplay remains the verified path. Owner config/world.json stays separate and uncommitted.
