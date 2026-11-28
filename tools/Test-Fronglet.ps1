$ErrorActionPreference = 'Stop'
$frongletRoot = Split-Path -Parent $PSScriptRoot
Push-Location -LiteralPath $frongletRoot
try {
    & dotnet run --project tests/Fronglet.Tests.csproj
    if ($LASTEXITCODE -ne 0) { throw 'Core checks failed.' }
    & "$PSScriptRoot\Run-Fronglet.ps1" -HeadlessSmoke
} finally { Pop-Location }
