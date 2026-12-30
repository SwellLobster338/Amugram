$ErrorActionPreference = 'Stop'
$s = Get-Content -Raw (Join-Path $PSScriptRoot 'Measure-AmugramResources.ps1')
foreach ($pattern in @('\[switch\]\$IncludeBattery', '/api/power/battery', '\$_.AcOnline -eq 0', '\$_.Charging -eq 0', 'BatteryDischargeDelta')) { if ($s -notmatch $pattern) { throw "Missing $pattern" } }
'Battery sampling contracts passed.'