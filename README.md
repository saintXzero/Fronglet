<div align="center">

# Fronglet

**A small beginning. An unwritten story.**

A local artificial-life sandbox about small creatures, shared memories, and the beginnings of a settlement.

[Get started](#get-started) · [Explore](#a-world-with-a-memory) · [Player guide](docs/PLAY_GUIDE.md) · [Contribute](CONTRIBUTING.md)

**v0.03 prototype** &nbsp; / &nbsp; Windows &nbsp; / &nbsp; Godot .NET &nbsp; / &nbsp; Local models

</div>

![Fronglet v0.03 menu: a woodland island beside the world and model controls](reports/visuals/overhaul/v003-release-2026-11-30-1440x900/hub.png)

<p align="center"><sub>Actual v0.03 menu. Its island illustration is decorative artwork; see the live world below.</sub></p>

## A world with a memory

Begin with one egg. Care for it, watch it hatch, and explore a world where each Frong has its own experiences. Conversations, local perception, relationships, and possessions give their choices a history.

| Small lives | Shared places | Local minds |
| :--- | :--- | :--- |
| Care, hatching, and juvenile growth. Emotions derived from experiences and needs. | Expand a seeded island. Gather timber and construct finite town halls and homes. | Independent memories on shared model weights. Queued conversations and weighted inference permits. |

**Listen to their language.** Spoken words reuse saved sound seeds, giving the procedural meows a persistent vocabulary. Toggle translation to read the words behind the sounds.

**See what they believe.** A Frong can hear a report, see a body, or witness a death. Personal memories distinguish those sources; knowing something happened is different from knowing why.

**Keep a moment.** Each world has its own model settings, checkpoints, and three prior save backups. Restoring a checkpoint preserves the current point so you can return to it.

## Inside the prototype

![Actual live Fronglet world with small creatures, trees, water and open-roof buildings](reports/visuals/overhaul/after-1440x900/world-normal.png)

<p align="center"><sub>Live world rendering in a controlled mock-cognition fixture, separate from the illustrated menu.</sub></p>

| Settings | Finite construction |
| :---: | :---: |
| ![Current categorized settings](reports/visuals/overhaul/v003-release-2026-11-30-1440x900/settings-3.png) | ![Controlled town hall completion](reports/visuals/overhaul/p5-settlement-2026-11-30-1440x900/04-completed-hall-inspector.png) |
| Per-world profiles, editable prompts, and reusable model setups. | Timber delivery and timed construction; controlled completion fixture. |

## Get started

This is a **source prototype**, with the engine and model weights installed separately.

1. Install **Godot 4.7.2 .NET**, the **.NET 11 SDK/runtime**, **Bionic**, and your chosen local models on Windows x64.
2. Download the [v0.03 source](https://github.com/saintXzero/Fronglet/archive/refs/tags/v0.03.zip), or clone this repository and check out `v0.03`.
3. Extract the Godot .NET folder inside the project, keep Bionic's local API running, and open **Launch Fronglet.cmd**.
4. Choose **Model Setups** and **Capacity lab** to check your exact configuration. Then create a world.

The default endpoint is `http://127.0.0.1:1244/v1`. Models, prompts, Thinking preferences, and limits are configurable. Mock cognition is also an explicit new-world option.

<details>
<summary><strong>Engine installed elsewhere?</strong></summary>

Run the launcher with your actual Godot console executable:

```powershell
./tools/Run-Fronglet.ps1 -GodotPath 'C:\Tools\Godot\Godot_console.exe'
```

The save menu opens before a world or model context is initialized. Existing worlds retain their own profiles. See the [player guide](docs/PLAY_GUIDE.md) for controls, care, model configuration, saves, and rollback.

</details>

## Where development stands

| Available in v0.03 | Still being developed |
| :--- | :--- |
| Egg care, exploration, queued conversations, local memories, and procedural voices. | More reliable small-model dialogue and less repetition. |
| Personal possessions, work roles, finite harvesting, town halls, and houses. | Longer autonomous settlement progression and recovery. |
| Saved model setups, preflight checks, capacity laboratory, and owned-model cleanup. | Sustained capacity, Thinking support, and long-run memory validation. |
| Expandable worlds, checkpoints, and per-world settings. | Reproduction, advanced hierarchy, gates, speaking platforms, and autonomous combat. |

**Next: v0.04 — direct llama.cpp integration.** v0.03 continues to use Bionic. The migration is planned; no new stability or performance result is claimed.

<details>
<summary><strong>Validation and practical limits</strong></summary>

The v0.03 release checks passed **832 core checks**, **28 aggregate suites / 716 assertions**, native Godot integration, and compatibility checks on **84 copied world/backup databases**. Five real-model enter/leave cycles checked owned-instance cleanup.

These checks do not certify dialogue quality, a safe population on every PC, simultaneous GPU predictions, or long-term autonomous town completion. Use the capacity laboratory with your selected models; a Quick sample is not sustained-load evidence.

Read the [release report](reports/2026-11-30-v003-release.md), [known issues](docs/KNOWN_ISSUES.md), and [latest development evidence](reports/LATEST.md).

</details>

## Build it with us

Fronglet is developed in small, reviewable changes. Original artwork and procedural audio give it its own identity; gameplay remains an evolving prototype.

[Contribution guide](CONTRIBUTING.md) · [Architecture](docs/ARCHITECTURE.md) · [Backend plan](docs/LLAMA_CPP_BACKEND_PROPOSAL.md) · [Report an issue](https://github.com/saintXzero/Fronglet/issues)

Code rollback uses version tags and ordinary revert commits. In-game save rollback is separate. Contributor authorship is preserved in Git history.
