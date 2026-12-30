param([Parameter(Mandatory)][string]$LogPath)
$ErrorActionPreference = 'Stop'
$cycles = [Collections.Generic.List[object]]::new()
$opened = $null
foreach ($line in [IO.File]::ReadLines((Resolve-Path -LiteralPath $LogPath).Path)) {
    if ($line -match '^open_memory usage=(\d+) limit=(\d+)') {
        $opened = [uint64]$Matches[1]
    } elseif ($line -match '^close_memory usage=(\d+) limit=(\d+)' -and $null -ne $opened) {
        $cycles.Add([pscustomobject]@{
            Cycle = $cycles.Count + 1
            OpenBytes = $opened
            CloseBytes = [uint64]$Matches[1]
        })
        $opened = $null
    }
}
if ($cycles.Count -lt 5) { throw "Only $($cycles.Count) paired cycles found; five are required." }
$cycles | Select-Object -Last 5
Write-Output "Close delta over last five cycles: $([long]$cycles[$cycles.Count-1].CloseBytes - [long]$cycles[$cycles.Count-5].CloseBytes) bytes"
Write-Output 'Close samples precede asynchronous engine cleanup. Compare subsequent open samples as well.'
