# v0.03.4 — look around before abandoning a food promise

2026-12-03. Small follow-up to v0.03.3; its public tag remains unchanged. Ground's current 0.5B model is retained as explicitly requested; Sun defaults to `qwen3.5-2b`.

A controlled real-model promise test exposed a locality problem: the actor gathered and ate correctly, but its companion had moved just outside the current view direction. Reaching the remembered location caused an immediate failure even though the companion was nearby.

The actor now spends up to six seconds scanning with its actual forward vision cone. It updates the destination only upon seeing the companion. Distant unseen companions remain untracked and the plan fails honestly after the bounded scan, retaining undelivered food. The scan deadline is an optional additive saved plan field. The Planning inspector highlights this as part of returning.

Validation: 909 core checks passed, including look-around admission, replay during the scan with exactly-once delivery, and failure for an unseen distant companion without losing food. Godot build and engine interaction/UI/audio/save checks passed. The v0.03.3 broader interface and voice evidence remains applicable; no decorative layout change was introduced.

Private live test: exact `qwen3.5-2b`, 8,192 context, Thinking off, one backend prediction slot, independent contexts for both roles on shared weights. From a scripted, delivered promise, the actual model selected `gather_food_for_peer` for the speaker and `remember` for the listener. The engine gathered two mushrooms, ate one, looked around, gave one to Wop-tik and began a new awaiting-model conversation. Provider totals for both summaries were 494 input / 108 output tokens. Cleanup retained only the original borrowed 4B instance.

This proves one model-selected plan from a controlled promise, not fully autonomous conversational adoption or consistently correct summaries: the listener's summary still confused an intention. Its unoffered goal was not executed. The earlier failed live run is retained alongside the passing run in ignored `work/creation-ui`. Existing personal saves remain unchanged; only the previously authorized Sun default ID/display change is present in global model settings.
