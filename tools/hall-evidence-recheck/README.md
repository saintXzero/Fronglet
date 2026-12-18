# A new sighting after an empty hall trip

Backlog: voluntary shared-hall use in [the roadmap](../../docs/ROADMAP.md). The existing witness candidate already lets a hungry actor consider an out-of-sight hall it knows. This patch addresses a **different, reproduced** case: a recipient checks an empty hall, watches a peer physically deliver food moments later, then looks away. On the baseline (b1f6d349), the old 25-second cooldown still hid the conditional check even though the actor had newer evidence. This does **not** establish why the earlier, uncontrolled seed-4317 run had no noncontributor adoption.

## Change and scope

The separate session flag `--hall-evidence-recheck` makes **one recent, first-hand peer deposit** newer than the recipient's last hall check sufficient to reopen the normal conditional choice during its cooldown. It uses the existing bounded per-actor location and sighting record; the actor must have seen both ends of a real transfer. A same-time event, the actor's own donation, proximity or hearing alone cannot reopen it. The label explicitly says that present food is unknown. Refusal remains available. Accepting/releasing the trip spends that opportunity; there is no reservation, new planner, stock broadcast, forced departure or automatic meal. Normal range, navigation, hunger, commitments and physical arrival rules are unchanged. Existing saves, snapshot schema, default world preferences, and the original witness experiment are unchanged.

Run the game with e.g. `godot --path . -- --daily-life-next --hall-meal-witness --hall-evidence-recheck` to exercise this alongside voluntary parcel delivery. For a paired check, keep the same options and omit only `--hall-evidence-recheck` from the control. Flags follow the engine's `--` separator. No flag is needed to finish an already selected trip loaded from a save.

## Reproduce from the repository root

Use .NET 11, a working native SQLite library and the repository's Godot .NET version for the optional game smoke. The standalone executables use the **real simulation**, with staged positions and scripted choices; they do not call a live provider.

```sh
dotnet run --project tools/hall-evidence-recheck/HallEvidenceRecheck.csproj
dotnet run --project tools/hall-acceptance/HallAcceptance.csproj -- self-test
dotnet run --project tools/hall-acceptance/HallAcceptance.csproj -- witness-wiring-test
dotnet build Fronglet.csproj
godot --headless --path . -- --smoke-test --hall-evidence-recheck
```

The focused test exercises the old and new arms side by side:

| Case | Expected result |
|---|---|
| Baseline witness, newer seen transfer during cooldown | No conditional check |
| Candidate, same recipient/evidence | One conditional check; `wait` spends nothing |
| Unseen rival removes the portion | Exactly the same check; arrival can legitimately find nothing |
| Selected trip abandoned without visiting | Old sighting cannot be used for a second trip |
| Own deposit; same-tick deposit; audible but unseen; not hungry; asleep; out of range | No early admission |
| Distinct parcel donor and consumer | Donor collects two, keeps one, deposits one; recipient physically arrives and consumes one; finite supply balances |
| SQLite reload, rollback, roll-forward | Active trip finishes once; rollback before delivery removes witness evidence and restores donor inventory; roll-forward restores the actual eater's hunger and depleted store, without replaying transactions |

**Do not count fixture selection as model adoption.** To assess value to actual gameplay, compare ordinary paired model runs and report how many noncontributors had *newer, personally witnessed* deposits inside the cooldown, how many were offered the optional check, accepted/refused it, arrived and consumed. If no such event occurs, that trial did not expose this mechanism. Separate distinct beneficiaries, empty arrivals, contributions and gross stock counts. Do not lift the cooldown for actors who never saw the deposit or infer that this solves general social adoption.

### Verification receipt

On Linux with .NET 11.0.101 and Godot 4.7.2 .NET, the before-fix probe reproduced the suppression in 8 assertions without application edits. The paired focused fixture passed 61 checks, the existing hall acceptance suite passed 237, and its original witness/wiring regression passed 40. The full core suite passed 1,100 checks. The application built with no warnings or errors; headless Godot opened a fixture world with the new flag and returned `FRONGLET_SMOKE_OK mode=mock cleanup=released`. No Windows, GPU, art or live-model acceptance is claimed.
