$ErrorActionPreference = 'Stop'
$frongletRoot = Split-Path -Parent $PSScriptRoot
Push-Location -LiteralPath $frongletRoot
try {
    & dotnet run --project tests/Fronglet.Tests.csproj
    if ($LASTEXITCODE -ne 0) { throw 'Core checks failed.' }
    & "$PSScriptRoot\Run-Fronglet.ps1" -HeadlessSmoke
    $frongletEngine=@(Get-ChildItem -LiteralPath $frongletRoot -Recurse -Filter 'Godot*_mono_win64_console.exe' | Where-Object FullName -NotMatch '\\(bin|obj|\.godot)\\')[0].FullName
    & $frongletEngine --headless --path $frongletRoot -- --hub-smoke
    if($LASTEXITCODE -ne 0){throw 'Main menu eager-loaded a world or failed to list saves.'}
    & $frongletEngine --headless --path $frongletRoot -- --exit-smoke
    if($LASTEXITCODE -ne 0){throw 'Native close failed to preserve current world progress.'}
    & $frongletEngine --headless --path $frongletRoot --log-file (Join-Path $frongletRoot 'work\interaction-check.log') -- --interaction-smoke
    if($LASTEXITCODE -ne 0){throw 'Godot interaction, direction or audio checks failed.'}
    & $frongletEngine --headless --path $frongletRoot -- --p6-menu-smoke --p6-keyboard-review
    if($LASTEXITCODE -ne 0){throw 'P6 pause, save, settings or world exit checks failed.'}
    & $frongletEngine --headless --path $frongletRoot -- --p6-hub-exit-smoke
    if($LASTEXITCODE -ne 0){throw 'P6 lazy hub and coordinated exit checks failed.'}
} finally { Pop-Location }
