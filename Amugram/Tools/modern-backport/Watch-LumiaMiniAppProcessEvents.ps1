#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][int]$ProcessId,
    [Parameter(Mandatory)][string]$OutputPath,
    [string]$Portal = 'http://127.0.0.1:10080',
    [ValidateRange(10,300)][int]$Seconds = 90
)
$ErrorActionPreference = 'Stop'
if ($ProcessId -le 0 -or (Test-Path -LiteralPath $OutputPath)) {
    throw 'A positive process ID and a new output file are required.'
}
$socket = [Net.WebSockets.ClientWebSocket]::new()
$cancel = [Threading.CancellationTokenSource]::new()
$uri = [Uri]($Portal.TrimEnd('/') -replace '^http', 'ws')
$uri = [Uri]::new($uri.AbsoluteUri.TrimEnd('/') + '/api/etw/session/realtime')
$providers = @('22fb2cd6-0e7b-422b-a0c7-2fad1fd0e716', 'f1ef270a-0d32-4352-ba52-dbab41e1d859',
    'ad8aa069-a01b-40a0-ba40-948d1d8dedc5', 'abce23e7-de45-4366-8631-84fa6c525952',
    'eb65a492-86c0-406a-bace-9912d595bd69', '98e0765d-8c42-44a3-a57b-760d7f93225a',
    'aea0cb35-420e-43c4-8967-e53514ee1586', '531a35ab-63ce-4bcf-aa98-f88c7a89e455',
    '9988748e-c2e8-4054-85f6-0c3e1cad2470', '91f5fb12-fdea-4095-85d5-614b495cd9de')
function ConvertTo-LumiaEtwNumber($Value) {
    if ($null -eq $Value -or $Value -is [array] -or $Value -is [System.Collections.IDictionary]) { return $null }
    $text = [string]$Value
    try {
        if ($text -match '^0[xX][0-9a-fA-F]{1,8}$') { return [long][Convert]::ToUInt32($text.Substring(2), 16) }
        if ($text -notmatch '^-?[0-9]{1,10}$') { return $null }
        $number = [long]::Parse($text, [Globalization.CultureInfo]::InvariantCulture)
        if ($number -lt -2147483648L -or $number -gt 4294967295L) { return $null }
        return $number
    } catch { return $null }
}

function ConvertTo-LumiaProcessEvent($Event, [int]$TargetId) {
    # Never export arbitrary ETW payload fields or strings.
    $provider = $null
    foreach ($value in @($Event.ProviderName, $Event.ProviderId, $Event.ProviderGuid)) {
        $key = ([string]$value).Trim('{}').ToLowerInvariant()
        switch ($key) {
            'microsoft-windows-kernel-process' { $provider = 'Kernel-Process' }
            '22fb2cd6-0e7b-422b-a0c7-2fad1fd0e716' { $provider = 'Kernel-Process' }
            'microsoft-windows-appmodel-runtime' { $provider = 'AppModel-Runtime' }
            'f1ef270a-0d32-4352-ba52-dbab41e1d859' { $provider = 'AppModel-Runtime' }
            'microsoft-windows-wer-diag' { $provider = 'WER-Diag' }
            'ad8aa069-a01b-40a0-ba40-948d1d8dedc5' { $provider = 'WER-Diag' }
            'microsoft-windows-wer-systemerrorreporting' { $provider = 'SystemErrorReporting' }
            'microsoft-windows-systemerrorreporting' { $provider = 'SystemErrorReporting' }
            'abce23e7-de45-4366-8631-84fa6c525952' { $provider = 'SystemErrorReporting' }
            'microsoft-windows-appmodel-exec' { $provider = 'AppModel-Exec' }
            'eb65a492-86c0-406a-bace-9912d595bd69' { $provider = 'AppModel-Exec' }
            'microsoft-windows-apphost' { $provider = 'AppHost' }
            '98e0765d-8c42-44a3-a57b-760d7f93225a' { $provider = 'AppHost' }
            'microsoft-windows-appmodel-core' { $provider = 'Phone-AppModelCore' }
            'aea0cb35-420e-43c4-8967-e53514ee1586' { $provider = 'Phone-AppModelCore' }
            'microsoft-windows-xaml' { $provider = 'XAML' }
            '531a35ab-63ce-4bcf-aa98-f88c7a89e455' { $provider = 'XAML' }
            '9988748e-c2e8-4054-85f6-0c3e1cad2470' { $provider = 'ResourceExhaustion-Detector' }
            '91f5fb12-fdea-4095-85d5-614b495cd9de' { $provider = 'ResourceExhaustion-Resolver' }
        }
        if ($provider) { break }
    }
    if (!$provider) { return }
    $id = ConvertTo-LumiaEtwNumber $Event.ID
    if ($null -eq $id -or $id -lt 0 -or $id -gt 65535) { return }
    if ($provider -eq 'Kernel-Process' -and $id -notin @(1,2)) { return }
    # The ETW header can identify the reporting service. Prefer payload target IDs.
    $sources = @($Event.EventData, $Event.Payload, $Event)
    $target = $null
    foreach ($name in @('TargetProcessId','FaultingProcessId','ProcessId','PID')) {
        foreach ($source in $sources) {
            if (!$source -or $source -is [string] -or $source -is [array]) { continue }
            $number = ConvertTo-LumiaEtwNumber $source.$name
            if ($null -ne $number -and $number -gt 0) { $target = $number; break }
        }
        if ($null -ne $target) { break }
    }
    if ($target -ne $TargetId) { return }
    $codes = @{}
    foreach ($name in @('ExitStatus','ExitCode','Status','ExceptionCode','ExceptionStatus','ErrorCode','HResult',
                        'Reason','ReasonCode','TerminationReason','ExitReason')) {
        foreach ($source in $sources) {
            if (!$source -or $source -is [string] -or $source -is [array]) { continue }
            $number = ConvertTo-LumiaEtwNumber $source.$name
            if ($null -ne $number) { $codes[$name] = $number; break }
        }
    }
    [pscustomobject]@{
        Utc=[DateTime]::UtcNow.ToString('o'); Provider=$provider; Id=[int]$id; ProcessId=$TargetId
        ExitStatus=$codes.ExitStatus; ExitCode=$codes.ExitCode; Status=$codes.Status
        ExceptionCode=$codes.ExceptionCode; ExceptionStatus=$codes.ExceptionStatus
        ErrorCode=$codes.ErrorCode; HResult=$codes.HResult
        Reason=$codes.Reason; ReasonCode=$codes.ReasonCode
        TerminationReason=$codes.TerminationReason; ExitReason=$codes.ExitReason
    }
}
function Send-ProviderCommand([string]$command) {
    $bytes = [Text.Encoding]::UTF8.GetBytes($command)
    $socket.SendAsync([ArraySegment[byte]]::new($bytes), [Net.WebSockets.WebSocketMessageType]::Text,
        $true, $cancel.Token).GetAwaiter().GetResult()
}
try {
    $cancel.CancelAfter([TimeSpan]::FromSeconds($Seconds + 15))
    $socket.ConnectAsync($uri, $cancel.Token).GetAwaiter().GetResult()
    foreach ($provider in $providers) { Send-ProviderCommand "provider $provider enable 4" }
    $deadline = [DateTime]::UtcNow.AddSeconds($Seconds)
    $buffer = [byte[]]::new(65536)
    $message = [IO.MemoryStream]::new()
    $receive = $socket.ReceiveAsync([ArraySegment[byte]]::new($buffer), $cancel.Token)
    while ([DateTime]::UtcNow -lt $deadline -and $socket.State -eq 'Open') {
        if (!$receive.Wait(1000)) { continue }
        $part = $receive.GetAwaiter().GetResult()
        if ($part.MessageType -eq [Net.WebSockets.WebSocketMessageType]::Close) { break }
        $message.Write($buffer, 0, $part.Count)
        if ($message.Length -gt 1048576) { throw 'ETW message exceeded the bounded buffer.' }
        if ($part.EndOfMessage) {
            $json = [Text.Encoding]::UTF8.GetString($message.ToArray())
            $message.SetLength(0)
            try { $batch = $json | ConvertFrom-Json -Depth 8 } catch { $batch = $null }
            foreach ($event in $batch.Events) {
                $row = ConvertTo-LumiaProcessEvent $event $ProcessId
                if ($null -ne $row) {
                    $row | Export-Csv -LiteralPath $OutputPath -Append -NoTypeInformation -Encoding utf8
                }
            }
        }
        $receive = $socket.ReceiveAsync([ArraySegment[byte]]::new($buffer), $cancel.Token)
    }
    foreach ($provider in $providers) { Send-ProviderCommand "provider $provider disable" }
} finally {
    $cancel.Cancel()
    $socket.Dispose()
    $cancel.Dispose()
    if ($message) { $message.Dispose() }
}
