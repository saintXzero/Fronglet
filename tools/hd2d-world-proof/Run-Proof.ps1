param([string]$GodotPath)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..\..").Path
. "$root\tools\Resolve-Godot.ps1"
$GodotPath = Resolve-FrongletGodot -GodotPath $GodotPath -ProjectRoot $root
$work = Join-Path $root 'work\hd2d-world-proof'
if (Test-Path -LiteralPath $work) { throw "Proof work directory already exists; preserve or move it before running again: $work" }
& "$root\tools\Run-Fronglet.ps1" -GodotPath $GodotPath -BuildOnly
foreach ($size in @('960x640','1440x900')) {
    foreach ($arm in @('compatibility','forward-control','candidate')) {
        $method = 'forward_plus'; $driver = 'vulkan'
        if ($arm -eq 'compatibility') { $method = 'gl_compatibility'; $driver = 'opengl3' }
        $flags = @('--path', ('"' + $root + '"'), '--rendering-method', $method, '--rendering-driver', $driver, '--resolution', $size, '--', "--hd2d-world-proof=$size/$arm", "--hd2d-proof-arm=$arm")
        if ($size -eq '960x640' -and $arm -eq 'compatibility') { $flags += '--hd2d-proof-create-fixture' }
        if ($arm -eq 'candidate') { $flags += '--hd2d-world-preview' }
        $process = Start-Process -FilePath $GodotPath -WorkingDirectory $root -ArgumentList $flags -WindowStyle Hidden -Wait -PassThru
        if ($process.ExitCode -ne 0 -or -not (Test-Path "$work\$size\$arm\receipt.json")) {
            throw "Native proof failed or incomplete: $size/$arm (exit $($process.ExitCode)). Preserve logs and partial output."
        }
    }
}
python "$PSScriptRoot\audit_receipts.py" $work
if ($LASTEXITCODE -ne 0) { throw 'Receipt audit failed' }
