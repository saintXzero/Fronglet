param(
    [string]$ConfigDirectory,
    [ValidateSet('matched','pair','group')][string]$Cases = 'matched',
    [ValidateRange(2,40)][int]$Turns = 16,
    [string]$Output
)
$ErrorActionPreference = 'Stop'
$frongletRoot = Split-Path -Parent $PSScriptRoot
if (-not $ConfigDirectory) { $ConfigDirectory = Join-Path $frongletRoot 'config' }
$ConfigDirectory = [IO.Path]::GetFullPath($ConfigDirectory)
if (-not (Test-Path -LiteralPath (Join-Path $ConfigDirectory 'model-settings.json'))) { throw 'Choose the directory containing model-settings.json.' }
if (-not $Output) { $Output = Join-Path $frongletRoot ('work\dialogue-efficiency\' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.jsonl') }
$Output = [IO.Path]::GetFullPath($Output)
Write-Host 'Testing selected models against the v0.03.4 speech builder. Matched trials explicitly vary speech penalties and seeds; saved settings stay unchanged. Ctrl+C cancels with owned-model cleanup.'
Push-Location -LiteralPath $frongletRoot
try {
    if ($Cases -eq 'matched') { & dotnet run --project tests/Fronglet.Tests.csproj -- --dialogue-efficiency $ConfigDirectory $Output }
    else { & dotnet run --project tests/Fronglet.Tests.csproj -- --dialogue-efficiency-free $ConfigDirectory $Output $Turns $Cases }
    if ($LASTEXITCODE -ne 0) { throw ('Trial failed; inspect partial evidence at ' + $Output) }
    Write-Host ('Private measurements: ' + $Output)
} finally { Pop-Location }
