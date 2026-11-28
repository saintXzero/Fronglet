param([string]$GodotPath, [switch]$HeadlessSmoke, [switch]$BuildOnly)
$ErrorActionPreference = 'Stop'
$frongletRoot = Split-Path -Parent $PSScriptRoot
if (-not $GodotPath) {
    $frongletEngines = @(Get-ChildItem -LiteralPath $frongletRoot -Recurse -Filter 'Godot*_mono_win64_console.exe' | Where-Object FullName -NotMatch '\\(bin|obj|\.godot)\\')
    if ($frongletEngines.Count -ne 1) { throw 'Pass -GodotPath with the path to a Godot 4.7.2 .NET console executable.' }
    $GodotPath = $frongletEngines[0].FullName
}
$frongletPackages = Join-Path (Split-Path -Parent $GodotPath) 'GodotSharp\Tools\nupkgs'
Push-Location -LiteralPath $frongletRoot
try {
    if (Test-Path -LiteralPath $frongletPackages) { & dotnet restore Fronglet.csproj --source $frongletPackages }
    else { & dotnet restore Fronglet.csproj }
    if ($LASTEXITCODE -ne 0) { throw 'Restore failed.' }
    & dotnet build Fronglet.csproj --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    if ($BuildOnly) { return }
    if ($HeadlessSmoke) {
        & $GodotPath --headless --path $frongletRoot -- --smoke-test
        if ($LASTEXITCODE -ne 0) { throw 'Headless runtime check failed.' }
    } else {
        $frongletSettings = Get-Content -LiteralPath (Join-Path $frongletRoot 'config\world.json') -Raw | ConvertFrom-Json
        if ($frongletSettings.mode -eq 'real') { & "$PSScriptRoot\Setup-Bionic.ps1" }
        $frongletGui = $GodotPath -replace '_console\.exe$', '.exe'
        Start-Process -FilePath $frongletGui -ArgumentList @('--path', ('"' + $frongletRoot + '"')) -WorkingDirectory $frongletRoot
    }
} finally { Pop-Location }
