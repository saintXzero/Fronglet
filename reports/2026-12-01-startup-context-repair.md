# v0.03 startup repair — host context normalization

The owner's new-game startup failed in ModelLeaseManager: requested context 16000
was compared for exact equality with native context 16128. A fresh exact Qwen2.5
0.5B load through the installed LMS CLI reproduced that normalization with four
backend slots; its disposable alias was unloaded immediately afterward.

Owned loads now accept an observed context at least as large as requested, matching
the existing preflight capacity check. Requested saved values stay intact. Actual
observed capacity still controls request budgeting. Smaller contexts and changed
prediction-slot counts remain errors with explicit requested/observed details.
Exact resource/instance receipts and borrowed-model protection are unchanged.

Validation: 838 core checks pass, including six added checks covering rounded-up
capacity, undersized capacity, changed slots and cleanup of both accepted/refused
loads. A 60-second real two-creature run using private copies of the owner's
16000-context, Thinking-off profiles received/accepted 23 decisions with zero
errors. The only pre-existing model, Qwen3.5 4B, remained loaded with its original
16128 context/four slots after owned cleanup. This is functional evidence, not
sustained population or Thinking-on certification.

This is a repair to v0.03, not the v0.04 llama.cpp migration. The existing v0.03
tag is retained rather than moved. No personal save or model setting was edited.
