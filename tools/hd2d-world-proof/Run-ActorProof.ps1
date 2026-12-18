param([string]$GodotPath, [switch]$Headless, [switch]$MeshActors)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..\..").Path
. "$root\tools\Resolve-Godot.ps1"
$GodotPath = Resolve-FrongletGodot -GodotPath $GodotPath -ProjectRoot $root
& "$root\tools\Run-Fronglet.ps1" -GodotPath $GodotPath -BuildOnly
# Unique leaves allow the previous six-arm world proof to remain intact. Write-once fixture.
$key = 'actors-' + [Guid]::NewGuid().ToString('N')
$work = Join-Path $root 'work\hd2d-world-proof'
$proof = @()
$sizes = if ($Headless) { @('mechanics') } else { @('960x640', '1440x900') }
$first = $true
foreach ($size in $sizes) {
    $id = "$key-$size"
    $flags = @('--path', ('"' + $root + '"'), '--audio-driver', 'Dummy')
    if ($Headless) { $flags += '--headless' } else { $flags += @('--rendering-method','forward_plus','--rendering-driver','vulkan','--resolution',$size) }
    $flags += @('--', "--hd2d-world-proof=$id", '--hd2d-actor-state-proof', "--hd2d-actor-fixture=$key")
    if ($MeshActors) { $flags += @('--hd2d-world-preview','--hd2d-world-next') }
    if ($first) { $flags += '--hd2d-actor-create-fixture'; $first = $false }
    if (-not $Headless) { $flags += '--hd2d-actor-capture' }
    $process = Start-Process -FilePath $GodotPath -WorkingDirectory $root -ArgumentList $flags -WindowStyle Hidden -Wait -PassThru
    $receipt = Join-Path (Join-Path $work $id) 'receipt.json'
    if ($process.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $receipt)) { throw "Actor proof failed for $size; preserve partial output ($work)." }
    $proof += $receipt
}
$mode = if ($Headless) { 'mechanics' } else { 'pixels' }
$auditFlags = @()
if ($MeshActors) { $auditFlags += '--require-mesh' }
python "$root\tests\next\world-view\audit_actor_proof.py" $mode @proof --fixture "$work\$key.mock.json" @auditFlags
if ($LASTEXITCODE -ne 0) { throw 'Actor receipt audit failed.' }
