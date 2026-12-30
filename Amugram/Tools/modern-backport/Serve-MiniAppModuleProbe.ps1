param(
    [string]$ListenAddress = '0.0.0.0',
    [ValidateRange(1, 65535)]
    [int]$Port = 8765
)

$ErrorActionPreference = 'Stop'
$pagePath = Join-Path $PSScriptRoot 'MiniAppModuleProbe.html'
if (-not (Test-Path -LiteralPath $pagePath -PathType Leaf)) {
    throw "Mini App module probe not found: $pagePath"
}
$pageBytes = [IO.File]::ReadAllBytes($pagePath)
$listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Parse($ListenAddress), $Port)
try {
    $listener.Start()
    Write-Output "Serving the local probe at http://<PC-IPv4>:$Port/"
    Write-Output 'Press Ctrl+C to stop this server.'
    while ($true) {
        $client = $listener.AcceptTcpClient()
        try {
            $stream = $client.GetStream()
            $reader = [IO.StreamReader]::new($stream, [Text.Encoding]::ASCII, $false, 1024, $true)
            try {
                $requestLine = $reader.ReadLine()
                while ($null -ne ($header = $reader.ReadLine()) -and $header.Length -gt 0) { }
            }
            finally { $reader.Dispose() }

            $status = '200 OK'
            $body = $pageBytes
            $contentType = 'text/html; charset=utf-8'
            if ($requestLine -notmatch '^GET (?:/|/MiniAppModuleProbe\.html)(?:\?[^ ]*)? HTTP/1\.[01]$') {
                $status = '404 Not Found'
                $body = [Text.Encoding]::UTF8.GetBytes('Not found')
                $contentType = 'text/plain; charset=utf-8'
            }
            $headers = [Text.Encoding]::ASCII.GetBytes("HTTP/1.1 $status`r`nContent-Type: $contentType`r`nContent-Length: $($body.Length)`r`nCache-Control: no-store`r`nConnection: close`r`n`r`n")
            try {
                $stream.Write($headers, 0, $headers.Length)
                $stream.Write($body, 0, $body.Length)
                $stream.Flush()
                Write-Output ("Served probe request: {0}" -f $status)
            }
            catch [System.IO.IOException] {
                Write-Output 'Probe client disconnected before the response was fully written.'
            }
        }
        finally { $client.Dispose() }
    }
}
finally { $listener.Stop() }
