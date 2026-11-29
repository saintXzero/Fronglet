# Context, reasoning and GPU memory

The loaded context holds input plus generated reasoning plus the final answer. An answer allowance of 2,048 and a reasoning allowance of 2,048 request a combined generation ceiling of 4,096, with input needing additional space. An 8,192-token context leaves room for an ordinary compact Frong prompt. The current OpenAI-compatible endpoint does not enforce separate hard reasoning/answer partitions; a model can spend almost all the combined limit on reasoning. Increasing the answer allowance does not change the short-sentence speech contract.

The model settings window now permits answer ceilings up to 2,048, displays the sum live and warns when the requested context cannot hold that sum plus input. Existing saved profiles are preserved. Context is a load-time setting; a field edit does not resize a pre-existing instance. Reload in Bionic to apply it. Startup/error diagnostics use the context reported for the loaded instance, which can differ from saved settings or a host's JIT defaults.

Forty Frongs do not necessarily mean forty simultaneous GPU predictions. The earlier 50-context run used four backend prediction slots per model and reached 3,267 MiB device-wide VRAM. That was a short workload with small prompts, not fifty fully occupied GPU caches. [Bionic's parallel request documentation](https://lmstudio.ai/docs/app/advanced/parallel-requests) distinguishes queued requests from backend prediction slots.

For fully occupied independent contexts, a cache planning estimate is:

`attention KV bytes = live sequences × tokens × attention layers × KV heads × head dimension × 2 (K and V) × bytes per cache element`

From the [Qwen2.5-0.5B configuration](https://huggingface.co/Qwen/Qwen2.5-0.5B-Instruct/raw/main/config.json), 24 layers, two KV heads and head dimension 64 give 12 KiB/token with FP16 cache. From the [Qwen3.5-0.8B configuration](https://huggingface.co/Qwen/Qwen3.5-0.8B/raw/main/config.json), six full-attention layers, two KV heads and head dimension 256 also give 12 KiB/token. Qwen3.5 additionally requires recurrent state for its linear-attention layers. Artemis/runtime details and actual cache precision can differ.

| Full context per active sequence | 40 active sequences: attention KV only |
|---|---:|
| 8,192 | 3.75 GiB |
| 16,384 | 7.5 GiB |
| 32,768 | 15 GiB |

These are derived estimates, not measurements of forty concurrent predictions. Add weights, recurrent state, working buffers, vision components, renderer/display use and runtime overhead. Backends may pool, reserve or fill cache differently. CLI load estimates alone do not establish that forty full contexts fit. On a 12 GB GPU, 8,192 is a reasonable first test for forty actual slots; 16,384 needs measured headroom; 32,768 exceeds 12 GB for that hypothetical FP16 attention cache alone. With forty Frongs sharing four slots per model, 16,384–32,768 is a more plausible range to test. Memory fit does not establish acceptable reply latency.

The 2026-11-29 Sun probe reproduced no final visible JSON at the thinking limit. The saved 2,048-context case exhausted 1,487 generation tokens. A separate 8,192-context instance with 2,048 answer plus 2,048 reasoning also failed after a bounded retry. The [Qwen0.8B model card](https://huggingface.co/Qwen/Qwen3.5-0.8B#thinking-mode) warns about thinking loops. Larger context alone is not a fix for that behavior. This is evidence for this local Artemis setup, not all sub-billion-parameter models. No forty-slot thinking capacity test has passed.
# v0.02 runtime finding

The longer 40-Frong run found backend KV-cache exhaustion with reported context 2,048 and parallel four, including requests whose estimated input plus output was below 2,048. Runtime logs explicitly reported failure to find free KV-cache space. Reported loaded context therefore cannot be treated as guaranteed free space for every concurrently occupied prediction. The exact allocator cause is not established. v0.02 calibration conservatively recommends one client request per managed local model when observed context is at most 4,096; it leaves loaded instances unchanged. A larger context/parallel combination requires a new measurement. See `reports/measurements/2026-11-29-hybrid-cache-evidence.json` and the cognition guide.
