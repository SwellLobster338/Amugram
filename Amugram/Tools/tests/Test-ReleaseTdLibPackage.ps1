param(
    [string]$PackagePath,
    [string]$RetailTdLibPath = (Join-Path $env:LOCALAPPDATA 'Microsoft SDKs\UAP\v0.8.0.0\ExtensionSDKs\Telegram.Td.UWP\1.0\Redist\Retail\ARM\Telegram.Td.dll')
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($PackagePath)) {
    $output = Join-Path $PSScriptRoot '../../Amugram/bin/ARM/ReleaseAmugram'
    $PackagePath = Get-ChildItem -LiteralPath $output -Filter '*_ARM.appx' |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1 -ExpandProperty FullName
}
if (-not (Test-Path -LiteralPath $PackagePath)) { throw "ARM appx not found: $PackagePath" }
if (-not (Test-Path -LiteralPath $RetailTdLibPath)) { throw "Retail TDLib not found: $RetailTdLibPath" }

Add-Type -AssemblyName System.IO.Compression.FileSystem
$package = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $PackagePath))
try {
    $tdlib = $package.GetEntry('Telegram.Td.dll')
    if (-not $tdlib) { throw 'ARM appx does not contain Telegram.Td.dll.' }
    $retail = Get-Item -LiteralPath $RetailTdLibPath
    if ($tdlib.Length -ne $retail.Length) {
        throw "Packaged TDLib is $($tdlib.Length) bytes; Retail SDK is $($retail.Length) bytes."
    }

    $stream = $tdlib.Open()
    $sha = [Security.Cryptography.SHA256]::Create()
    try { $packageHash = [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-', '') }
    finally { $stream.Dispose(); $sha.Dispose() }
    $retailHash = (Get-FileHash -LiteralPath $RetailTdLibPath -Algorithm SHA256).Hash
    if ($packageHash -ne $retailHash) {
        throw 'Packaged Telegram.Td.dll does not match the Retail ARM SDK binary.'
    }
    if (-not $package.GetEntry('zlib1.dll')) {
        throw 'Retail TDLib dependency zlib1.dll is missing from the ARM appx.'
    }

    "PASS: $PackagePath contains the exact Retail ARM Telegram.Td.dll ($($tdlib.Length) bytes, SHA-256 $packageHash) and zlib1.dll."
}
finally { $package.Dispose() }
