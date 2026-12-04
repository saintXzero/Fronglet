# Three research handovers

Prepared by Sam for the owner's manual relay on 2026-12-04. These are research assignments, not permission to implement the wider roadmap or publish changes. No external agent was contacted automatically.

| Recipient | Primary deliverable | Boundary |
|---|---|---|
| [Rese](rese-gameplay.md) | Causal town/life/social-power design, source audit and staged playable slices | Owns gameplay and simulation design, not rendering or asset tooling |
| [Vivi](vivi-hd2d.md) | Lightweight HD2D art direction, renderer comparison, shader/building specification | Owns appearance and readability; preserve simulation and asset-production feasibility |
| [Rese 2](rese-2-asset-pipeline.md) | Reproducible Codex/ChatGPT visual and 3D asset pipeline | Owns production tooling, validation and source assets; follows Vivi's requirements |

All three inspect the same public baseline: `feat/state-and-living-hall` at `26f81ddcbc9f809ef4172c730403d25d85885be4`. Public master is a different revision. The source archive/manifest in the downloadable pack is the fallback if repository access fails. Report what you could actually inspect; do not pretend you reviewed omitted files or ran unavailable tools.

The newer two-intervention Coda candidates have separate local review branches. Read the final [local acceptance report](../../2026-12-04-two-interventions-acceptance.md) before assuming they solve dialogue or cooperative provisioning. They are not a new release. Existing save/profile files and private owner prompts are excluded from the research pack.

The pack's `screenshots/hd2d-2026-12-03-*` folders contain previously captured actual Godot fixtures, their viewport/seed/camera manifests and original pixel dimensions. They show unchanged production rendering, not fresh HD2D work. `screenshots/planning-2026-12-04-*` records this acceptance pass. Both sets use staged/mock worlds; neither is evidence of autonomous real-model settlement progression. Source rendering has not been redesigned by these two cognition patches. Branding images in source are promotional illustrations and must remain identified as such.

Read your own brief first, then only the source and evidence needed for your questions. Cross-reference the other briefs at the interface boundaries instead of duplicating all three studies. Return concise findings with source citations, assumptions, alternatives, a recommended next experiment and exact acceptance criteria. No additional coding/research agents, remote writes, backend/model replacements, version bump or automatic implementation. The owner will relay your response to Sam.
