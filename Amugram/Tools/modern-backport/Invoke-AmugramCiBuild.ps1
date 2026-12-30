#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('ARM','x64')][string]$Architecture,
    [Parameter(Mandatory)][string]$MSBuildPath,
    [Parameter(Mandatory)][string]$NativeInputRoot,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [Parameter(Mandatory)][ValidatePattern('^10[.]0[.][0-9]+[.]0$')][string]$WindowsSdkVersion,
    [Parameter(Mandatory)][string]$WebRtcSource,
    [string]$WebRtcOverlay,
    [string]$WebRtcOutputDirectory,
    [string]$VenetiumRuntimeDir,
    [string]$VenetiumRuntimeManifest,
    [string]$PythonPath,
    [string]$RepositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $RepositoryRoot).Path
$inputs = (Resolve-Path -LiteralPath $NativeInputRoot).Path
if (Test-Path -LiteralPath $OutputDirectory) { throw 'CI output directory must be new.' }
if (!(Test-Path -LiteralPath $MSBuildPath -PathType Leaf)) { throw 'MSBuild missing.' }
# A clean checkout has no project.assets.json or packages.config outputs.
# Restore here as well as in hosted workflows so local CI runs are reproducible.
$solution = Join-Path $root 'Amugram/Amugram.sln'
& $MSBuildPath $solution '/t:Restore' '/p:RestorePackagesConfig=true' "/p:Platform=$Architecture" "/p:WindowsTargetPlatformVersion=$WindowsSdkVersion"
if ($LASTEXITCODE -ne 0) { throw "Package restore failed: $LASTEXITCODE" }
if ($Architecture -eq 'ARM') {
    if (!$VenetiumRuntimeDir -or !$VenetiumRuntimeManifest -or !$PythonPath -or
        !(Test-Path -LiteralPath $PythonPath -PathType Leaf)) {
        throw 'ARM CI requires a pinned Mini App runtime directory, manifest and Python executable.'
    }
    & (Join-Path $PSScriptRoot 'Test-MiniAppRuntimeStage.ps1') -RuntimeDirectory $VenetiumRuntimeDir -ManifestPath $VenetiumRuntimeManifest
} elseif ($VenetiumRuntimeDir -or $VenetiumRuntimeManifest) {
    throw 'The available Mini App runtime supports ARM32 only.'
}
& (Join-Path $PSScriptRoot 'Test-NativeInputProvenance.ps1') -InputRoot $inputs -Architecture $Architecture -RepositoryRoot $root -MSBuildPath $MSBuildPath -WindowsSdkVersion $WindowsSdkVersion -WebRtcSource $WebRtcSource -WebRtcOverlay $WebRtcOverlay -WebRtcOutputDirectory $WebRtcOutputDirectory
$manifest = Get-Content -LiteralPath (Join-Path $inputs "native-inputs-$Architecture.json") -Raw | ConvertFrom-Json
if ($manifest.Architecture -ne $Architecture -or !$manifest.Files) { throw 'Invalid native input manifest.' }
$prefix = $root.TrimEnd('\','/') + [IO.Path]::DirectorySeparatorChar
$inputPrefix = $inputs.TrimEnd('\','/') + [IO.Path]::DirectorySeparatorChar
$copies = @()
foreach ($item in $manifest.Files.PSObject.Properties) {
    $relative = $item.Name.Replace('\','/')
    if ($relative -notmatch '^Amugram/[A-Za-z0-9_./ -]+\.(dll|winmd|lib|pri)$' -or
        $relative.Contains('..') -or $item.Value -notmatch '^[0-9A-Fa-f]{64}$') {
        throw "Invalid native input entry: $relative"
    }
    $source = [IO.Path]::GetFullPath((Join-Path $inputs $relative))
    $dest = [IO.Path]::GetFullPath((Join-Path $root $relative))
    if (!$source.StartsWith($inputPrefix,[StringComparison]::OrdinalIgnoreCase) -or
        !$dest.StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase)) { throw 'Path escapes root.' }
    if (!(Test-Path -LiteralPath $source -PathType Leaf) -or (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash -ne $item.Value) {
        throw "Native input missing or hash mismatch: $relative"
    }
    if (Test-Path -LiteralPath $dest) {
        if ((Get-FileHash -LiteralPath $dest -Algorithm SHA256).Hash -ne $item.Value) { throw "Existing native input differs: $relative" }
    } else { $copies += @{ Source=$source; Destination=$dest } }
}
$callsWinmdPath = if ($Architecture -eq 'x64') { 'Amugram/x64/Release/Telegram.Native.Calls/Merged/Telegram.Native.Calls.winmd' } else { 'Amugram/Telegram.Native.Calls/ARM/Release/Telegram.Native.Calls/Merged/Telegram.Native.Calls.winmd' }
$required = @(
    "Amugram/$Architecture/Release/Amugram.Native/Unigram.Native.winmd",
    "Amugram/$Architecture/Release/Amugram.Native/Unigram.Native.dll",
    "Amugram/$Architecture/Release/Amugram.Native.Media/Unigram.Native.Media.winmd",
    "Amugram/$Architecture/Release/Amugram.Native.Media/Unigram.Native.Media.dll",
    "Amugram/$Architecture/Release/Telegram.Native.Calls/Telegram.Native.Calls.dll",
    "$callsWinmdPath"
)
if ($Architecture -eq 'x64') {
    foreach ($name in @('Telegram.Td.dll','Telegram.Td.winmd','Telegram.Td.pri','libcrypto-1_1-x64.dll','libssl-1_1-x64.dll','zlib1.dll')) {
        $required += "Amugram/Libraries/Telegram.Td/x64/$name"
    }
}
foreach ($name in $required) {
    if ($manifest.Files.PSObject.Properties.Name -notcontains $name) { throw "Required pinned native input absent: $name" }
}
if ($Architecture -eq 'x64') {
    & (Join-Path $PSScriptRoot 'Test-X64FfmpegAssets.ps1') -AssetsFile (Join-Path $root 'Amugram/Amugram/objAmugram/project.assets.json')
}
foreach ($copy in $copies) {
    [IO.Directory]::CreateDirectory((Split-Path $copy.Destination)) | Out-Null
    Copy-Item -LiteralPath $copy.Source -Destination $copy.Destination
}
$secret = Join-Path $root 'Amugram/Amugram/Constants.Secret.cs'
if (Test-Path -LiteralPath $secret) { throw 'CI requires a clean checkout without local credentials.' }
$cert = $null
$createdStub = $false
try {
    Copy-Item -LiteralPath ($secret + '.example') -Destination $secret
    $createdStub = $true
    $cert = New-SelfSignedCertificate -Type Custom -Subject 'CN=4F72C39A-75BB-430D-AFB6-5D3D3BCA4C02' -KeyUsage DigitalSignature -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3') -CertStoreLocation 'Cert:\CurrentUser\My'
    $tools = Join-Path $root 'Amugram/Tools/modern-backport'
    if ($Architecture -eq 'ARM') {
        $options = @{ RepositoryRoot=$root; MSBuildPath=$MSBuildPath; WindowsSdkVersion=$WindowsSdkVersion; StoreUpload=$true; UsePrebuiltNative=$true; UsePinnedPackageVersion=$true; StoreCertificateThumbprint=$cert.Thumbprint; StoreOutputDirectory=$OutputDirectory; LogPath=($OutputDirectory + '.log'); VenetiumRuntimeDir=$VenetiumRuntimeDir; VenetiumRuntimeManifest=$VenetiumRuntimeManifest; PythonPath=$PythonPath }
        & (Join-Path $tools 'Build-AmugramArmRelease.ps1') @options
        if ($LASTEXITCODE -ne 0) { throw 'ARM Store build failed.' }
        foreach ($item in $manifest.Files.PSObject.Properties) {
            $installed = Join-Path $root $item.Name
            if (!(Test-Path -LiteralPath $installed -PathType Leaf) -or
                (Get-FileHash -LiteralPath $installed -Algorithm SHA256).Hash -ine $item.Value) {
                throw "Pinned native input changed during build: $($item.Name)"
            }
        }
        $uploads = @(Get-ChildItem -LiteralPath $OutputDirectory -Recurse -Filter '*.appxupload' -File)
        if ($uploads.Count -ne 1) { throw 'Expected one ARM appxupload.' }
        & (Join-Path $tools 'Test-StoreUploadArtifact.ps1') -UploadPath $uploads[0].FullName -ExpectedThumbprint $cert.Thumbprint -Architecture ARM -MiniAppRuntimeManifest $VenetiumRuntimeManifest -PythonPath $PythonPath
    } else {
        [IO.Directory]::CreateDirectory($OutputDirectory) | Out-Null
        $project = Join-Path $root 'Amugram/Amugram/Amugram.csproj'
        $solutionDir = (Join-Path $root 'Amugram').Replace('\','/') + '/'
        $argsList = @($project, '/t:Build', '/p:Configuration=Release', '/p:Platform=x64',
            "/p:SolutionDir=$solutionDir", "/p:WindowsTargetPlatformVersion=$WindowsSdkVersion", "/p:AmugramX64MediaLibDir=$(Join-Path $inputs 'media')", '/p:BuildProjectReferences=false', '/p:AmugramUsePinnedPackageVersion=true', '/p:GenerateAppxPackageOnBuild=true',
            '/p:AppxBundle=Always', '/p:AppxBundlePlatforms=x64', '/p:UapAppxPackageBuildMode=StoreUpload',
            '/p:AppxPackageSigningEnabled=true', "/p:PackageCertificateThumbprint=$($cert.Thumbprint)",
            ("/p:AppxPackageDir=" + $OutputDirectory.Replace('\','/').TrimEnd('/') + '/'),
            ("/flp:logfile=" + $OutputDirectory + '.log;verbosity=normal'))
        & $MSBuildPath @argsList
        if ($LASTEXITCODE -ne 0) { throw "x64 MSBuild failed: $LASTEXITCODE" }
        $uploads = @(Get-ChildItem -LiteralPath $OutputDirectory -Recurse -Filter '*.appxupload' -File)
        if ($uploads.Count -ne 1) { throw 'Expected one x64 appxupload.' }
        & (Join-Path $tools 'Test-StoreUploadArtifact.ps1') -UploadPath $uploads[0].FullName -ExpectedThumbprint $cert.Thumbprint -Architecture x64
    }
} finally {
    if ($createdStub) { Remove-Item -LiteralPath $secret -Force }
    if ($cert) { Remove-Item -LiteralPath ("Cert:\CurrentUser\My\" + $cert.Thumbprint) -DeleteKey -Force }
}
