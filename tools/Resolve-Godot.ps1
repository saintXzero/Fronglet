# Shared by launch and regression tools. Never scan archived projects recursively.
function Resolve-FrongletGodot {
    param([string]$GodotPath, [string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot),
        [string]$RuntimeFile = (Join-Path $env:LOCALAPPDATA 'Fronglet\runtime.json'),
        [string]$SharedPath = (Join-Path $env:USERPROFILE 'Tools\Godot\4.7.2-mono\Godot_v4.7.2-stable_mono_win64_console.exe'))
    $candidate = $GodotPath
    if (-not $candidate) { $candidate = $env:FRONGLET_GODOT_PATH }
    if (-not $candidate -and (Test-Path -LiteralPath $RuntimeFile)) {
        $candidate = (Get-Content -LiteralPath $RuntimeFile -Raw -Encoding UTF8 | ConvertFrom-Json).godotPath
        if (-not $candidate) { throw ('Missing godotPath in ' + $RuntimeFile) }
    }
    if (-not $candidate) {
        if (Test-Path -LiteralPath $SharedPath) { $candidate = $SharedPath }
    }
    if (-not $candidate) {
        $adjacent = Join-Path $ProjectRoot 'Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe'
        if (Test-Path -LiteralPath $adjacent) { $candidate = $adjacent }
    }
    if (-not $candidate -or -not (Test-Path -LiteralPath $candidate -PathType Leaf)) {
        throw 'Godot .NET is missing. Run tools/Setup-Godot.ps1 -GodotPath <Godot 4.7.2 .NET console exe> once, or pass -GodotPath explicitly.'
    }
    $resolved = (Resolve-Path -LiteralPath $candidate).Path
    $packages = Join-Path (Split-Path -Parent $resolved) 'GodotSharp\Tools\nupkgs\Godot.NET.Sdk.4.7.2.nupkg'
    if ((Split-Path -Leaf $resolved) -ne 'Godot_v4.7.2-stable_mono_win64_console.exe' -or -not (Test-Path -LiteralPath $packages)) {
        throw ('Expected the complete Godot 4.7.2 .NET installation, including GodotSharp. Selected: ' + $resolved)
    }
    return $resolved
}
