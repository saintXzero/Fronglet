param([string]$GodotPath, [switch]$BuildOnly)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
. "$PSScriptRoot\Resolve-Godot.ps1"
$GodotPath = Resolve-FrongletGodot -GodotPath $GodotPath -ProjectRoot $root
& "$PSScriptRoot\Run-Fronglet.ps1" -GodotPath $GodotPath -BuildOnly
if ($BuildOnly) { return }
$gui = $GodotPath -replace '_console\.exe$', '.exe'
# Process flags only; no project.godot or saved settings change.
Start-Process -FilePath $gui -WorkingDirectory $root -ArgumentList @('--path', ('"' + $root + '"'), '--rendering-method', 'forward_plus', '--rendering-driver', 'vulkan', '--', '--hd2d-world-preview')
