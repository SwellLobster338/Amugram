#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$UploadPath,
    [Parameter(Mandatory)][ValidatePattern('^[0-9A-Fa-f]{40}$')][string]$ExpectedThumbprint,
    [ValidateSet('ARM','x64')][string]$Architecture = 'ARM',
    [ValidatePattern('^\d+\.\d+\.\d+\.\d+$')][string]$ExpectedVersion,
    [string]$MiniAppRuntimeManifest,
    [string]$PythonPath
)
$ErrorActionPreference = 'Stop'
if ($MiniAppRuntimeManifest -and ($Architecture -ne 'ARM' -or !$PythonPath)) {
    throw 'Mini App runtime verification requires ARM and an explicit Python executable.'
}
. (Join-Path $PSScriptRoot 'Test-StoreBundleIdentity.ps1')
. (Join-Path $PSScriptRoot 'StoreManifestCapabilities.ps1')
$upload = (Resolve-Path -LiteralPath $UploadPath).Path
if ([IO.Path]::GetExtension($upload) -ne '.appxupload') { throw 'Expected .appxupload.' }
$zip = [IO.Compression.ZipFile]::OpenRead($upload)
$temp = Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString('N'))
try {
    $bundles = @($zip.Entries | Where-Object { $_.FullName -match '\.appxbundle$' })
    if ($bundles.Count -ne 1) { throw "Expected one appxbundle in upload, found $($bundles.Count)." }
    New-Item -ItemType Directory -Path $temp | Out-Null
    $bundle = Join-Path $temp 'submission.appxbundle'
    $inputStream = $bundles[0].Open()
    try {
        $outputStream = [IO.File]::Create($bundle)
        try { $inputStream.CopyTo($outputStream) } finally { $outputStream.Dispose() }
    } finally { $inputStream.Dispose() }
    $archive = [IO.Compression.ZipFile]::OpenRead($bundle)
    try {
        $entry = $archive.GetEntry('AppxMetadata/AppxBundleManifest.xml')
        if (!$entry) { throw 'Missing bundle manifest.' }
        $reader = [IO.StreamReader]::new($entry.Open())
        try { $xml = [xml]$reader.ReadToEnd() } finally { $reader.Dispose() }
        $identity = $xml.SelectSingleNode('/*[local-name()="Bundle"]/*[local-name()="Identity"]')
        if ($identity.Name -cne 'SwellLobster338.Amugram' -or
            $identity.Publisher -cne 'CN=4F72C39A-75BB-430D-AFB6-5D3D3BCA4C02') {
            throw 'Unexpected Store bundle identity.'
        }
        $apps = @($xml.SelectNodes('//*[local-name()="Package"]') | Where-Object { $_.Type -eq 'application' -and $_.Architecture -eq $Architecture })
        if ($apps.Count -ne 1) { throw "Expected one $Architecture application package." }
        $payloadName = $apps[0].GetAttribute('FileName')
        $payload = $archive.GetEntry($payloadName)
        if (!$payload) { throw 'Declared application payload is missing.' }
        $memory = [IO.MemoryStream]::new()
        $stream = $payload.Open()
        try { $stream.CopyTo($memory) } finally { $stream.Dispose() }
        $memory.Position = 0
        $inner = [IO.Compression.ZipArchive]::new($memory, [IO.Compression.ZipArchiveMode]::Read)
        try {
            $manifest = $inner.GetEntry('AppxManifest.xml')
            if (!$manifest) { throw 'Missing application manifest.' }
            $reader = [IO.StreamReader]::new($manifest.Open())
            try { $appXml = [xml]$reader.ReadToEnd() } finally { $reader.Dispose() }
            Assert-StoreBundleIdentity $xml $appXml $Architecture
            Assert-StoreManifestCapabilities $appXml
            if ($ExpectedVersion -and $identity.GetAttribute('Version') -cne $ExpectedVersion) {
                throw "Expected Store version $ExpectedVersion, found $($identity.GetAttribute('Version'))."
            }
            # AppX resolves unqualified manifest image paths to scale-qualified
            # PNGs. Check the actual application payload, including PNG magic,
            # so a valid manifest cannot refer to an omitted logo or splash.
            $images = @($appXml.SelectNodes('//*[local-name()="Properties"]/*[local-name()="Logo"]') | ForEach-Object InnerText)
            $images += @($appXml.SelectNodes('//@*') | Where-Object { $_.LocalName -match '(Logo|Image)$' } | ForEach-Object Value)
            if (!$images.Count) { throw 'No manifest image references found.' }
            foreach ($image in $images | Select-Object -Unique) {
                $normalized = $image.Replace('\','/')
                if ($normalized -notmatch '\.png$') { throw "Unexpected manifest image: $image" }
                $stem = [regex]::Escape($normalized.Substring(0, $normalized.Length - 4))
                $matches = @($inner.Entries | Where-Object { $_.FullName -match ('^' + $stem + '(?:[._][^/]*)?\.png$') })
                if (!$matches.Count) { throw "Missing packaged manifest image: $image" }
                foreach ($match in $matches) {
                    $imageStream = $match.Open()
                    try {
                        $signature = [byte[]]::new(8)
                        if ($imageStream.Read($signature, 0, 8) -ne 8 -or
                            [Convert]::ToHexString($signature) -cne '89504E470D0A1A0A') {
                            throw "Invalid packaged PNG: $($match.FullName)"
                        }
                    } finally { $imageStream.Dispose() }
                }
            }
        } finally { $inner.Dispose(); $memory.Dispose() }
    } finally { $archive.Dispose() }
    # StoreUpload may deliberately leave the upload bundle unsigned because
    # Partner Center applies Microsoft's signature after ingestion. Validate a
    # developer signature when present; otherwise validate the Store payload's
    # full block map and identity below.
    $bundleArchive = [IO.Compression.ZipFile]::OpenRead($bundle)
    try { $hasSignature = $null -ne $bundleArchive.GetEntry('AppxSignature.p7x') }
    finally { $bundleArchive.Dispose() }
    if ($hasSignature) {
        & (Join-Path $PSScriptRoot 'Test-PackageSignature.ps1') -Release -BundlePath $bundle -ExpectedThumbprint $ExpectedThumbprint -Architecture $Architecture -SkipInstallerCertificateCheck
    }
    & (Join-Path $PSScriptRoot 'Test-AppxBlockMapIntegrity.ps1') -BundlePath $bundle -Architecture $Architecture
    if ($MiniAppRuntimeManifest) {
        $verifier = Join-Path $PSScriptRoot 'venetium-miniapp/verify_runtime_bundle.py'
        & $PythonPath $verifier $bundle $MiniAppRuntimeManifest --require-host-activation --require-release-engine
        if ($LASTEXITCODE -ne 0) { throw 'Packaged Mini App runtime verification failed.' }
    }
    $signatureState = if ($hasSignature) { 'developer signature verified' } else { 'unsigned for Store-side signing' }
    Write-Output "PASS: Store upload identity, $Architecture bundle, $signatureState and block maps: $upload"
} finally {
    $zip.Dispose()
    if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Recurse -Force }
}
