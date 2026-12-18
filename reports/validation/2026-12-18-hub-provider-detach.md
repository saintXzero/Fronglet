# A retired world's inference provider must not remain attached to the hub

**Backlog:** the [known issues](../../docs/KNOWN_ISSUES.md) distinguish short lifecycle tests from unresolved long-run capacity and memory behavior. This change addresses one observable lifetime, not that entire backlog item. Baseline: `b1f6d349cae9e1ed88b83504031682c4a5fc0f34`.

On the baseline, a successful Return to Worlds retired the scheduler and backend lease, saved and released the world, then showed the hub. But the long-lived app still referenced the old provider until another world replaced it. In a real provider this reference can retain profile bindings, counters and the per-world social-plan cache. The existing endurance gate did not read it. This is **one retained provider**, not evidence of accumulation on every cycle.

The fix clears the app's reference only after scheduler drain and backend release succeed; failed teardown retains the prior state for retry. The native tool takes the ordinary return path. Its v3 receipt reads the app field at the visible hub, not a test double's disposal callback. Every normal cycle and the cancellation cleanup control must attest it. Archived pre-v3 observations stay unknown. No forced GC, server shutdown, private world or model is involved.

| Check | Result |
|---|---|
| New guard + **unchanged** game, Linux Godot 4.7.2 .NET, actual headless native process | First five-second window moved. After the ordinary return, `hubProviderDetached: false`; game exit **1**, failed workload, no success footer. |
| Fixed game, same executable, 1 mock Ground + 1 mock Sun, seed 4317 | All three five-second windows moved, saved and returned to the hub with `hubProviderDetached: true`; game exit **0**. |
| Fixed game, deliberate cancellation in the first measurement | Original workload unsuccessful; ordinary return completed with `hubProviderDetached: true`; game exit **3** as required by the cancellation control. |
| Evidence audit | 37 Python tests passed, including missing/false/wrong-typed witnesses on the second normal cycle and cancellation, and no retroactive v2 credit. |

Re-run with a matching Godot .NET binary, .NET 11 and fresh private output directories:

```bash
dotnet build Fronglet.csproj
python3 -B -m unittest discover -s tests/next/endurance -v
python3 -B tools/next-acceptance/run.py native-mock "$OUT/three-cycles" --godot "$GODOT" --headless --cycles 3 --seconds 5 --background shared
python3 -B tools/next-acceptance/run.py native-cancel "$OUT/cancel" --godot "$GODOT" --headless --cycles 1 --seconds 5 --background shared
```

To reproduce the regression independently, make a **disposable copy** of this revision, omit only the new `_provider=null!;` assignment in `FrongletApp.ReturnToHub`, rebuild, and run `native-mock` into another empty directory. The old cleanup booleans alone must not pass.

**Limits:** headless Linux + synthetic cognition, no live inference, owner settings, private saves, physical GPU, Windows, or 30–120-minute soak. Nothing here establishes a leak-free process, freed external memory or server-side cancellation.
