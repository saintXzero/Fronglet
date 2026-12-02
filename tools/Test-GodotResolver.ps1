$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\Resolve-Godot.ps1"
$fixture = Join-Path (Split-Path -Parent $PSScriptRoot) ('work\runtime-resolver-' + [Guid]::NewGuid().ToString('N'))
$engineName = 'Godot_v4.7.2-stable_mono_win64_console.exe'
function Make-FixtureEngine([string]$directory) {
    New-Item -ItemType Directory -Path (Join-Path $directory 'GodotSharp\Tools\nupkgs') -Force | Out-Null
    [IO.File]::WriteAllText((Join-Path $directory $engineName), '')
    [IO.File]::WriteAllText((Join-Path $directory 'GodotSharp\Tools\nupkgs\Godot.NET.Sdk.4.7.2.nupkg'), '')
    return (Join-Path $directory $engineName)
}
$one = Make-FixtureEngine (Join-Path $fixture 'shared engine')
$two = Make-FixtureEngine (Join-Path $fixture 'explicit engine')
$project = Join-Path $fixture 'project'
$adjacent = Make-FixtureEngine (Join-Path $project 'Godot_v4.7.2-stable_mono_win64')
$unused = Make-FixtureEngine (Join-Path $project 'work\archived\Godot_v4.7.2-stable_mono_win64')
$config = Join-Path $fixture 'runtime.json'
$missing = Join-Path $fixture 'missing.json'
[IO.File]::WriteAllText($config,(@{godotPath=$one}|ConvertTo-Json))
$previous = $env:FRONGLET_GODOT_PATH
try {
    $env:FRONGLET_GODOT_PATH = $null
    if ((Resolve-FrongletGodot -ProjectRoot $project -RuntimeFile $config) -ne $one) { throw 'Shared registration failed.' }
    if ((Resolve-FrongletGodot -GodotPath $two -RuntimeFile $config) -ne $two) { throw 'Explicit override failed.' }
    $env:FRONGLET_GODOT_PATH = $two
    if ((Resolve-FrongletGodot -RuntimeFile $config) -ne $two) { throw 'Environment override failed.' }
    $env:FRONGLET_GODOT_PATH = $null
    if ((Resolve-FrongletGodot -RuntimeFile $missing -SharedPath $one) -ne $one) { throw 'Shared conventional location failed.' }
    if ((Resolve-FrongletGodot -ProjectRoot $project -RuntimeFile $missing -SharedPath $missing) -ne $adjacent) { throw 'Adjacent fallback or archive exclusion failed.' }
    $rejected = $false
    try { Resolve-FrongletGodot -GodotPath $missing | Out-Null } catch { $rejected = $true }
    if (-not $rejected) { throw 'Invalid explicit path silently fell back.' }
    $invalid = Join-Path $fixture 'non-dotnet\Godot.exe'
    New-Item -ItemType Directory -Path (Split-Path -Parent $invalid) | Out-Null
    [IO.File]::WriteAllText($invalid, '')
    $rejected = $false
    try { Resolve-FrongletGodot -GodotPath $invalid | Out-Null } catch { $rejected = $true }
    if (-not $rejected) { throw 'Non-.NET engine accepted.' }
    Write-Host 'PASS 7 runtime resolution checks (paths with spaces, explicit/env/shared/adjacent precedence, archive exclusion and invalid engines).'
} finally { $env:FRONGLET_GODOT_PATH = $previous }
