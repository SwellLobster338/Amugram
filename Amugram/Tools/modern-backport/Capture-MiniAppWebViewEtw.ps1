<#
.SYNOPSIS
Captures bounded, sanitized EdgeHTML/WebView ETW metadata from a live Device Portal session.

.DESCRIPTION
Start this before reproducing an Alius Mini App navigation. Device Portal's ETW endpoint is
real-time only; it cannot recover events from a navigation that already happened. This script
subscribes only to the Windows Phone WebBrowserControl and JScript providers, and discards all
free-form payload strings (including URLs, page text, script text, and messages). It retains
event identity, timestamps, PID, and allowlisted numeric status/error fields only.

No events in the output does not prove that the WebView emitted no error: the provider may not
report that failure class, the event can occur before subscription, or ETW may be unsupported.
#>
param(
    [string]$DevicePortalBaseUri = 'http://127.0.0.1:10080',
    [ValidateRange(10, 120)]
    [int]$CaptureSeconds = 60,
    [string]$OutputPath
)

$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($OutputPath)) {
    $stamp = [DateTime]::UtcNow.ToString('yyyyMMddTHHmmssZ')
    $OutputPath = Join-Path 'E:\amugram\Logs' "device-miniapp-webview-etw-$stamp.json"
}
$outDirectory = Split-Path -Parent $OutputPath
if ($outDirectory -and -not (Test-Path -LiteralPath $outDirectory)) {
    New-Item -ItemType Directory -Path $outDirectory -Force | Out-Null
}

$base = $DevicePortalBaseUri.TrimEnd('/')
$providerSpecs = @(
    [pscustomobject]@{
        Name = 'Microsoft-WindowsPhone-IE-WebBrowserControl-Provider'
        Guid = 'A88D74DF-2241-49FC-9D3D-2881FDAD14BB'
    },
    [pscustomobject]@{
        Name = 'Microsoft-JScript'
        Guid = '57277741-3638-4A4B-BDBA-0AC6E45DA56C'
    }
)

$providers = Invoke-RestMethod -Uri "$base/api/etw/providers" -TimeoutSec 10
$available = @($providers.Providers | ForEach-Object { ([string]$_.GUID).Trim('{}').ToLowerInvariant() })
$providerSpecs = @($providerSpecs | Where-Object { $available -contains $_.Guid.ToLowerInvariant() })
if ($providerSpecs.Count -eq 0) {
    throw 'Device Portal returned neither targeted WebBrowserControl nor JScript ETW provider.'
}

$before = Invoke-RestMethod -Uri "$base/api/resourcemanager/processes" -TimeoutSec 10
$appProcessesBefore = @($before.Processes | Where-Object { $_.ImageName -eq 'Amugram.exe' } | ForEach-Object {
    [pscustomobject]@{ ImageName = $_.ImageName; ProcessId = [int]$_.ProcessId }
})

$uriBuilder = [UriBuilder]$base
$uriBuilder.Scheme = if ($uriBuilder.Scheme -eq 'https') { 'wss' } else { 'ws' }
$uriBuilder.Path = ($uriBuilder.Path.TrimEnd('/') + '/api/etw/session/realtime')
$socket = [Net.WebSockets.ClientWebSocket]::new()
$events = [Collections.Generic.List[object]]::new()
$startedUtc = [DateTime]::UtcNow
$stoppedUtc = $null

function Send-EtwCommand {
    param([Net.WebSockets.ClientWebSocket]$Client, [string]$Text)
    $bytes = [Text.Encoding]::UTF8.GetBytes($Text)
    $segment = [ArraySegment[byte]]::new($bytes)
    $null = $Client.SendAsync($segment, [Net.WebSockets.WebSocketMessageType]::Text, $true, [Threading.CancellationToken]::None).GetAwaiter().GetResult()
}

try {
    $null = $socket.ConnectAsync($uriBuilder.Uri, [Threading.CancellationToken]::None).GetAwaiter().GetResult()
    foreach ($provider in $providerSpecs) {
        Send-EtwCommand -Client $socket -Text "provider $($provider.Guid) enable 4"
    }

    $deadline = [DateTime]::UtcNow.AddSeconds($CaptureSeconds)
    while ([DateTime]::UtcNow -lt $deadline -and $socket.State -eq [Net.WebSockets.WebSocketState]::Open) {
        $buffer = [byte[]]::new(32768)
        $message = [IO.MemoryStream]::new()
        try {
            $remaining = [Math]::Max(1, [int][Math]::Ceiling(($deadline - [DateTime]::UtcNow).TotalSeconds))
            $receiveCts = [Threading.CancellationTokenSource]::new([TimeSpan]::FromSeconds($remaining))
            try {
                do {
                    $segment = [ArraySegment[byte]]::new($buffer)
                    $result = $socket.ReceiveAsync($segment, $receiveCts.Token).GetAwaiter().GetResult()
                    if ($result.MessageType -eq [Net.WebSockets.WebSocketMessageType]::Close) { break }
                    $message.Write($buffer, 0, $result.Count)
                } while (-not $result.EndOfMessage)
            }
            finally { $receiveCts.Dispose() }

            if ($result.MessageType -eq [Net.WebSockets.WebSocketMessageType]::Close) { break }
            $payload = [Text.Encoding]::UTF8.GetString($message.ToArray()) | ConvertFrom-Json
            foreach ($event in @($payload.Events)) {
                if ($event.ProviderName -notin @($providerSpecs.Name)) { continue }
                $safe = [ordered]@{
                    Timestamp = $event.Timestamp
                    ProviderName = [string]$event.ProviderName
                    ID = $event.ID
                    TaskName = [string]$event.TaskName
                    Level = $event.Level
                }
                if ($event.PSObject.Properties.Name -contains 'PID' -and [string]$event.PID -match '^\d{1,10}$') {
                    $safe.PID = [int]$event.PID
                }
                foreach ($key in @('Status', 'StatusCode', 'ErrorCode', 'HRESULT', 'Result')) {
                    $property = $event.PSObject.Properties[$key]
                    if ($null -ne $property -and [string]$property.Value -match '^(?:-?\d{1,12}|0x[0-9a-fA-F]{1,8})$') {
                        $safe[$key] = [string]$property.Value
                    }
                }
                $events.Add([pscustomobject]$safe)
            }
        }
        catch [OperationCanceledException] {
            break
        }
        finally { $message.Dispose() }
    }
}
finally {
    $stoppedUtc = [DateTime]::UtcNow
    if ($socket.State -eq [Net.WebSockets.WebSocketState]::Open) {
        try { $null = $socket.CloseAsync([Net.WebSockets.WebSocketCloseStatus]::NormalClosure, 'capture complete', [Threading.CancellationToken]::None).GetAwaiter().GetResult() } catch { }
    }
    $socket.Dispose()
}

$after = Invoke-RestMethod -Uri "$base/api/resourcemanager/processes" -TimeoutSec 10
$appProcessesAfter = @($after.Processes | Where-Object { $_.ImageName -eq 'Amugram.exe' } | ForEach-Object {
    [pscustomobject]@{ ImageName = $_.ImageName; ProcessId = [int]$_.ProcessId }
})
$report = [ordered]@{
    CaptureStartedUtc = $startedUtc.ToString('o')
    CaptureStoppedUtc = $stoppedUtc.ToString('o')
    CaptureSecondsRequested = $CaptureSeconds
    DevicePortalBaseUri = $base
    Providers = @($providerSpecs | ForEach-Object { [pscustomobject]@{ Name = $_.Name; Guid = $_.Guid; Level = 4 } })
    AmugramProcessesBefore = $appProcessesBefore
    AmugramProcessesAfter = $appProcessesAfter
    EventCount = $events.Count
    Events = @($events)
    Staleness = 'Live ETW only. Events before CaptureStartedUtc are unavailable. Empty output does not establish that no WebView failure occurred.'
    Redaction = 'All free-form ETW payload fields were discarded; only event identity, timestamp, PID, and numeric status/error fields were retained.'
}
[IO.File]::WriteAllText($OutputPath, ($report | ConvertTo-Json -Depth 8), [Text.UTF8Encoding]::new($false))
Write-Output $OutputPath
