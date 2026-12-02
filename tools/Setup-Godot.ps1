param([Parameter(Mandatory=$true)][string]$GodotPath)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\Resolve-Godot.ps1"
$resolved = Resolve-FrongletGodot -GodotPath $GodotPath
$runtimeDirectory = Join-Path $env:LOCALAPPDATA 'Fronglet'
New-Item -ItemType Directory -Path $runtimeDirectory -Force | Out-Null
$runtimeFile = Join-Path $runtimeDirectory 'runtime.json'
$temporary = $runtimeFile + '.' + [Guid]::NewGuid().ToString('N') + '.tmp'
try {
    [IO.File]::WriteAllText($temporary, (@{version=1; godotPath=$resolved} | ConvertTo-Json))
    Move-Item -LiteralPath $temporary -Destination $runtimeFile -Force
} finally { if (Test-Path -LiteralPath $temporary) { Remove-Item -LiteralPath $temporary } }
Write-Host ('Shared Godot registered: ' + $resolved)
