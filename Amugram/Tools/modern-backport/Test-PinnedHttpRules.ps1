$ErrorActionPreference = 'Stop'
$types = Add-Type -PassThru -Path (Join-Path $PSScriptRoot '../../Amugram/Common/PinnedHttpRules.cs')
$type = $types | Where-Object FullName -eq 'Amugram.Common.PinnedHttpRules'
$flags = [Reflection.BindingFlags]'Static,NonPublic'
$ip = $type.GetMethod('IsPublicIPv4', $flags)
$parse = $type.GetMethod('ParseLength', $flags)
$dns = $type.GetMethod('IsDnsName', $flags)
foreach ($value in @('8.8.8.8','1.1.1.1')) {
    if (-not $ip.Invoke($null, @($value))) { throw "Rejected public address $value" }
}
foreach ($value in @('127.0.0.1','10.1.2.3','169.254.1.1','172.16.0.1','192.168.1.1','100.64.0.1','198.51.100.1','203.0.113.1','224.0.0.1','::1','127.1','0177.0.0.1')) {
    if ($ip.Invoke($null, @($value))) { throw "Accepted unsafe address $value" }
}
foreach ($value in @('localhost','127.0.0.1','foo.local',('evil.example' + [char]13 + [char]10 + 'Host: x'),'a..b')) {
    if ($dns.Invoke($null, @($value))) { throw 'Accepted unsafe hostname' }
}
if (-not $dns.Invoke($null, @('media.example.com'))) { throw 'Valid hostname rejected' }
$n = [string]([char]13) + [char]10
$valid = @('HTTP/1.1 200 OK','Content-Length: 42','Content-Type: image/png','','') -join $n
$argsList = @($valid, $null)
if ($parse.Invoke($null, $argsList) -ne 42 -or $argsList[1] -ne 'image/png') { throw 'Valid header rejected' }
foreach ($lines in @(
    ,@('HTTP/1.1 302 Found','Content-Length: 42','Content-Type: image/png','','')
    ,@('HTTP/1.1 200 OK','Transfer-Encoding: chunked','Content-Length: 42','Content-Type: image/png','','')
    ,@('HTTP/1.1 200 OK','Content-Encoding: gzip','Content-Length: 42','Content-Type: image/png','','')
    ,@('HTTP/1.1 200 OK','Content-Length: 42','Content-Length: 43','Content-Type: image/png','','')
    ,@('HTTP/1.1 200 OK','Content-Length: 999999999','Content-Type: image/png','','')
    ,@('HTTP/1.1 200 OK','Content-Type: image/png','','')
    ,@('HTTP/1.1 200 OK','Content-Length: 42','Content-Type: text/html','','')
)) {
    $rejected = $false
    try { $null = $parse.Invoke($null, @(($lines -join $n), $null)) } catch { $rejected = $true }
    if (-not $rejected) { throw 'Unsafe header accepted' }
}
'Pinned HTTP parser and address tests passed'