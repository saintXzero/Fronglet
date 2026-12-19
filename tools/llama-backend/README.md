# Fronglet v0.04 candidate: direct llama.cpp setup

Direct llama.cpp is the supported first-run route. Opening a world or named setup from someone else cannot supply executable trust. New real worlds without a binding stop at setup; the game does not discover a substitute, launch Bionic, or keep retrying. Mock worlds do not start a backend.

**Selection order.** Use at most one explicit Godot user argument after `--`: `--llama-cpp-spec=<absolute local sidecar>` for trusted direct bindings, or `--backend=bionic` for one run in compatibility mode. These overrides do not read or rewrite the machine choice. Invalid/duplicate/conflicting choices fail. Without an override, an active, reviewed machine recipe wins; the existing v1 `Active: null` record written by **Use Bionic** remains explicit Bionic. Without a recorded choice the player sees direct setup and may deliberately keep an older Bionic installation. A saved world endpoint on its own is not proof of selecting a backend. An unreadable record is not a choice: use **Archive unreadable file and set up direct** or explicitly **Use Bionic**; both recovery paths preserve the unreadable bytes locally. Restarting, closing the editor, and listing saves never migrate data or start a model. Isolated legacy developer fixtures deliberately ignore the player’s machine store.

**Where to start.** Settings › Models › Direct backend setup (or enter a real world to configure its exact saved profiles). Review and activate; close setup and choose **Retry startup** on the CRT. Select the backend and its **trusted local** setup independently. No downloads, model substitutions, startup-generation warmups, network model catalog, service installation, remote hosts, or automatic Bionic shutdown.

## Install / verify locally

Use an already installed genuine single-model llama-server from an owner-selected official [llama.cpp release](https://github.com/ggml-org/llama.cpp/releases); verify its distribution against the publisher's checksum/signature when available, keep all matching runtime libraries in place, record the release/build and pin the **extracted executable** digest. Hashing a file identifies its bytes; by itself that does not authenticate its publisher. The adapter does not download the binary or weights. Select a single local GGUF per exact logical API model. Split sets, routers, proxy/load-balancers, remote HTTP, multimodal adapters and arbitrary CLI flags are not supported. An unsupported build is a visible failure, never permission to substitute a model. Each model's own license must permit the intended use.

Copy setup.example.json to a **private** file outside the repository. Use absolute native paths. Each entry must pin both the world's Ground/Sun RegistryId and its exact selected ApiModelId; a different saved model fails before loading the pinned GGUF. The saved profiles remain authoritative; the saved profiles supply model aliases, per-slot context, native parallel count, client limits, prompts, sampling, response mode, Thinking and output allowances. Pins must be exactly 64 hex digits. Obtain verified SHA-256 values yourself, e.g.:

~~~powershell
(Get-FileHash -Algorithm SHA256 'C:\my-verified-build\llama-server.exe').Hash
(Get-FileHash -Algorithm SHA256 'C:\my-models\exact-model.gguf').Hash
~~~

For the **template bytes**, either hash the exact UTF-8 Jinja template known for that GGUF (do not add a BOM/newline), or inspect a *trusted instance you personally started with that build and model* before pinning. Never treat an unidentified service at a port as a source of trust:

~~~powershell
$p = Invoke-RestMethod 'http://127.0.0.1:13081/props'
if (-not $p.chat_template) { throw 'No reported native template' }
$utf8 = [System.Text.UTF8Encoding]::new($false)
$sha = [System.Security.Cryptography.SHA256]::Create()
try { ([BitConverter]::ToString($sha.ComputeHash($utf8.GetBytes([string]$p.chat_template)))).Replace('-','') } finally { $sha.Dispose() }
~~~

Owned mode requires an unused chosen loopback port per distinct weight and an installed executable of the expected platform name. When two profiles use identical GGUF bytes, use the same path, hash, port, model alias and same process/timeout settings. Distinct creature conversations still send independent message histories; each profile retains its own prompts, sampling and Thinking. Reject conflicting dimensions; never silently adjust saved concurrency. The candidate requires client concurrency at or below verified native parallel slots. Native context is specified per slot; the launch sets total context = per-slot context × slots, then refuses readiness if reported native values disagree. Memory and practical performance still need real acceptance.

Borrowed mode is deliberately narrower: an explicitly trusted, already running single-model loopback server without a custom credential, same machine **and accessible absolute model path**, saved alias, exact reported slots/context and template. Use Mode=borrowed; ServerPath/ServerSha256 are unused. The caller hashes the local GGUF and cross-checks the service path. This is not cryptographic proof of an existing daemon's mapped bytes: if its provenance or time of loading is uncertain, use an unused port and an owned launch. Never adopt an existing process by calling it owned. Borrowed services are never shut down or reconfigured; any remaining remote work is unknown following HTTP cancellation. After uncertainty, explicitly drain/inspect on the server before starting another borrowed session.

In an exported installation, shipped default configuration is read from the companion **config/** next to the executable, independent of the working directory. Edited new-world defaults live under `user://model-defaults`. Neither edits nor startup copy the install's private overrides. In a source checkout, the developer configuration location is unchanged. Existing worlds always load their saved profiles.

## Checks / native follow-up

~~~powershell
dotnet run -c Release --project tools/llama-backend/BackendChecks.csproj -- self-test
dotnet run -c Release --project tools/llama-backend/BackendChecks.csproj -- probe C:\private\profiles-array.json C:\private\direct-specs.json
~~~

The second command is an explicit real **readiness + release** probe, not a generation, quality or sustained capacity benchmark. profiles-array.json contains the exact two ModelProfile objects, not a wrapper or a save file. Never publish private config or prompts. Once readiness succeeds, use the integrated game selection with the same private setup. First validate one actual visible response per species via existing provider logic; then simulate a model timeout and close the world; verify an owned daemon exited and an existing borrowed daemon still responds. Compare output modes/Thinking and reported usage in separate matched trials. Keep the two-server Windows/GPU speed, semantic quality and long mixed-population gates pending until actually run.

## Host contract and technical limits

- Call LlamaCppFleet.OpenAsync(worldProfiles, trustedSpecs, token), construct LocalInferenceProvider(fleet.RuntimeProfiles, fleet.Client), use its existing validation/decision pipeline, await fleet.ReleaseAsync after scheduler drain, then DisposeAsync. Release is idempotent and reports each owned/borrowed outcome. Do not mix Bionic setup, managed inventory or release with direct sessions. Never serialize RuntimeProfiles into the world; no source profile is mutated. Re-selecting Bionic uses the original stored profiles untouched.
- A per-child ephemeral API key and random native model alias are scoped to the process. Aliases are translated only after upstream identity validation; readiness requires a single exact native alias, GGUF path, native slots, per-slot context and template digest. Discovery in the fleet client returns **verified logical** identity, not a false claim of an arbitrary loaded alias.
- Non-streaming /v1/chat/completions and /v1/completions are the only generation routes; incoming messages, schema mode, lower cap, owner guidance and template kwargs pass through intact. The generated envelope must have the verified model identity. Only its alias is restored. cache_prompt=false per request; no append-to-conversation, saved slot or KV file API. Serialized prompt/output content and weights are not logged. The supplied profile controls response parsing as before; no extra inference policy or judge.
- A known rejection in native template caps for a requested reasoning effort fails before generation; absent capability/usage data is unknown. A forwarded preference is not proof the GGUF obeys it. The game still constrains the combined generation budget; it does not promise a separate hard thinking allotment, reasoning trace, GPU concurrency or semantic result. Local provider retains reported input/output counts, unknown missing reasoning/visible totals, and exact model-match parsing.
- Receipts distinguish ready metadata, active client requests (including queued/discovery), actual dispatches, queue refusals and ambiguous post-dispatch cancellations/disconnects. The own startup deadline begins after explicit file checking; admission wait and generation each have upper bounds, and caller cancellation applies throughout. Existing provider already reserves per-instance admission **before** its HTTP deadline; direct test callers also have a bounded guard. A client timeout is not remote drain. Any uncertain dispatched generation quarantines that binding until explicit release/restart. Release stops admission, cancels and drains local request tasks, and terminates/waits solely for the exact Process handle it started; no name/PID/port scans or persistent kill rights. A borrowed server's remote quiescence is never claimed. Crash-orphan ports remain occupied and untouched until the owner resolves them.
- No agents, model router, in-game tools or shell execution by Frongs. The adapter uses explicit process arguments (no shell), strips ambient LLAMA_* overrides, binds loopback and requests offline mode. It intentionally does not expose server slot dumps or raw server errors in player-facing logs; safe context/KV classifications survive. It doesn't measure native VRAM or per-process throughput.

## In-game machine-local setup

Open **Direct backend setup** from the hub’s model settings or from a stopped direct startup. Both explicit CLI overrides take precedence and the editor cannot change them. Work on a disposable world with exactly the intended saved Ground/Sun identities.

1. For each profile choose **Owned** (installed llama-server and a single local GGUF) or **Borrowed** (already-running, trusted, loopback-only server; its alias must be the saved model ID). Browse for the file(s), enter SHA-256 values compared against the trusted installation/publisher, choose separate loopback ports for distinct weights, and set desired per-slot context and server slots. No downloads or executable arguments are accepted here. Slot count must cover saved client concurrency. The saved profiles, generation budgets, prompts, sample settings and Thinking are never rewritten.
2. Enter the independently trusted SHA-256 of the **effective** template. For an owned binding only, leave this field blank to measure the selected binary's effective UTF-8 template during a fresh owned-child probe. This is intentionally not an automatic hash of the GGUF metadata: different runtimes may transform that template. Borrowed processes cannot establish this pin themselves.
3. Press **Prepare and inspect**. The app acquires the backend workload lease, hashes the local files, opens only the selected binding(s), verifies identity, slot/context and template/capability data, then releases the exact owned children. A probe cannot dispatch generation. Any changed existing pin is rejected. Compare the displayed digests; only a separate check and **Activate direct** save the named recipe. Editing the form invalidates the review. Replacing a reviewed pin requires deliberate remeasurement and activation; a second editor changing a selection invalidates stale approval.
4. The next matching real world uses the named machine-only mapping. Reopening a saved world whose selected ID, original context, requested slots or Thinking changed fails closed until an explicit rebind or switch. Direct-only context/slot values affect runtime profile clones. A prompt or unrelated GUI preference is never copied into this store. **Use Bionic** deactivates direct on this computer and keeps prior recipes; an explicitly reset malformed document is preserved for diagnosis.
5. For a real Windows check, use a verified installed b13435 executable and the original selected GGUFs. Run the existing **probe** CLI with private inputs as a separate path check. In normal game **without** `--llama-cpp-spec`, enter the disposable world after GUI approval; confirm both model rows reach actual readiness and produce replies. Save, return to hub, and load again twice on the same ports. Confirm owned exit per unique binding, unchanged settings/saves and that a borrowed daemon remains available. Change one digest, cancel preparation between profiles, change a selected model ID, and exercise **Use Bionic**. Expect errors or explicit reselection, never silent model replacement or fallback. Do not copy private spec files, model paths, raw prompts or world SQLite files into reports.

Standalone synthetic/actual-process contracts (no model or GPU):
```powershell
dotnet build tools/llama-backend/BackendChecks.csproj -c Release
dotnet tools/llama-backend/bin/Release/net11.0/BackendChecks.dll self-test
dotnet build Fronglet.csproj
& $Godot --headless --path . --editor --import
& $Godot --headless --path . --audio-driver Dummy res://tools/llama-backend/DirectSetupProof.tscn -- --synthetic-direct-setup-ui-proof
```
The latter drives the real Godot editor controls using synthetic files and the freshly built test apphost, not a framebuffer/readability or real-model test. Run with no active Fronglet/backend lab. Public receipts distinguish ownership/pacing from inference; do not infer performance from these checks.

The full game first-run check uses temporary worlds and a temporary machine store (no Bionic needed):
```powershell
& $Godot --headless --path . --editor --import
& $Godot --headless --path . --audio-driver Dummy -- --direct-setup-ui-smoke
```
Expect both `FRONGLET_DIRECT_SETUP_UI_OK` and `FRONGLET_V004_FIRST_RUN_OK`. This opens the real hub and creates a disposable real-mode world without installing/running a model: setup must open with no provider or lease. The fixture explicitly selects Bionic and verifies that changing the selection does **not** retry startup or edit profiles. It is not inference or distributed-package acceptance.
For a renderer-backed first-run screenshot of that **synthetic fixture only**, omit `--headless` and add `--v004-setup-capture` alongside `--direct-setup-ui-smoke`. The PNG is the actual game viewport (letterboxing may make it shorter than the client) in its new isolated fixture directory, not the desktop.
