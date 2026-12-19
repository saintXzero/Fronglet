# B4 packaging retest — A4's first review repair

**Integration source:** cffd329262c9e3e2d14a311448b2684eb5bf69a7, tree 39100e8b22ea80c8519cb5a6f0dae9026031ded0. The installed `package.py` and `runtime-lock.json` match A4's authored 98a938935957c7f2a89050c7cd5df41b4e8ae4ad, byte for byte. Offline Linux, no Windows execution.

- **10/10 independent portable controls** rerun. Missing `project.binary` now fails validation, as do missing Main scene and imported Reed font. The committed-file staging and six public-config checks remain green.
- **10/10 new independent runtime/identity checks**. Verified the pinned Microsoft archive, matched the 195 RuntimeList entries byte for byte to the reviewed lock, and obtained the exact GodotSharp binding from the complete editor's package. The 197 physical entries include two framework metadata files that are not claimed as runtime payload. The positive isolated fixture passes. Negative checks remove System.Text.Json.dll, replace the exact official createdump.exe with inert wrong bytes, introduce an unrelated executable, omit a Fronglet dependency declaration, and advertise an unrecognized dependency. All five are rejected by the production validator.
- **A4's separate actual cross-export** with pinned Godot/.NET subsequently reported a successful unbumped diagnostic layout: 287 PCK records, 195 exact pinned Microsoft members, 200 declared dependencies. This is complementary evidence, not an independently built final Windows artifact or playable acceptance.
- G7 Windows launch, paths/real native GUI/SQLite/audio, real inference and the full real-model soak remain **NOT RUN** on this Linux verification host. Final candidate source/artifact identity and any later A4 allowlist changes must be rechecked against the actual archive.

```text
python -B tools/v004/review-b4/probe.py
python -B tools/v004/review-b4/runtime-controls.py --runtime-pack <pinned-win-x64-runtime.nupkg> --godot-pack <verified-editor-nupkgs/GodotSharp.4.7.2.nupkg>
```
