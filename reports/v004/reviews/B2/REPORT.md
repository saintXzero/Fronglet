# B2: independent inference and accounting review

**Candidate tested:** 59c08c7ba01cc9d65681560538653d1d9e02394d, tree d38470d71dcbb621768978a724a816fdc80afb6d, prior to release metadata bump. Linux x86-64, .NET SDK 11.0.101. Local review executable SHA-256 79797d54064c12e60bf6738b29a80934aa04dd00b33c13118dad6267b10f092d, linked core b57b8fc437bd45a9855aee20ce1535661ad3df436040281f541aca2c28d933a1. These hashes identify this build, not a Windows artifact. No model weights, owner configuration, or saved game were used. B2 edited only probes and this report.

## Independent observations

- The managed review used a noncooperative provider, weighted real scheduler reservations and synthetic HTTP messages. It verified a full-weight reservation, duplicate-actor rejection, queue deadline without provider time or another dispatch, retention of the running task's reservation after cancellation, exactly one stale terminal result and correct recovery after that result is consumed. Cancelling a partially acquired weighted reservation refunded only its acquired permits. A repair requiring two synthetic POSTs counted as one retry and one accepted decision. Missing usage did not become zero. **16 independent controls passed** before the deliberate contradictory-usage assertion failed.
- **Finding B2-1 (measurement integrity):** When a successful synthetic model response reported completion=2 and reasoning=9, the provider advertised known totals of 2 and 9 respectively (visible unknown). That is not valid evidence for known reasoning usage. Reject or mark contradictory accounting unknown, across aggregate/evaluation/benchmark paths; the useful validated decision need not be discarded. The managed probe fails until this is corrected.
- **Finding B2-2 (acceptance integrity):** A synthetic direct receipt with an otherwise healthy 30-minute-shaped window and zero real native generation POSTs was given a sustained pass; contradictory aggregate reasoning was also accepted. These were synthetic design tests, not endurance or model runs. Fail closed for incompatible measurements, distinguishing legitimate applications of pre-window work from in-window native dispatch.
- **Cross-review B5:** Independently read and executed B5's complete raw lifecycle audit followed by its stability analysis. 12 controls passed; the same two negatives failed with zero requests in flight at both endpoints. Its third failing test showed a recognizable synthetic extra field in the shareable per-profile application summary. B2 confirms the finding: restrict public summaries to reviewed fields rather than passing through entire source rows. Owners A2/A5 notified; requires exact-source retest.
- Existing independent reruns: A2 43 in-process checks and 9 borrowed-loopback checks, separately; A5 19 compiled controls and 12 Python unit tests, separately, all passed. These suites overlap and were not added together. No implication of live model quality, Windows readiness, physical GPU execution, monetary cost or long-duration stability.

## Reproduce from an isolated checkout

    dotnet run -c Release --project tools/v004/review-b2/Review.csproj
    python -B tools/v004/review-b2/metrics.py
    dotnet run -c Release --project tools/v004/a2/A2Checks.csproj
    dotnet run -c Release --project tools/v004/a2/A2Checks.csproj -- --direct-loopback
    dotnet run -c Release --project tools/v004/a5
    python -B -m unittest discover -s tests/next/v004/a5 -p 'test_*.py'
    python -B tests/next/v004/review-b5/WindowReview.py

The initial B2 unmanaged-network-free probe returned nonzero at the single contradictory-usage assertion after 16 passes; the metrics script returned nonzero for both inconsistent windows. Retests after original-owner repairs are reported separately and must not retroactively label the initial source green.
