#requires -Version 7.2
[CmdletBinding()]
param([Parameter(Mandatory)][string]$MediaDirectory)
$ErrorActionPreference = 'Stop'
$dir = (Resolve-Path -LiteralPath $MediaDirectory).Path
$manifest = Get-Content -LiteralPath (Join-Path $dir 'media-inputs-x64.json') -Raw | ConvertFrom-Json
$required = @('avcodec.lib','avformat.lib','avutil.lib','swscale.lib','swresample.lib','chromium-zlib.lib')
if (@($manifest).Count -ne $required.Count) { throw 'Invalid x64 media manifest count.' }
foreach ($name in $required) {
    $entries = @($manifest | Where-Object Name -CEQ $name)
    if ($entries.Count -ne 1 -or $entries[0].SHA256 -notmatch '^[0-9A-Fa-f]{64}$') { throw "Invalid media entry: $name" }
    $file = Join-Path $dir $name
    if (!(Test-Path -LiteralPath $file -PathType Leaf) -or (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ine $entries[0].SHA256) {
        throw "x64 media input hash mismatch: $name"
    }
    $stream = [IO.File]::OpenRead($file)
    try {
        $header = [byte[]]::new(8)
        if ($stream.Read($header,0,8) -ne 8 -or [Text.Encoding]::ASCII.GetString($header) -ne "!<arch>`n") { throw "Invalid COFF archive: $name" }
    } finally { $stream.Dispose() }
}
'PASS: six pinned x64 media archives validated.'
