$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot 'overlay/venetium_w10m/browser'
$cc = [IO.File]::ReadAllText((Join-Path $root 'vw_browser.cc'))
$start = $cc.IndexOf('void VwBrowser::MemoryPressure(')
$end = $cc.IndexOf('void VwBrowser::OnPhoneUrgentCollected(', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Missing pressure handler' }
$handler = $cc.Substring($start, $end - $start)
if (!$handler.Contains('memory_.OnPhoneLevel(level);') -or $handler.Contains('ReleaseGraphicsMemory(')) {
    throw 'Phone pressure must delegate graphics trimming to the arbiter'
}
Write-Output 'PASS: phone pressure delegates graphics release to the hard-trim arbiter.'
