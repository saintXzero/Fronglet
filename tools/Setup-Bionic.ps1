$ErrorActionPreference = 'Stop'
$frongletRoot = Split-Path -Parent $PSScriptRoot
$frongletLms = Join-Path $env:USERPROFILE '.lmstudio\bin\lms.exe'
$frongletProfiles = @(Get-ChildItem -LiteralPath (Join-Path $frongletRoot 'config\Models') -Filter '*.json' | ForEach-Object { Get-Content -LiteralPath $_.FullName -Raw | ConvertFrom-Json })
$frongletOverride=Join-Path $frongletRoot 'config\model-settings.json'
if(Test-Path -LiteralPath $frongletOverride){$frongletProfiles=@((Get-Content -LiteralPath $frongletOverride -Raw | ConvertFrom-Json).profiles)}
$frongletLoaded=@()
if($frongletProfiles.endpoint -contains 'http://127.0.0.1:1244/v1') {
    if(-not(Test-Path -LiteralPath $frongletLms)){throw 'Bionic local model CLI was not found. Install/setup Bionic and enable its local API first.'}
    $frongletLoaded=@(& $frongletLms ps --json | ConvertFrom-Json)
}
foreach ($frongletProfile in $frongletProfiles) {
    try { $frongletDiscovery = Invoke-RestMethod -Uri ($frongletProfile.endpoint.TrimEnd('/') + '/models') -TimeoutSec 5 }
    catch { throw "Open Bionic and enable its local API at $($frongletProfile.endpoint) before starting Fronglet." }
    if ($frongletProfile.apiModelId -notin $frongletDiscovery.data.id) { throw "Required model is not listed: $($frongletProfile.apiModelId). Download it through Bionic first." }
    if ($frongletProfile.endpoint -eq 'http://127.0.0.1:1244/v1' -and $frongletProfile.apiModelId -notin $frongletLoaded.identifier) {
        & $frongletLms load $frongletProfile.apiModelId --identifier $frongletProfile.apiModelId --context-length $frongletProfile.contextLength --parallel $frongletProfile.concurrencyLimit --yes
        if ($LASTEXITCODE -ne 0) { throw "Could not load $($frongletProfile.apiModelId). No model substitution was made." }
    }
}
Write-Output 'Bionic API and required model identifiers are ready.'
