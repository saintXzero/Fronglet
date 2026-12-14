# Reproduction and patch replay

The supplied source packet and this return are separate archives. Extract the return to a fresh folder. The optional Git replay uses a second fresh extraction of Sam's 2026-12-14 input. Use Windows PowerShell with Git, .NET SDK 11.0.100 and Python 3.10+ without optimization. Native proof used the Godot 4.7.2 stable console executable. External tools and package caches are excluded. The standalone catalogue has no external NuGet library dependencies.

## Verify the return

Run from the root of the extracted return. SHA256SUMS covers the whole ZIP payload except the manifest itself.

```powershell
$kit = (Get-Location).Path
foreach ($line in Get-Content -LiteralPath "$kit/SHA256SUMS") {
    $want, $file = $line -split '  ', 2
    if ((Get-FileHash -LiteralPath (Join-Path $kit $file)).Hash -ne $want) { throw $file }
}
```

## Standalone review

Use a fresh scratch directory. The following combines the two disjoint file sets. Only `source/` contains the changes for Sam. The controls are byte-exact existing v1 inputs from the baseline.

```powershell
$check = Join-Path $kit "work/standalone"
New-Item -ItemType Directory -Path $check -ErrorAction Stop | Out-Null
foreach ($folder in 'controls','source') {
    Get-ChildItem -LiteralPath "$kit/$folder" -Force -Recurse -File | ForEach-Object {
        $path = Join-Path $check $_.FullName.Substring("$kit/$folder/".Length)
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path))
        Copy-Item -LiteralPath $_.FullName -Destination $path -ErrorAction Stop
    }
}
Set-Location $check
```

Use the command block in [the tool README](source/tools/prop-gallery/Catalogue/README.md) from this directory or the replayed source. Run the tests and export first. The `time` command records single-thread distributions separately from the deterministic samples. Point `$godot` at the local console binary. The original run added `--position -16000,-16000` and a scratch `--log-file` for automatic offscreen capture. The native script self-terminates. Check the process exit code and fresh native.json. It requires two absolute directories after `--`.

## Reproduce the four Git objects

Set `$packet` to the freshly extracted input folder containing Sam's bootstrap. Run this only in that isolated copy. The author dates, committer dates and Asse identity are aligned for exact commit reproduction. Normal integration under a different committer can change commit IDs while preserving the tree.

```powershell
Set-Location $packet
python -B bootstrap_source.py
if ($LASTEXITCODE) { throw "bootstrap" }
Set-Location source
$meta = Get-Content "$kit/SOURCE.json" -Raw | ConvertFrom-Json
if ((git rev-parse HEAD) -ne $meta.baseCommit) { throw "baseline" }
foreach ($stage in $meta.history) {
    git -c user.name="Asse (AI)" -c user.email=asse-ai@fronglet.invalid am --whitespace=error-all --committer-date-is-author-date "$kit/patches/$($stage.patch)"
    if ($LASTEXITCODE) { throw $stage.patch }
    git diff --check HEAD~1 HEAD
    if ($LASTEXITCODE -or (git rev-parse HEAD) -ne $stage.commit -or (git rev-parse 'HEAD^{tree}') -ne $stage.tree) { throw $stage.subject }
}
git diff --check $meta.baseCommit HEAD
git status --porcelain
python -B tools/prop-gallery/Catalogue/audit.py "$kit/samples" --brief $packet --captures "$kit/captures"
```

The patches were produced with `git format-patch --binary --full-index --numbered --no-signature --filename-max-length=57 -o <patch-directory> 51514f7528098fe98bbc3ca147d64d1606c22f6b..HEAD`. The replay used a fresh shallow bootstrap with 293 materialized files and 1,712 omitted report blobs flagged skip-worktree. Its commit and tree checks apply to that supplied baseline. No historical archive audit was performed.

## Additional checks with game dependencies

The main project also needs Godot.NET.Sdk 4.7.2 and the game's existing packages. The proof used the local offline package cache, isolated temporary, APPDATA and LOCALAPPDATA paths, and no live flags. From the replayed source root the build and offline suite commands are below. A short working path avoids SQLite temporary journal path limits. The suite needs its own loopback HttpListener.

```powershell
dotnet build Fronglet.csproj -c Debug -v:q
dotnet build tests/Fronglet.Tests.csproj -c Release
$src = (Get-Location).Path
$short = Join-Path $kit "work/c"
New-Item -ItemType Directory -Path $short -ErrorAction Stop | Out-Null
Copy-Item -Recurse -LiteralPath "$src/config","$src/reports" -Destination $short
Set-Location $short
dotnet "$src/tests/bin/Release/net11.0/Fronglet.Tests.dll"
```

To compare deterministic exports, calculate SHA-256 per relative path for the 101 files in `samples/` and the regenerated directory. Compare the nine-sample v1 export against `validation/v1-controls.sha256`. Native timings and GPU images are observations of a specific machine and driver.
