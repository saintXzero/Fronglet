param([string]$GodotPath)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..\..").Path
. "$root\tools\Resolve-Godot.ps1"
$GodotPath = Resolve-FrongletGodot -GodotPath $GodotPath -ProjectRoot $root
$work = Join-Path $root 'work\hd2d-world-proof'
if (-not (Test-Path -LiteralPath "$work\frozen-world.json")) {
    throw 'Create the disposable seed using tools/hd2d-world-proof/Run-Proof.ps1 first, on this revision.'
}
& "$root\tools\Run-Fronglet.ps1" -GodotPath $GodotPath -BuildOnly
foreach ($size in @('960x640','1440x900')) {
    foreach ($arm in @('light-control','light-next')) {
        $folder = Join-Path $work "$size\$arm"
        $log = Join-Path $work "$size-$arm.log"
        if ((Test-Path -LiteralPath $folder) -or (Test-Path -LiteralPath $log)) {
            throw "Preserve or move existing evidence before a new run: $folder or $log"
        }
        $flags = @('--path', ('"' + $root + '"'), '--log-file', ('"' + $log + '"'), '--rendering-method','forward_plus',
            '--rendering-driver','vulkan','--resolution',$size,'--',"--hd2d-world-proof=$size/$arm",'--hd2d-proof-arm=candidate','--hd2d-world-preview')
        if ($arm -eq 'light-next') { $flags += '--hd2d-light-next' }
        $p = Start-Process -FilePath $GodotPath -WorkingDirectory $root -ArgumentList $flags -WindowStyle Hidden -Wait -PassThru
        if ($p.ExitCode -ne 0 -or -not (Test-Path -LiteralPath "$folder\receipt.json")) {
            throw "Missing or failed native proof: $size/$arm; exit $($p.ExitCode). Preserve partial evidence."
        }
    }
}
python "$PSScriptRoot\audit_lighting.py" $work
if ($LASTEXITCODE -ne 0) { throw 'Lighting receipt validation failed.' }
