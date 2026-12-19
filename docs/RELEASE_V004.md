# Fronglet v0.04 release candidate — PARTIAL, Sam acceptance pending

**Audience:** players trying the candidate and Sam validating it. This is not a public release or a hardware recommendation. The published v0.03.7 build and its tag are unchanged.

## First launch or upgrade

1. Use the candidate's source launcher with matching **Godot 4.7.2 .NET and the .NET 11 SDK**, or use an **actual, separately validated Windows export** whose manifest identifies the executable and prerequisites. A source folder with a launcher is not an export. Model weights are not included.
2. Open **Settings → Models → Direct backend setup** to configure real cognition. With no previously recorded selection, direct setup is the starting point. Merely opening the main menu or listing a save must not contact either model host. You can play an explicitly **mock** world instead; this does not demonstrate inference.
3. For each of Ground and Sun, keep the exact saved model ID. Select trusted local GGUFs and an installed compatible llama-server distribution for **owned** mode, or configure the exact existing trusted loopback service for **borrowed** mode. Do not copy just the executable from its distribution or assume another build or template is equivalent. See [runtime setup and pin review](../tools/llama-backend/README.md).
4. **Prepare and inspect**, compare the presented identities with the expected files/template, then **Activate direct**. An executable path, trust pin or operational session alias belongs only to that machine. Editing a binding requires review again. A successful inspect verifies identity/readiness contracts, not actual inference quality or capacity.
5. For an older installation that explicitly selected Bionic, keep it or deliberately switch using the same review process. An upgrade without an explicit selection must choose; Fronglet must not infer the host from world-local IDs, rewrite them or silently fall back. **Use Bionic** opts into compatibility. Its endpoint, commonly local port 1244, is *not* a prerequisite for direct mode. For one launch, use either a reviewed `--llama-cpp-spec=<absolute local sidecar>` or explicit `--backend=bionic`, not both. A launch override does not persist.
6. Enter a disposable copy with both represented profiles. Check for an accepted response from each before drawing any inference conclusion. Return to the hub and reload. Owned servers are released by retained handles; borrowed services remain yours. If cleanup is unresolved, stop and retry the reported cleanup rather than terminating processes by name. Do not enable Thinking merely to satisfy a benchmark; preserve the saved choice.

## Validation order

1. Replay the return on its supplied source and check its README, tree and gate receipts. The baseline's Windows/model results are historical; they do not pass a candidate gate.
2. Run [copied-save compatibility checks](V004_COMPATIBILITY.md), source regression, direct binding/scheduler tests and explicit negative controls. Check the original renderer and an optional HD2D regression separately. CLI test workloads use fresh fixture roots, not personal saves.
3. Use the [Windows packaging procedure](WINDOWS_DISTRIBUTION.md) on the candidate. Verify a fresh extraction with **no source tree, Godot editor, SDK or Bionic installed for direct mode**. Check runtime prerequisites, both window sizes, resources, sound, SQLite, Unicode paths, and an offline restart.
4. Only on the **exact** selected hardware/models: run five two-profile enter/save/hub/reload/exit cycles and a **30-minute or longer post-warmup** real workload. Inspect per-profile accepted replies, owned exit/borrowed survival, queue, retry, memory and frame-time trends. An HTTP health check, process listing, brief mock run or device-wide memory number does not replace these observations.
5. Read the combined return’s `release/READINESS.json` for current gate statuses, exact identities, evidence and blockers. A missing Windows/export, inference or soak observation is **NOT RUN**, not passed by the source build. No publication, version tag change, or release approval follows from this handoff.

Keep working saves, private model recipes, binaries and weights out of the proof archive. Neither candidate version text nor the existence of a ZIP establishes that a Windows release has passed.
