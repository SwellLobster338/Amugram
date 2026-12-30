param([Parameter(Mandatory)][string]$Baseline, [Parameter(Mandatory)][string]$Candidate)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
function Read-NativeHashes([string]$Path) {
    $bundle = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Path))
    try {
        $main = $bundle.Entries | Where-Object {$_.Name -match '_[Aa][Rr][Mm](?:_.*)?\.appx$'} | Select-Object -First 1
        if (!$main) { throw "ARM appx not found: $Path" }
        $entryStream = $main.Open()
        $memory = [IO.MemoryStream]::new()
        try { $entryStream.CopyTo($memory) } finally { $entryStream.Dispose() }
        $memory.Position = 0
        $package = [IO.Compression.ZipArchive]::new($memory, [IO.Compression.ZipArchiveMode]::Read)
        try {
            $hashes = @{}
            foreach ($entry in $package.Entries) {
                if ($entry.Name -notmatch '(?i)^(Amugram\.Native.*|Unigram\.Native.*|Telegram\.Native\.Calls|Telegram\.Td.*|lib.*|av.*|sw.*|RLottie|zlib1|e_sqlite3|ucrtbased)\.dll$') { continue }
                $stream = $entry.Open(); $sha = [Security.Cryptography.SHA256]::Create()
                try { $hashes[$entry.FullName] = [Convert]::ToHexString($sha.ComputeHash($stream)) }
                finally { $stream.Dispose(); $sha.Dispose() }
            }
            if ($hashes.Count -eq 0) { throw 'Native libraries not found' }
            return $hashes
        } finally { $package.Dispose(); $memory.Dispose() }
    } finally { $bundle.Dispose() }
}
$previous = Read-NativeHashes $Baseline
$next = Read-NativeHashes $Candidate
foreach ($name in $previous.Keys) {
    if (!$next.ContainsKey($name) -or $previous[$name] -ne $next[$name]) { throw "Native binary changed: $name" }
}
foreach ($name in $next.Keys) { if (!$previous.ContainsKey($name)) { throw "Additional native binary: $name" } }
$previous.Keys | Sort-Object | ForEach-Object { "UNCHANGED: $_" }
"PASS: $($previous.Count) native library SHA256 hashes match."
