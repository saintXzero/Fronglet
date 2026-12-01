param([string]$ProjectPath = (Join-Path (Split-Path -Parent $PSScriptRoot) 'project.godot'), [switch]$Maintenance)
$ErrorActionPreference = 'Stop'
$text = [IO.File]::ReadAllText($ProjectPath)
$match = [regex]::Match($text, '(?m)^config/version="0\.(\d+)(?:\.(\d+))?"\r?$')
if (!$match.Success) { throw 'Expected config/version="0.01" style in project.godot.' }
$next = if ($Maintenance) { '0.' + ([int]$match.Groups[1].Value).ToString('00') + '.' + ([int]$match.Groups[2].Value + 1) } else { '0.' + ([int]$match.Groups[1].Value + 1).ToString('00') }
$updated = $text.Remove($match.Index, $match.Length).Insert($match.Index, 'config/version="' + $next + '"')
[IO.File]::WriteAllText($ProjectPath, $updated)
Write-Output ('v' + $next)
