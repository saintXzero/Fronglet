# Mossbud v1: original 3D Frong kit

These are **opaque, faceted solids**, not alpha cards. A broad seed-shaped crown, folded leaf-like ears, two high cream eyes with inset dark pupils, a green/teal vest, short arms and two actual feet carry over Fronglet’s 23×26 species grammar. The Ground has a low forked cowlick and earthen coat; the Sun has a taller three-way golden crest. The plant-like collar and stepped ear surfaces are original. No third-party model, texture, shader, or Blender add-on is needed.

## Shape and placement
- Edit the integer-millimetre contours in `src/Actors3D/RigSculpt.cs`. Most pieces are closed eight-sided layered rings, not stacks of identical cubes. Eye and mouth details have real depth. Right-handed +Y up, +Z forward; Godot mesh upload reverses source triangle order to Godot’s clockwise front faces while keeping outward flat normals. No texture/filter/halo in the body.
- Upright adult sole centroid at Y=0, torso centred, long ears droop outside a compact jaw. Neutral bounds Ground **0.158 × 0.198 × 0.091 m**, Sun **0.158 × 0.208 × 0.091 m** (width, height, depth). Existing runtime supplies *actual* age scale, physical position/height and heading. The kit does not move a Frong. At baseline camera density 120.21 px/m and zoom 1.45 these silhouettes are intentionally small. Additional size loss to camera angle is real.
- `Root` is the world registration point. Public `Anchor("head")` is the crown (not the highest tuft), `foot` the average anatomical sole marks, `hand.l/r` the grasp points, `bed` the placement/support origin. `LocalBounds` uses current visible vertices. Recumbent postures centre their real extent around the bed socket and put the lowest posed vertex on the mattress/ground. Sleeping head is local −Z; the room owner rotates yaw +π/2 for actual X-axis mattresses. No simulation lock or bed reservation is implied.
- The authoritative world presenter, not the asset, chooses modes, bounds selection and drives walk phase from travel. Animation uses eleven rigid sections with a mutually exclusive eye/lid pair, independent ears, head, jaw, arms and feet. Walking translates lifting/planting feet with opposite arm swing. Held, listening, speaking, sitting, sleep and three terminal silhouettes use distinct poses; reduced motion removes idle sway and jaw cycling without changing posture. Meshes and materials are never regenerated on an animation tick.
- Food, tools, ownership, emotions, speech content and name/bubble layout remain engine/presenter concerns. For a sprite-only unsupported state, report fallback honestly rather than changing the model’s meaning.

## Immutable recipe
IDs do not consume simulation RNG. FNV-1a32 over 16 canonical big-endian UUID bytes; low two bits select one of four tuft/ear variants. `assets/actors3d/mossbud-v1.json` records precise recipe hashes. The tool hashes .NET BinaryWriter UTF-8 revision and species, Int32 variant and eight UInt32 RGB swatches, then for each rigid section its Int32 index, canonical CCW triangle positions as nine little-endian Single values and one-byte pigment. It does **not** substitute a surface hash for a pose or a screenshot. Create a new revision for different geometry or pigments. Runtime colour is scene-lit: there is one opaque rough vertex-colour material across species and at most 28 lazily allocated immutable meshes per scene (each rendering one surface). The finite per-identity pose objects are disposed on retirement. Real frame time/VRAM cannot be inferred from these counts.

## Reproduce locally
From a disposable checkout, with .NET 11 and matching Godot 4.7.2 .NET on PATH (PowerShell):
```powershell
dotnet run --project tools/frong3d-kit/FrongKit.csproj -c Release -- self-test
dotnet run --project tools/frong3d-kit/FrongKit.csproj -c Release -- export ground 1 Sleep C:\temporary\new-mossbud-export
dotnet build Fronglet.csproj
& $Godot --headless --path . --editor --import
& $Godot --headless --path . --audio-driver Dummy res://tools/frong3d-kit/NativeKitProbe.tscn -- --frong-rig-fixture
& $Godot --rendering-method forward_plus --path . --resolution 960x640 res://tools/frong3d-kit/NativeKitProbe.tscn -- --frong-rig-fixture --kit-capture=my-960
& $Godot --rendering-method forward_plus --path . --resolution 1440x900 res://tools/frong3d-kit/NativeKitProbe.tscn -- --frong-rig-fixture --kit-capture=my-1440
```
Fresh capture IDs only, under `work/frong3d-kit/`. Without `--kit-capture`, the native scene tests actual GPU-resource objects, pose/contact, triangle picking and teardown but makes **no image**. With the capture flag it refuses a headless or non-Forward+ path. Three consecutive deterministic walking-phase images use the calibrated ordinary camera density/zoom; a separate larger pose grid is labelled by its filename. These are native **asset fixtures**, not a town, natural movement/adoption, a Windows test, or a performance result. For actual game scene, stage a genuine save via unit 02/06 and compare the reported active mesh, pick, held/sleep state and coverage. Evaluate the live integration separately; owner/Vivi retain artistic approval.

OBJ/MTL export is a deterministic static editable pose, not a skinned animation export. It refuses to overwrite an existing export. Engine-independent sources remain the editable rig and pose master.

The optional framebuffer audit uses Pillow only to decode already-captured files:
```powershell
python tools/frong3d-kit/audit_pixels.py work/frong3d-kit/my-960 work/frong3d-kit/my-1440
```
For these controlled views it checks output dimensions, actor-coloured footprint at each yaw, distinct species chroma and successive walking-region differences. It neither retouches images nor infers aesthetic quality.
