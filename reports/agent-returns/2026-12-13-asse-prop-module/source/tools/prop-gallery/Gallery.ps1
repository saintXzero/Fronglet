[CmdletBinding()]
param(
    [string]$Godot,
    [ValidateCount(1,4)][UInt64[]]$Seeds = @(1,42,12),
    [switch]$CheckOnly
)
$ErrorActionPreference = 'Stop'
if ($CheckOnly -and -not $Godot) { throw 'CheckOnly requires the Godot console executable.' }
if ($Godot) { $engine = (Get-Command $Godot -CommandType Application -ErrorAction Stop).Source }
Push-Location (Join-Path $PSScriptRoot '../..')
try {
    $out = Join-Path (Get-Location).Path ('work/prop-gallery-' + [Guid]::NewGuid().ToString('N'))
    $seedArgs = @($Seeds | ForEach-Object { $_.ToString([Globalization.CultureInfo]::InvariantCulture) })
    dotnet run --project tools/prop-gallery/Export -c Release -- $out @seedArgs
    if ($LASTEXITCODE -ne 0) { throw 'Export failed.' }
    if ($Godot) {
        $mode = @('--position','-16000,-16000','--resolution','480x300','--rendering-method','forward_plus','--rendering-driver','vulkan')
        if ($CheckOnly) { $mode = @('--headless') }
        $log = Join-Path $out 'gallery.log'
        & $engine @mode --audio-driver Dummy --quit-after 300 --path tools/prop-gallery/native --script res://gallery.gd --log-file $log -- $out
        if ($LASTEXITCODE -ne 0 -or (Select-String -Quiet -LiteralPath $log -Pattern 'SCRIPT ERROR|ERROR:')) {
            throw "Gallery failed. See $log"
        }
        $receipt = Get-Content -Raw -LiteralPath (Join-Path $out 'native.json') | ConvertFrom-Json
        if (-not $receipt.passed -or $receipt.imported -ne (3 * $Seeds.Count) -or $receipt.rendered -ne (-not $CheckOnly)) {
            throw 'Gallery receipt mismatch.'
        }
    }
    Write-Output $out
}
finally { Pop-Location }
