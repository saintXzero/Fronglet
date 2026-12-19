# v0.04 Windows build: inspect, play and reproduce

The [published Windows x64 ZIP](https://github.com/saintXzero/Fronglet/releases/download/v0.04/Fronglet-v0.04-Windows-x64.zip) passed [local Windows acceptance](../reports/2026-12-19-v004-release-acceptance.md). It was not certified in a fresh Windows VM or on physical speakers. Its exact build-source revision is `22423ed3fffeb951c29544312ec68c99d7a27d15`; the release branch adds integration and acceptance documentation without altering its runtime inputs. The sealed ZIP SHA256 is `2a224d8a69a577095d4ba9e202e8e45308b2cb6a9c222c74793697f40f49c81e`.

The exported entry is **Fronglet.exe**, beside Fronglet.pck, its complete data folder, licenses and six public config files. Unzip the entire directory. This is separate from the existing developer `Launch Fronglet.cmd`: players do not need that launcher, the editor, Python or the development SDK. The supplied tool insists on the bundled 11.0.1 win-x64 runtime; no framework-dependent build is accepted. A native fresh-Windows smoke and real-model acceptance are additional gates. Do not equate creating a PE/PCK with launching it on Windows.

### Prepare an offline builder once

Use an isolated working area and a reviewed, committed source revision. The packer reads committed Git blobs, **not your working overrides**, and stages only product input. A user-initiated download is separate from the offline build:

1. Obtain the complete **Godot 4.7.2-stable .NET** editor for the builder's host and **Godot_v4.7.2-stable_mono_export_templates.tpz** from the [official release](https://github.com/godotengine/godot-builds/releases/tag/4.7.2-stable). Compare your editor archive against the official SHA256. Use the complete editor extraction, not its executable alone; the tool checks its local Godot packages and version. The TPZ must hash to `92f8681e349ef1f90891b792da95e3b2b0bd1ed610b78018c58feb2d87e15a9d` (SHA256). No global template installation needed. ARM/non-.NET templates are not interchangeable. Build artifacts are not code signed.
2. Select the official [.NET SDK 11.0.101](https://dotnet.microsoft.com/download/dotnet/11.0), verify against [Microsoft release metadata](https://builds.dotnet.microsoft.com/dotnet/release-metadata/11.0/releases.json), and put that SDK's `dotnet` on PATH. The matching runtime is 11.0.1. Install Git and Python 3.10+ for the **builder** only. The Godot SDK packages ship inside the .NET editor.
3. Put the **unmodified** 11.0.1 win-x64 packages in a local feed folder using these canonical lower-case filenames. NuGet distribution links:
   * [microsoft.netcore.app.runtime.win-x64.11.0.1.nupkg](https://api.nuget.org/v3-flatcontainer/microsoft.netcore.app.runtime.win-x64/11.0.1/microsoft.netcore.app.runtime.win-x64.11.0.1.nupkg)
   * [microsoft.netcore.app.host.win-x64.11.0.1.nupkg](https://api.nuget.org/v3-flatcontainer/microsoft.netcore.app.host.win-x64/11.0.1/microsoft.netcore.app.host.win-x64.11.0.1.nupkg)
   * [microsoft.aspnetcore.app.runtime.win-x64.11.0.1.nupkg](https://api.nuget.org/v3-flatcontainer/microsoft.aspnetcore.app.runtime.win-x64/11.0.1/microsoft.aspnetcore.app.runtime.win-x64.11.0.1.nupkg)

   `package.py` checks all three prescribed hashes before any restore. Tools are external inputs, not redistributed in Git or the playable ZIP. The staging tree gets a clean NuGet cache and two isolated local feeds. No server, model, updater, paid API, Bionic, owner's auth, model config, world DB or work directory is packaged. Build and runtime requirements are intentionally different.

### Build and collect the exact artifact

Run from the intended reviewed candidate, only after it carries version 0.04. Each destination must be new.

```powershell
$godot = 'C:\Tools\Godot 4.7.2 .NET\Godot_v4.7.2-stable_mono_win64_console.exe'
$tpz = 'C:\Build inputs\Godot_v4.7.2-stable_mono_export_templates.tpz'
$feed = 'C:\Build inputs\nuget'
$out = 'C:\Fronglet test\Fronglet v0.04'
python tools/package-windows/package.py build --godot "$godot" --templates "$tpz" --feed "$feed" --out "$out"
python tools/package-windows/package.py verify --package "$out" --expect-commit (git rev-parse HEAD) --expect-tree (git rev-parse 'HEAD^{tree}')
python tools/package-windows/package.py zip --package "$out" --out "$out.zip"
Get-FileHash -Algorithm SHA256 -LiteralPath "$out.zip"
```

Source version remains unchanged by the builder. Optional `build --probe` tests the export without making a distributable game or requiring a version bump; it discards generated binaries and retains a diagnostic identity manifest only. `PACKAGE.json` records commit/tree, actual managed DLL, native executable, PCK, runtime, local editor digest and payload hashes. `zip` uses fixed timestamps and sorted paths; the hash identifies **that actual artifact**. Repeating ZIP assembly over identical bytes is deterministic, not a guarantee that a fresh Godot export is bit-identical. Verify the archive's externally supplied hash as well as the internal checksums; neither is a signature. A game built from an unverified editor is not authenticated by its reported version.

### Native checks and player entry

First test a fresh extraction on supported x64 Windows with no Fronglet checkout, Godot editor, .NET development SDK, or Bionic installed. The application uses Windows' `winsqlite3.dll`; do not fetch arbitrary DLLs. A supported OS must provide it. Launch by double-clicking **Fronglet.exe**. New installs should guide the player into direct llama.cpp setup. Direct real inference separately requires a complete trusted matching [llama.cpp installation](https://github.com/ggml-org/llama.cpp/releases/tag/b13435), its libraries, checked individual GGUFs and effective template pins. Do not copy a lone llama-server.exe. Choosing a game setting must not install a runtime or weights. Ground and Sun identities and explicit legacy Bionic selections must be preserved.

For staging/tests, keep a separate **disposable Windows account or VM** with no personal models/saves and no credentials. From the review kit, with only Python available as a test-driver tool, run:
```powershell
python tools/package-windows/package.py smoke --package "$out" --out 'C:\Fronglet test\Windows smoke'
```
The test copies the verified package to a fresh path with spaces and non-ASCII, selects a unique native Godot user directory, verifies independent exported-resource/SQLite/77-icon/PCM probes using the copied settings (not a scene command-line argument), restores the normal Main for the remaining launches, opens a lazy offline hub, and drives the real mock GUI route at 960×640 and 1440×900. Each size must produce its own exact ordered 14-stage receipt and distinct native viewport PNGs. Compact 960×640 has a 960×600 viewport; this is not a full client/window capture. The synthetic user directory may remain in the disposable account. The shareable smoke receipt preserves bounded route logs and any validated synthetic captures on failure, without local paths. Test images are synthetic fixture outputs only. Interactive audio on speakers, missing/complete model setup, exact accepted Ground + Sun replies, repeated save/hub/reload, optional HD2D and a 30-minute real-model soak need separate observed evidence on the intended machine. Unrun gates stay NOT RUN, not implied by the package smoke.

For the distinct **source-based** autosave/close and native mock checks, use [the guarded copied-save procedure](V004_COMPATIBILITY.md#run-the-actual-copied-save-fixture). It does not require the disposable-account switch for the native source lane and cannot certify the export. Keep the disposable account for export/real-mode validation.

This builder does not publish or move tags. Keep model weights, machine bindings and personal worlds out of packages; install another version beside an existing one. Sam’s release decision and publication are recorded separately from these builder instructions.
