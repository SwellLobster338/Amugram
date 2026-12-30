[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$SourceBundle,
    [Parameter(Mandatory=$true)][version]$TargetVersion,
    [Parameter(Mandatory=$true)][string]$OutputDirectory,
    [string]$CertificateThumbprint = '5EE5A43634EBAE8CF618EEE0392D25B9853717F1',
    [string]$SdkBin = 'C:/Program Files (x86)/Windows Kits/10/bin/10.0.18362.0/x86'
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$source = (Resolve-Path -LiteralPath $SourceBundle).Path
$output = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $output) { throw 'Diagnostic output must be a new directory.' }
if ($TargetVersion.Build -ne 6229 -or $TargetVersion.Major -ne 26 -or $TargetVersion.Minor -ne 12 -or $TargetVersion.Revision -lt 1 -or $TargetVersion.Revision -gt 65535) {
    throw 'Supply an explicitly coordinated version within 26.12.6229.'
}
$makeappx = Join-Path $SdkBin 'makeappx.exe'
$signtool = Join-Path $SdkBin 'signtool.exe'
foreach ($tool in @($makeappx,$signtool)) {
    if (!(Test-Path -LiteralPath $tool -PathType Leaf)) { throw "Missing SDK tool $tool" }
}
$cert = Get-ChildItem Cert:/CurrentUser/My,Cert:/LocalMachine/My -ErrorAction SilentlyContinue |
    Where-Object { $_.Thumbprint -eq $CertificateThumbprint -and $_.HasPrivateKey -and $_.Subject -ceq 'CN=SwellLobster338' } |
    Select-Object -First 1
if (!$cert) { throw 'The expected local signing certificate with private key is unavailable.' }
$machineStore = $cert.PSPath -match 'LocalMachine'
$beforeHash = (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash
$archive = [IO.Compression.ZipFile]::OpenRead($source)
try {
    $entry = $archive.GetEntry('AppxMetadata/AppxBundleManifest.xml')
    if (!$entry) { throw 'Source is not an APPX bundle.' }
    $reader = [IO.StreamReader]::new($entry.Open())
    try { [xml]$manifest = $reader.ReadToEnd() } finally { $reader.Dispose() }
    $identity = $manifest.DocumentElement.SelectSingleNode("*[local-name()='Identity']")
    if ($identity.GetAttribute('Name') -cne 'SwellLobster338.Amugram' -or $identity.GetAttribute('Publisher') -cne 'CN=SwellLobster338') {
        throw 'Source identity differs from the installed local test identity.'
    }
    $oldVersion = [version]($identity.GetAttribute('Version'))
    if ($TargetVersion -le $oldVersion) { throw 'Diagnostic version must be higher than the source version.' }
} finally { $archive.Dispose() }

New-Item -ItemType Directory -Path $output | Out-Null
$work = New-Item -ItemType Directory -Path (Join-Path $output 'work')
$inner = New-Item -ItemType Directory -Path (Join-Path $output 'packages')
$log = Join-Path $output 'repack.log'
function Invoke-DiagnosticTool([string]$Tool, [string[]]$Arguments) {
    & $Tool @Arguments *>> $log
    if ($LASTEXITCODE -ne 0) { throw "Diagnostic packaging failed. See $log" }
}
function Sign-DiagnosticFile([string]$Path) {
    $signArgs = @('sign','/fd','SHA256','/sha1',$CertificateThumbprint,'/s','My')
    if ($machineStore) { $signArgs += '/sm' }
    $signArgs += $Path
    Invoke-DiagnosticTool $signtool $signArgs
}
function Get-DiagnosticPayloadHashes([string]$Directory) {
    $hashes = @{}
    foreach ($file in Get-ChildItem -LiteralPath $Directory -Recurse -File) {
        $relative = $file.FullName.Substring($Directory.Length).TrimStart([char]92,[char]47).Replace([char]92,[char]47)
        # SignTool recreates the code-integrity catalog. Every executable,
        # DLL and resource remains subject to byte-for-byte comparison.
        if ($relative -in @('AppxManifest.xml','AppxSignature.p7x','AppxBlockMap.xml','[Content_Types].xml','AppxMetadata/CodeIntegrity.cat')) { continue }
        $hashes[$relative] = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
    }
    return $hashes
}
$report = [ordered]@{
    DiagnosticOnly = $true
    SourceBundle = $source
    SourceVersion = $oldVersion.ToString()
    TargetVersion = $TargetVersion.ToString()
    SourceSha256 = $beforeHash
    Identity = 'SwellLobster338.Amugram'
    Publisher = 'CN=SwellLobster338'
    RegeneratedSigningFiles = @('AppxSignature.p7x','AppxBlockMap.xml','[Content_Types].xml','AppxMetadata/CodeIntegrity.cat')
    Packages = @()
}
Invoke-DiagnosticTool $makeappx @('unbundle','/p',$source,'/d',$work.FullName)
$packages = @(Get-ChildItem -LiteralPath $work.FullName -Filter '*.appx' -File)
if ($packages.Count -eq 0) { throw 'The source bundle contains no packages.' }
foreach ($package in $packages) {
    $unpack = Join-Path $work.FullName ($package.BaseName + '-content')
    Invoke-DiagnosticTool $makeappx @('unpack','/p',$package.FullName,'/d',$unpack)
    $hashes = Get-DiagnosticPayloadHashes $unpack
    $appManifest = Join-Path $unpack 'AppxManifest.xml'
    [xml]$app = [IO.File]::ReadAllText($appManifest)
    $appIdentity = $app.DocumentElement.SelectSingleNode("*[local-name()='Identity']")
    if ($appIdentity.GetAttribute('Name') -cne $identity.GetAttribute('Name') -or $appIdentity.GetAttribute('Publisher') -cne $identity.GetAttribute('Publisher') -or [version]($appIdentity.GetAttribute('Version')) -ne $oldVersion) {
        throw "Unexpected source package identity $($package.Name)"
    }
    $appIdentity.SetAttribute('Version',$TargetVersion.ToString())
    $app.Save($appManifest)
    foreach ($footprint in @('AppxSignature.p7x','AppxBlockMap.xml','[Content_Types].xml')) {
        $file = Join-Path $unpack $footprint
        if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file }
    }
    $repacked = Join-Path $inner.FullName $package.Name
    Invoke-DiagnosticTool $makeappx @('pack','/d',$unpack,'/p',$repacked)
    Sign-DiagnosticFile $repacked
    $verifyDir = Join-Path $work.FullName ($package.BaseName + '-verify')
    Invoke-DiagnosticTool $makeappx @('unpack','/p',$repacked,'/d',$verifyDir)
    $verified = Get-DiagnosticPayloadHashes $verifyDir
    if ($verified.Count -ne $hashes.Count) { throw "Changed payload file count $($package.Name)" }
    foreach ($name in $hashes.Keys) {
        if (!$verified.ContainsKey($name) -or $verified[$name] -cne $hashes[$name]) {
            throw "Changed diagnostic payload $($package.Name)/$name"
        }
    }
    $report.Packages += [ordered]@{ Name=$package.Name; UnchangedPayloadFiles=$hashes.Count }
}
$bundle = Join-Path $output ("Amugram_"+$TargetVersion.ToString()+"_arm.appxbundle")
Invoke-DiagnosticTool $makeappx @('bundle','/bv',$TargetVersion.ToString(),'/d',$inner.FullName,'/p',$bundle)
Sign-DiagnosticFile $bundle
Export-Certificate -Cert $cert -FilePath (Join-Path $output 'Amugram-diagnostic.cer') | Out-Null
& (Join-Path $PSScriptRoot 'Test-PackageSignature.ps1') -BundlePath $bundle -ExpectedThumbprint $CertificateThumbprint
& py -3 (Join-Path $PSScriptRoot 'verify_miniapp_baseline_diagnostic.py') $source $bundle $TargetVersion.ToString()
if ($LASTEXITCODE -ne 0) { throw 'Diagnostic payload verification failed.' }
if ((Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash -cne $beforeHash) { throw 'Source bundle changed during the experiment.' }
$report.Bundle = $bundle
$report.BundleSha256 = (Get-FileHash -LiteralPath $bundle -Algorithm SHA256).Hash
$report | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $output 'diagnostic-provenance.json') -Encoding UTF8
Write-Output "Diagnostic package created. Original binaries and resources verified unchanged. Signing metadata, including the code-integrity catalog, was regenerated. $bundle"
Write-Output 'This command does not install the package, update version counters, or modify source files.'
