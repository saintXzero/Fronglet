# Reproducing the mushroom comparison

Use PowerShell with .NET SDK 11.0.100 and Godot 4.7.2 stable console. Python 3.10+ without optimization is used for the independent read-only geometry audit. No game, editor import, GPU inference or owner data is required. Executables are external. Start in the freshly extracted return root. Set `$godot` to the Godot console executable.

## Verify the package

```powershell
$kit = (Get-Location).Path
foreach ($line in Get-Content -LiteralPath "$kit/SHA256SUMS") {
    $want, $file = $line -split '  ', 2
    if ((Get-FileHash -LiteralPath (Join-Path $kit $file)).Hash -ne $want) { throw $file }
}
python -B "$kit/validation/verify_pair.py"
```

The Python audit compares the frozen geometry to the GLB bytes, projects the visible triangles through the calibrated pixel centers, reads the native stem RGB samples and checks the four capture receipts. The Godot script independently checks every nearest-expanded pixel and each labeled comparison patch on PNG readback.

## Build from the return alone

The seven changed source files and 36 unchanged dependencies are disjoint. Only the seven changed files belong in a fallback integration.

```powershell
$check = Join-Path $kit "work/standalone"
New-Item -ItemType Directory -Path $check -ErrorAction Stop | Out-Null
foreach ($folder in 'support','source') {
    $from = Join-Path $kit $folder
    Get-ChildItem -LiteralPath $from -Force -Recurse -File | ForEach-Object {
        $to = Join-Path $check $_.FullName.Substring($from.Length + 1)
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($to))
        Copy-Item -LiteralPath $_.FullName -Destination $to -ErrorAction Stop
    }
}
Set-Location $check
```

## Generate only the comparison

Use the standalone directory above or the replayed source as the working directory. The first input directory supplies the four original control files. The explicit command writes the candidate, controls and metadata into a separate directory. The default export command remains unchanged.

```powershell
$tool = "tools/prop-gallery/Catalogue"
$results = Join-Path $kit "work/review"
$proof = Join-Path $results "samples"
dotnet run --project $tool -c Release -- mushroom "$kit/samples" $proof
if ($LASTEXITCODE) { throw "mushroom checks" }
foreach ($f in Get-ChildItem -LiteralPath "$kit/samples" -File) {
    if ((Get-FileHash $f.FullName).Hash -ne (Get-FileHash (Join-Path $proof $f.Name)).Hash) { throw $f.Name }
}
& $godot --headless --path "$tool/native" --script res://mushroom.gd -- $proof "$results/headless"
if ($LASTEXITCODE) { throw "native import" }
& $godot --resolution 480x300 --audio-driver Dummy --rendering-method forward_plus --rendering-driver vulkan --quit-after 600 --path "$tool/native" --script res://mushroom.gd -- $proof "$results/captures"
if ($LASTEXITCODE) { throw "comparison" }
```

The measured GPU run also used `--position -16000,-16000` and a scratch log path. The native script inherits the original gallery's setup, importer, projection, ground, appearance and readback helpers. The small host window has no UI. The generated pair is the only content placed in the shared viewport.

| Native proof | Original root Y in raw pixels | Comparison Y | 0.6 floor diagonal |
|---|---:|---:|---:|
| 480 × 320 → 960 × 640 | 258 | 106 | 98.60010 px |
| 480 × 300 → 1440 × 900 | 248 | 96 | 147.90015 px |

Original apple and mushroom X positions are 24 and 96. Comparison X positions are 96, 240 and 384. The measured shifts are (+72, −152), (+144, −152) and (+288, −152) internal pixels. All roots retain Y zero in the 3D scene, identity basis and the same subpixel phase to within 0.001 pixel. The original ground colors are `#b1bf92` and `#557358`. Local shadows may sample different shadow-map texels after translation. The revised silhouette uses real geometry and the same light.

## Regression controls

These commands regenerate unrelated controls only for parity checks. The ZIP contains their hash results in `validation/parity.json` and excludes their generated art. The same test suites passed in the isolated Git checkout and standalone assembly.

```powershell
dotnet run --project tools/prop-gallery/Tests -c Release
dotnet run --project $tool -c Release -- test
dotnet run --project tools/prop-gallery/Export -c Release -- "$results/legacy_v1" 1 42 12
dotnet run --project $tool -c Release -- export "$results/catalogue"
$parity = Get-Content "$kit/validation/parity.json" -Raw | ConvertFrom-Json
foreach ($group in 'catalogue','legacy_v1') {
    $files = Get-ChildItem -LiteralPath "$results/$group" -File
    if ($files.Count -ne $parity.$group.verified) { throw $group }
    foreach ($f in $files) {
        if ((Get-FileHash -LiteralPath $f.FullName).Hash -ne $parity.$group.actualSha256.($f.Name)) { throw $f.Name }
    }
}
```

## Optional isolated Git replay

The patches were generated with `git format-patch --binary --full-index --numbered --no-signature --filename-max-length=64`. To reproduce the recorded objects, start in a clean, disposable checkout of the exact Asse base. The tested replay used the previous sparse bootstrap plus the original four Asse commits. That bootstrap omits historical report blobs. Different committers or a different parent can produce different IDs.

```powershell
$meta = Get-Content "$kit/SOURCE.json" -Raw | ConvertFrom-Json
if ((git rev-parse HEAD) -ne $meta.baseCommit -or (git status --porcelain)) { throw "Expected a clean Asse base" }
foreach ($step in $meta.history) {
    git -c user.name="Asse (AI)" -c user.email=asse-ai@fronglet.invalid am --whitespace=error-all --committer-date-is-author-date "$kit/patches/$($step.patch)"
    if ($LASTEXITCODE) { throw $step.patch }
    git diff --check HEAD~1 HEAD
    if ($LASTEXITCODE -or (git rev-parse HEAD) -ne $step.commit -or (git rev-parse 'HEAD^{tree}') -ne $step.tree) { throw $step.subject }
}
git status --porcelain
```
