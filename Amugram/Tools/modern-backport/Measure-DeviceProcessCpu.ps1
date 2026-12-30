[CmdletBinding()]
param(
    [string]$DevicePortalBaseUri = 'http://127.0.0.1:10080',
    [Parameter(Mandatory = $true)][string]$PackageFullName,
    [ValidateRange(1, 3600)][int]$SampleCount = 60,
    [string]$OutputPath
)
$ErrorActionPreference = 'Stop'
$base = [Uri]$DevicePortalBaseUri
$scheme = if ($base.Scheme -eq 'https') { 'wss' } else { 'ws' }
$uri = [Uri]::new("${scheme}://$($base.Authority)/api/resourcemanager/processes")
$socket = [Net.WebSockets.ClientWebSocket]::new()
$buffer = [byte[]]::new(65536)
$rows = [Collections.Generic.List[object]]::new()
try {
    $socket.ConnectAsync($uri, [Threading.CancellationToken]::None).GetAwaiter().GetResult()
    while ($rows.Count -lt $SampleCount) {
        $builder = [Text.StringBuilder]::new()
        do {
            $segment = [ArraySegment[byte]]::new($buffer)
            $result = $socket.ReceiveAsync($segment, [Threading.CancellationToken]::None).GetAwaiter().GetResult()
            if ($result.MessageType -eq [Net.WebSockets.WebSocketMessageType]::Close) { throw 'Device Portal closed the process telemetry WebSocket.' }
            [void]$builder.Append([Text.Encoding]::UTF8.GetString($buffer, 0, $result.Count))
        } while (-not $result.EndOfMessage)

        $snapshot = $builder.ToString() | ConvertFrom-Json
        $matches = @($snapshot.Processes | Where-Object { $_.PackageFullName -eq $PackageFullName })
        if ($matches.Count -ne 1) { throw "Expected exactly one process for package '$PackageFullName', got $($matches.Count)." }
        $process = $matches[0]
        if ($rows.Count -gt 0 -and $rows[0].ProcessId -ne $process.ProcessId) { throw 'Process ID changed during capture. Restart capture after relaunch.' }
        $rows.Add([pscustomobject]@{
            TimestampUtc = [DateTime]::UtcNow.ToString('o')
            PackageFullName = $process.PackageFullName
            ProcessId = $process.ProcessId
            CPUPercent = [double]$process.CPUUsage
            WorkingSetMiB = [math]::Round(([double]$process.WorkingSetSize / 1MB), 2)
            PrivateWorkingSetMiB = [math]::Round(([double]$process.PrivateWorkingSet / 1MB), 2)
            VirtualSizeMiB = [math]::Round(([double]$process.VirtualSize / 1MB), 2)
            CommitBytes = [long]$process.TotalCommit
        })
    }
}
finally {
    if ($socket.State -eq [Net.WebSockets.WebSocketState]::Open) {
        $socket.CloseAsync([Net.WebSockets.WebSocketCloseStatus]::NormalClosure, 'capture complete', [Threading.CancellationToken]::None).GetAwaiter().GetResult()
    }
    $socket.Dispose()
}
if ($OutputPath) {
    # Export numeric values with a stable decimal separator regardless of the
    # desktop locale, so CSV consumers can reliably parse measurements.
    $culture = [Globalization.CultureInfo]::InvariantCulture
    $rows | Select-Object TimestampUtc, PackageFullName, ProcessId,
        @{n='CPUPercent';e={$_.CPUPercent.ToString($culture)}},
        @{n='WorkingSetMiB';e={$_.WorkingSetMiB.ToString($culture)}},
        @{n='PrivateWorkingSetMiB';e={$_.PrivateWorkingSetMiB.ToString($culture)}},
        @{n='VirtualSizeMiB';e={$_.VirtualSizeMiB.ToString($culture)}}, CommitBytes |
        Export-Csv -LiteralPath $OutputPath -NoTypeInformation -Encoding UTF8
}
$rows
