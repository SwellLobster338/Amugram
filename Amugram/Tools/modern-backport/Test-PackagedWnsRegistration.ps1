#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PackagePath,
    [ValidateSet('ARM','x64')][string]$Architecture = 'ARM'
)
$ErrorActionPreference = 'Stop'
$path = (Resolve-Path -LiteralPath $PackagePath).Path
$temp = Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString('N'))
function Copy-ZipEntry([IO.Compression.ZipArchiveEntry]$Entry,[string]$Destination) {
    $source = $Entry.Open()
    try {
        $target = [IO.File]::Create($Destination)
        try { $source.CopyTo($target) } finally { $target.Dispose() }
    } finally { $source.Dispose() }
}
function Read-ZipXml([IO.Compression.ZipArchive]$Archive,[string]$Name) {
    $entry = $Archive.GetEntry($Name)
    if (!$entry) { throw "Missing $Name" }
    $reader = [IO.StreamReader]::new($entry.Open())
    try { return [xml]$reader.ReadToEnd() } finally { $reader.Dispose() }
}
try {
    [IO.Directory]::CreateDirectory($temp) | Out-Null
    if ([IO.Path]::GetExtension($path) -eq '.appxupload') {
        $upload = [IO.Compression.ZipFile]::OpenRead($path)
        try {
            $entries = @($upload.Entries | Where-Object FullName -match '\.appxbundle$')
            if ($entries.Count -ne 1) { throw 'Expected one bundle in upload.' }
            $path = Join-Path $temp 'bundle.appxbundle'
            Copy-ZipEntry $entries[0] $path
        } finally { $upload.Dispose() }
    } elseif ([IO.Path]::GetExtension($path) -ne '.appxbundle') {
        throw 'Expected .appxupload or .appxbundle.'
    }
    $bundle = [IO.Compression.ZipFile]::OpenRead($path)
    try {
        $manifest = Read-ZipXml $bundle 'AppxMetadata/AppxBundleManifest.xml'
        $identity = $manifest.SelectSingleNode('/*[local-name()="Bundle"]/*[local-name()="Identity"]')
        $apps = @($manifest.SelectNodes('//*[local-name()="Package"]') | Where-Object {
            $_.Type -eq 'application' -and $_.Architecture -eq $Architecture
        })
        if (!$identity -or $apps.Count -ne 1) { throw "Expected one $Architecture application." }
        $entry = $bundle.GetEntry($apps[0].FileName)
        if (!$entry) { throw 'Application payload missing.' }
        $appPath = Join-Path $temp 'application.appx'
        Copy-ZipEntry $entry $appPath
    } finally { $bundle.Dispose() }
    $app = [IO.Compression.ZipFile]::OpenRead($appPath)
    try {
        $manifest = Read-ZipXml $app 'AppxManifest.xml'
        $appIdentity = $manifest.SelectSingleNode('/*[local-name()="Package"]/*[local-name()="Identity"]')
        if (!$appIdentity -or $appIdentity.Name -cne $identity.Name -or
            $appIdentity.Publisher -cne $identity.Publisher -or $appIdentity.ProcessorArchitecture -ne $Architecture) {
            throw 'Application identity or architecture differs from bundle.'
        }
        $tasks = @($manifest.SelectNodes('/*[local-name()="Package"]/*[local-name()="Applications"]/*[local-name()="Application"]/*[local-name()="Extensions"]/*[local-name()="Extension"]') |
            Where-Object { $_.Category -eq 'windows.backgroundTasks' -and
                $_.SelectSingleNode('./*[local-name()="BackgroundTasks"]/*[local-name()="Task"][@Type="pushNotification"]') })
        if ($tasks.Count -ne 0) {
            throw 'Unexpected out-of-process push declaration. Amugram registers an in-process push task.'
        }
        if (!$manifest.SelectSingleNode('/*[local-name()="Package"]/*[local-name()="Capabilities"]/*[local-name()="Capability"][@Name="internetClient"]')) {
            throw 'internetClient capability missing.'
        }
        $native = @($app.Entries | Where-Object { $_.FullName.Replace('\','/').Split('/')[-1] -eq 'Telegram.Td.dll' })
        if ($native.Count -ne 1) { throw 'TDLib runtime missing or ambiguous.' }
    } finally { $app.Dispose() }
    Write-Output "PASS: $Architecture package has the WNS network capability and TDLib runtime, with no out-of-process push declaration. In-process registration and delivery require device verification."
} finally {
    if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Recurse -Force }
}
