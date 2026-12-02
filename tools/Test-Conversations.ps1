param(
    [string]$ConfigDirectory,
    [string]$World,
    [ValidateSet('off','important','social')][string]$Planning = 'off',
    [ValidateRange(2,40)][int]$Turns = 16,
    [ValidateSet('all','pair','group','probes','introduction','preference','feeling','followup','repeated-topic','salient-event')][string]$Cases = 'all',
    [string]$Output,
    [switch]$OpenReport
)
$ErrorActionPreference = 'Stop'
$frongletRoot = Split-Path -Parent $PSScriptRoot
if ($World -and $ConfigDirectory) { throw 'Choose -World or -ConfigDirectory, not both.' }
if (-not $World -and -not $ConfigDirectory) { $ConfigDirectory = Join-Path $frongletRoot 'config' }
if (-not $World -and -not (Test-Path -LiteralPath (Join-Path $ConfigDirectory 'model-settings.json'))) { throw 'Choose the directory containing the model-settings.json to test.' }
if (-not $Output) { $Output = Join-Path $frongletRoot ('work\conversation-lab\' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.jsonl') }
$Output = [IO.Path]::GetFullPath($Output)
Write-Host 'Testing the exact selected models. Thinking and sampling settings are preserved. Ctrl+C cancels and cleans up owned models.'
Push-Location -LiteralPath $frongletRoot
try {
    if ($World) {
        $ConfigDirectory = Join-Path ([IO.Path]::GetDirectoryName($Output)) ([IO.Path]::GetFileNameWithoutExtension($Output) + '-profile')
        & dotnet run --project tests/Fronglet.Tests.csproj -- --conversation-lab-export ([IO.Path]::GetFullPath($World)) $ConfigDirectory
        if ($LASTEXITCODE -ne 0) { throw 'Cannot copy this world profile for testing.' }
    }
    & dotnet run --project tests/Fronglet.Tests.csproj -- --conversation-lab $ConfigDirectory $Output $Planning $Turns $Cases
    if ($LASTEXITCODE -ne 0) { throw ('Conversation lab failed; inspect any partial evidence at ' + $Output) }
    $frongletReport = [IO.Path]::ChangeExtension($Output, 'html')
    Write-Host ('Readable transcript: ' + $frongletReport)
    if ($OpenReport) { Start-Process $frongletReport }
} finally { Pop-Location }
