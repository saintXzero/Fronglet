<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/branding/fronglet-logo.png">
  <source media="(prefers-color-scheme: light)" srcset="assets/branding/fronglet-logo-dark.png">
  <img src="assets/branding/fronglet-logo-dark.png" alt="Fronglet" width="440">
</picture>

**A small beginning. An unwritten story.**

A local artificial-life sandbox about small creatures, shared memories, and the beginnings of a settlement.

[Get started](#get-started) · [Explore](#a-world-with-a-memory) · [Player guide](docs/PLAY_GUIDE.md) · [Contribute](CONTRIBUTING.md)

**[v0.04 · Windows prototype release](https://github.com/saintXzero/Fronglet/releases/tag/v0.04)** &nbsp; / &nbsp; Windows &nbsp; / &nbsp; Godot .NET &nbsp; / &nbsp; Local models

</div>

![Fronglet promotional illustration: a woodland island, an egg, and Ground and Sun companions](assets/branding/fronglet-banner.png)

<p align="center"><sub>Promotional illustration by Vivi. Actual live-world screenshots appear below.</sub></p>

## A world with a memory

Begin with one egg. Care for it, watch it hatch, and explore a world where each Frong has its own experiences. Conversations, local perception, relationships, and possessions give their choices a history.

| Small lives | Shared places | Local minds |
| :--- | :--- | :--- |
| Care, hatching, and juvenile growth. Emotions derived from experiences and needs. | Expand a seeded island. Gather timber and construct finite town halls and homes. | Independent memories on shared model weights. Queued conversations and weighted inference permits. |

**Listen to their language.** Spoken words reuse saved sound seeds, giving the procedural meows a persistent vocabulary. Toggle translation to read the words behind the sounds.

**See what they believe.** A Frong can hear a report, see a body, or witness a death. Personal memories distinguish those sources; knowing something happened is different from knowing why.

**Keep a moment.** Each world has its own model settings, checkpoints, and three prior save backups. Restoring a checkpoint preserves the current point so you can return to it.

Dialogue context now uses fewer tokens in matched local tests, with bounded copying checks and optional speech variety. Small-model conversations still need work; see the [measured results and limits](reports/2026-12-03-v0035-dialogue-efficiency.md).

## Inside the prototype

![Native Fronglet pixel menu with a cottage island and two scripted Frongs](reports/visuals/overhaul/2026-12-19-combined/menu-1440.png)

<p align="center"><sub>Actual Windows menu render: native island, cottage and two Frongs with authored dialogue and procedural meows. No LLM or generated background picture.</sub></p>

![Actual live Fronglet world with small creatures, trees, water and open-roof buildings](reports/visuals/overhaul/vivi-after-2026-12-01-1440x900/terrain-and-island.png)

<p align="center"><sub>Live world rendering in a controlled mock-cognition fixture, separate from the illustrated menu.</sub></p>

| Settings | Finite construction |
| :---: | :---: |
| ![Current categorized settings](reports/visuals/overhaul/vivi-after-2026-12-01-1440x900/settings-3.png) | ![Controlled town hall completion](reports/visuals/overhaul/vivi-after-2026-12-01-1440x900/full-town-hall.png) |
| Per-world profiles, editable prompts, and reusable model setups. | Timber delivery and timed construction; controlled completion fixture. |

## Get started

Download **[Fronglet v0.04 for Windows x64](https://github.com/saintXzero/Fronglet/releases/download/v0.04/Fronglet-v0.04-Windows-x64.zip)**, extract the complete ZIP and open **Fronglet.exe**. The game runtime is included; Godot and the development SDK are unnecessary for this download. Model weights and llama.cpp are separate local inputs. See [the v0.04 startup guide](docs/RELEASE_V004.md). **Direct llama.cpp is the first-run route for real cognition; Bionic is an explicit legacy option.** The source and a tested Windows export are different artifacts.

1. For a source run, use this checkout, Godot **4.7.2 .NET** and the **.NET 11 SDK**. Register the Godot console executable with `tools/Setup-Godot.ps1 -GodotPath <console-exe>`, then open **Launch Fronglet.cmd**. For an exported build, follow its own [manifest and prerequisites](docs/WINDOWS_DISTRIBUTION.md).
2. In **Settings → Models → Direct backend setup**, map both saved model IDs to trusted files/services on this PC. Select the compatible llama-server distribution and exact GGUFs for owned bindings; for a borrowed service, verify the existing loopback binding. **Prepare and inspect** before activating. Entering a mock world is always explicit; it does not test the real backend.
3. Create a disposable world or continue a **copy** to validate an upgrade. Saved model settings, Thinking, prompts and terrain belong to that world. A machine selection does not replace them. Use [the compatibility checks](docs/V004_COMPATIBILITY.md) before opening irreplaceable worlds.

Use New World → **Conversation** for a text-only audible preview and personal summaries. Separate Ground/Sun defaults, saved food promises and Sound 1.0 / 2.0 are included; see the [creation and planning guide](docs/CREATION_PREVIEW_AND_PLANS.md).

Open **Conversation Lab.cmd** for real-model pair and group trials, or read the [conversation lab guide](docs/CONVERSATION_LAB.md). Friend visits and developer **Walk over & talk** are included. Tiny-model dialogue quality remains experimental.

Bionic's legacy sample endpoint is `http://127.0.0.1:1244/v1`. Direct mode does not require that endpoint or Bionic.

<details>
<summary><strong>Engine installed elsewhere?</strong></summary>

Run the launcher with your actual Godot console executable:

```powershell
./tools/Run-Fronglet.ps1 -GodotPath 'C:\Tools\Godot\Godot_console.exe'
```

The save menu opens before a world or model context is initialized. Existing worlds retain their own profiles. See the [player guide](docs/PLAY_GUIDE.md) for controls, care, model configuration, saves, and rollback.

</details>

## Experimental HD2D world preview

Open **Launch HD2D Preview.cmd** for the first live 3D woodland view with generated props, shadows and the original Frong sprites. Use a world with **one or two adult Ground/Sun Frongs** and no buildings, eggs or corpses. Press **F8** to switch views. Unsupported content automatically returns to the complete original view and displays the reason. Normal launch retains the original renderer.

The optional next mesh preview is now integrated: add `--hd2d-world-next` alongside `--hd2d-world-preview` under Forward+ for genuine 3D Frongs, batched grass, worked rooms and window lighting. F8 returns to the original view. Pilot visual registration is explicitly gated by `--next-visual-saves`; do not migrate or downgrade personal worlds in place. [Windows/native evidence and limitations](reports/2026-12-18-hd2d-world-acceptance.md) cover staged populations1/6/40 and save/rollback parity; sustained real-model capacity and final art approval remain open. The ordinary launcher retains the original renderer; backend selection is independent. The dialogue task-card and remembered-hall policies are evaluation-only; live results do not justify enabling them by default. See the [v0.03.7 acceptance report](reports/2026-12-17-v0037-acceptance.md).

Optional landscape work is integrated behind `--landscape-next`: seeded flora/grass, connected new-world water, wind/waves and clock-driven sunlight. Use disposable new worlds; terrain-v3 saves need this newer source. [Combined Windows acceptance and limits](reports/2026-12-19-combined-acceptance.md). Existing world geography and the default renderer remain unchanged.

## Where development stands

| Available in v0.04 | Still being developed |
| :--- | :--- |
| Egg care, exploration, queued conversations, local memories, and procedural voices. | More reliable small-model dialogue and less repetition. |
| Personal possessions, work roles, finite harvesting, town halls, and houses. | Longer autonomous settlement progression and recovery. |
| Saved model setups, preflight checks, Benchmark, and owned-model cleanup. | Sustained capacity, Thinking support, and long-run memory validation. |
| Expandable worlds, checkpoints, and per-world settings. | Reproduction, advanced hierarchy, gates, speaking platforms, and autonomous combat. |

**New in v0.04:** direct llama.cpp setup, model lifecycle and inference stability, and a Windows build with its runtime included. [Windows acceptance](reports/2026-12-19-v004-release-acceptance.md) includes two-model lifecycle, export and copied-save checks. The recorded 30-minute decision workload is specific to the tested two-model setup; it does not establish a safe population for every PC.

<details>
<summary><strong>Validation and practical limits</strong></summary>

The v0.04 candidate passed **1,195 core checks** and native input, UI, audio, saves, rollback and close tests. The repaired Windows driver passes resources, offline hub and both 14-stage UI routes. A separate exported-game real-model check confirms accepted decisions and owned-process cleanup. [Exact results and provenance](reports/2026-12-19-v004-release-acceptance.md). Counts from overlapping suites are not added.

Tiny models can still fail readiness when they echo prompt scaffolding; invalid speech is rejected. These checks do not certify dialogue quality, a safe population on every PC, simultaneous GPU predictions, or long-term autonomous town completion. Use Benchmark with your selected models; a Quick sample is not sustained-load evidence.

Read the [release report](reports/2026-12-19-v004-release-acceptance.md), [known issues](docs/KNOWN_ISSUES.md), and [latest development evidence](reports/LATEST.md).

</details>

## Build it with us

Fronglet is developed in small, reviewable changes. Original artwork and procedural audio give it its own identity; gameplay remains an evolving prototype.

[Contribution guide](CONTRIBUTING.md) · [Architecture](docs/ARCHITECTURE.md) · [Backend setup](tools/llama-backend/README.md) · [Report an issue](https://github.com/saintXzero/Fronglet/issues)

Code rollback uses version tags and ordinary revert commits. In-game save rollback is separate. Contributor authorship is preserved in Git history.
