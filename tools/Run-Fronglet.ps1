param([string]$GodotPath, [switch]$HeadlessSmoke, [switch]$BuildOnly)
$ErrorActionPreference = 'Stop'
$frongletRoot = Split-Path -Parent $PSScriptRoot
. "$PSScriptRoot\Resolve-Godot.ps1"
$GodotPath = Resolve-FrongletGodot -GodotPath $GodotPath -ProjectRoot $frongletRoot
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
        $frongletGui = $GodotPath -replace '_console\.exe$', '.exe'
        Start-Process -FilePath $frongletGui -ArgumentList @('--path', ('"' + $frongletRoot + '"')) -WorkingDirectory $frongletRoot
    }
} finally { Pop-Location }
