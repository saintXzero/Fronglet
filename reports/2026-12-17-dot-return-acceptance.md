# Dot return — Windows/native/direct-model acceptance

December 17, 2026. **Integrated development candidate; v0.03.7 retained, v0.04 not released.** All eight contributor units and Dot integration retain their original commits. Normal play still uses Bionic and the original view. No owner settings, profiles, Thinking preferences or personal saves were changed.

The 245 incoming checksum rows, eight independent patch trees, nine combined patch trees and all 98 final incoming blobs verified exactly. Imported tip: `22396f40a3ee69230a2702088aab6cb6c4763429`. Sam's repair commit is `0c0df43`; integration is recorded in the [receipt](validation/2026-12-17-dot-return/acceptance-receipt.json). The final regression used the same executable source as integration; native raw receipts recorded the preceding HEAD plus that subsequently committed repair diff.

## Accepted in scope

- Explicit, pinned owned/borrowed llama.cpp adapter; no backend switch on the ordinary route. Installed the checksum-verified official [b13435 Windows Vulkan runtime](https://github.com/ggml-org/llama.cpp/releases/tag/b13435) once under the shared Tools folder, reusing existing GGUFs. No runtime or weights are committed. Direct setup remains an explicit trusted local sidecar; no ordinary player setup/migration screen is complete yet.
- Opt-in mixed-life HD2D actors, four room types with independent furniture, opaque roof/facing-wall cutaways, solid picking and persistent shadow geometry. Frongs remain eight-direction sprites, not 3D models. Active construction still selects the complete original-view fallback.
- Opt-in deterministic ground/shore variation and restrained contact/window lighting; existing gameplay geometry/navigation remain authoritative. Native mock images are actual engine captures, not natural-town or inference-quality evidence.
- Opt-in bounded visual-save checkpoints; core persistence/rollback checks pass. Native appearance parity across real pilot save/expansion remains a separate gate.
- Default-off grounded dialogue and voluntary carried-surplus candidates, with matched evaluators and staged acceptance tooling. Mechanical acceptance does not promote either policy.

Sam fixed Windows same-port restart detection without adopting an existing listener; pinned each sidecar's `ApiModelId` to the selected logical model so a changed world cannot silently relabel an old GGUF; repaired Windows fake-server cancellation/cleanup so it preserves the original error; hid automated native helper windows. Existing model/template/hash/ownership checks remain strict. Ground's embedded template differed from the runtime's effective template: the first probe correctly refused it, then a separately verified owned server supplied the effective pin. No validation was relaxed.

## Executed locally

| Check | Result |
|---|---|
| Final existing game suite | 1,100 core checks; build 0 warnings/errors; mock scene, lazy hub, dragging, audio, pause/settings/save/rollback/native close pass |
| Backend contract | 28 Windows checks, actual fake HTTP and child processes; cancellation quarantine, borrowed protection and same-port restart pass |
| Focused mechanics | 252 dialogue, 205 daily-life, 759 building geometry, 33 visual checkpoint, 724 lighting assertions pass |
| Python | 18 dialogue, 20 endurance, 4 lighting tests pass |
| Existing native six-arm proof | 225 runtime assertions, 38 PNGs at 960×640 / 1440×900 pass |
| Mixed-life native proof | Two real Forward+ captures, 40 staged actors, 30 assertions each pass |
| Four-room native proof | Day/night × two sizes, 44 assertions each, 20 PNGs pass |
| Lighting A/B | Four native frozen-input arms and independent audit pass |
| Actual direct backend | Exact Ground 0.5B Q8 and Sun 2B Q4_K_M loaded, 2048 context / four slots each; readiness and provider validation pass |
| Direct inference + rendering | Separate original Forward+ and HD2D runs: two cycles each, save → hub → reload; both selected profiles observed in flight in every cycle; two owned servers exit per cycle |

The actual HD2D/live run used a 960×640 window, 1440×960 canvas/internal viewport, one Ground and one Sun, five seconds warmup and 30 seconds measurement per cycle. It observed 10/8 then 12/11 measured HTTP attempts/completions, peak weighted permits 2, and 176,981,280 bytes (~168.8 MiB) peak Godot-tracked graphics allocation. Requests crossing the sample boundaries explain unequal counts; this is not a request-success ratio. Its p95 engine-loop samples were 6.4/6.5 ms, including scheduling; these are neither GPU times nor a matched FPS improvement. Device-wide GPU memory was unavailable in that runner. No 40-actor rendered inference capacity, sustained preset, leak absence or natural conversation claim follows. [Numeric direct-run evidence](measurements/2026-12-17-dot-return/direct-hd2d.json).

## Live behavior: not ready for promotion

Matched canonical/grounded dialogue used unchanged Ground 0.5B and Sun 2B, 2048 context, Thinking off, two repetitions, requested seed 41, four free-conversation turns. Backend seed determinism is unverified. All 46 paired fixtures completed. Canonical: 58 HTTP attempts, 57 delivered accepted replies, 18,593 input + 1,948 output tokens, no retries. Grounded: 61 attempts, 52 delivered accepted replies, 18,142 input + 2,497 output tokens, three retries; four invalid-speech attempts and one terminal invalid response. Other simulation rejections remain visible. Cost per accepted/delivered reply rose from 360.4 to 396.9 reported tokens. Reasoning was reported zero; cache usage was unavailable. Lower input alone is not efficiency acceptance.

Targeted review found some correct preference recovery, but both arms still use assistant/observer framing, irrelevant answers, invented experience and speaker confusion. Grounded examples include claiming a bridge-building memory that never happened and referring to itself as an AI. Free-group turns still invent past activities. The grounded arm stays evaluation-only. [Sanitized fixture responses and accounting](measurements/2026-12-17-dot-return/live-results.json); owner guidance/prompts are excluded.

Four daily-life trials shared exact frozen inputs within each control/candidate pair, seed 4317, 60 simulated seconds, ordinary and explicitly staged finite carried-surplus opportunities. Ordinary control/candidate both deposited two portions through existing provisioning. Carried-surplus candidate voluntarily selected and delivered one existing food item; control deposited none. All four conserved resources, had complete traces and verified cleanup; unexplained food delta zero. All had zero noncontributor meals. One ordinary-candidate request was canceled at shutdown, so its complete token total remains unknown rather than treating the reported subtotal as complete. This is feasible voluntary parcel execution, not natural shared-hall adoption or a sustained town. The extra action stays off in ordinary play.

## Visual review and next work

Standing/sleeping occupants, restored roofs, night rooms, crowded actors and restrained-lighting captures were inspected. Native proof controls and depth/geometry behavior pass; this is not final Vivi/owner artistic approval. See [current rooms](visuals/overhaul/dot-return-2026-12-17/rooms-day-1440x900.png), [occupied hall](visuals/overhaul/dot-return-2026-12-17/hall-close-1440x900.png), [crowded actors](visuals/overhaul/dot-return-2026-12-17/mixed-forty-960x640.png), and matched [lighting control](visuals/overhaul/dot-return-2026-12-17/light-control-1440x900.png) / [candidate](visuals/overhaul/dot-return-2026-12-17/light-next-1440x900.png). Native motion/performance beyond these controlled fixtures and full visual checkpoint appearance parity remain open. No default activation.

The owner now requests most implementation through **Dot with exactly six Astra 6.2 Max agents**. Sam retains review, integration, local acceptance and small repairs. Two independent six-agent packages are prepared: [gameplay/backend plus backlog work](agent-briefs/2026-12-17/dot-six-agent-followup.md) covers usable backend setup, dialogue, shared hall use, autonomous work, persistent practical plans and lifecycle acceptance; [the HD2D world package](agent-briefs/2026-12-17/dot-six-agent-hd2d-world.md) covers actual 3D Frong assets/integration, grass/ground cover, buildings, lighting and native visual persistence/budget. The owner explicitly expands the latter scope to real 3D actors and visible grass. Feature-agent path ownership is disjoint across both packages; shared project registration is isolated Dot integration glue. These are separate rounds, not a twelve-agent team. No nested teams or silent model replacement. No tag, release, upload or remote push in this acceptance step.

Launch controls: [candidate guide](../docs/NEXT_CANDIDATE_HANDOFF.md). Exact validation commands are in each tools README and the returned unit reports; raw owner exports, local launch specs, raw model prompts, test databases, binaries and weights remain private. All seven canonical config files match their pre-test hashes. The stable v0.03.7 tag and historical controls remain available.
