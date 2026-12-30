#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$InputRoot,
    [Parameter(Mandatory)][ValidateSet('ARM','x64')][string]$Architecture,
    [Parameter(Mandatory)][string]$RepositoryRoot,
    [Parameter(Mandatory)][string]$MSBuildPath,
    [Parameter(Mandatory)][ValidatePattern('^10[.]0[.][0-9]+[.]0$')][string]$WindowsSdkVersion,
    [Parameter(Mandatory)][string]$WebRtcSource,
    [string]$WebRtcOverlay,
    [string]$WebRtcOutputDirectory,
    [switch]$Create,
    [switch]$Rebind
)
$ErrorActionPreference = 'Stop'
if ($Create -and $Rebind) { throw 'Create and Rebind are mutually exclusive.' }
if ($Rebind -and $Architecture -ne 'x64') { throw 'Rebind is supported only for x64.' }
function Get-SourceRevision([string]$Directory) {
    $resolved = (Resolve-Path -LiteralPath $Directory).Path
    $top = & git -c "safe.directory=$resolved" -C $resolved rev-parse --show-toplevel
    if ($LASTEXITCODE -ne 0 -or [IO.Path]::GetFullPath($top).TrimEnd('\','/') -ine $resolved.TrimEnd('\','/')) {
        throw 'Source path must be a Git checkout root.'
    }
    $revision = & git -c "safe.directory=$resolved" -C $resolved rev-parse HEAD
    if ($LASTEXITCODE -ne 0 -or $revision -notmatch '^[0-9a-f]{40}$') { throw 'Cannot resolve source revision.' }
    $dirty = & git -c "safe.directory=$resolved" -C $resolved status --porcelain --untracked-files=no
    if ($LASTEXITCODE -ne 0 -or $dirty) { throw 'Provenance requires clean tracked sources.' }
    return $revision
}
$root = (Resolve-Path -LiteralPath $InputRoot).Path
$manifestPath = Join-Path $root "native-inputs-$Architecture.json"
$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
if ($manifest.Architecture -ne $Architecture -or !$manifest.Files) { throw 'Invalid native inputs.' }
if ($Architecture -eq 'x64') {
    $tdManifest = Join-Path $root 'td-inputs-x64.json'
    & (Join-Path $PSScriptRoot 'Test-X64TdInputs.ps1') -InputDirectory (Join-Path $root 'Amugram/Libraries/Telegram.Td/x64') -ManifestPath $tdManifest
    if ($manifest.TdManifestSha256 -ine (Get-FileHash -LiteralPath $tdManifest -Algorithm SHA256).Hash) { throw 'x64 TD manifest hash mismatch.' }
    $media = Join-Path $root 'media'
    & (Join-Path $PSScriptRoot 'Test-X64MediaInputs.ps1') -MediaDirectory $media
    $mediaHash = (Get-FileHash -LiteralPath (Join-Path $media 'media-inputs-x64.json') -Algorithm SHA256).Hash
    if ($manifest.MediaManifestSha256 -ine $mediaHash) { throw 'x64 media manifest hash mismatch.' }
}
$prefix = $root.TrimEnd('\','/') + [IO.Path]::DirectorySeparatorChar
foreach ($entry in $manifest.Files.PSObject.Properties) {
    $relative = $entry.Name.Replace('\','/')
    if ($relative -notmatch '^Amugram/[A-Za-z0-9_./ -]+\.(dll|winmd|lib|pri)$' -or
        $relative.Contains('..') -or $entry.Value -notmatch '^[0-9A-Fa-f]{64}$') { throw 'Invalid input entry.' }
    $file = [IO.Path]::GetFullPath((Join-Path $root $relative))
    if (!$file.StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase) -or
        !(Test-Path -LiteralPath $file -PathType Leaf) -or
        (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $entry.Value) { throw "Input mismatch: $relative" }
    if ($Architecture -eq 'x64' -and $relative -match '^Amugram/Libraries/(rlottie|libtgvoip)/x64/') {
        $tracked = 'Unigram/' + $relative.Substring('Amugram/'.Length)
        & git -c "safe.directory=$RepositoryRoot" -C $RepositoryRoot ls-files --error-unmatch -- $tracked 2>$null | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "Legacy input is not tracked: $tracked" }
        $source = Join-Path $RepositoryRoot $tracked
        if (!(Test-Path -LiteralPath $source -PathType Leaf) -or
            (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash -ine $entry.Value) {
            throw "Legacy input differs from tracked source: $tracked"
        }
    }
}
$expected = [ordered]@{
    Schema=1
    Architecture=$Architecture
    SourceRevision=Get-SourceRevision $RepositoryRoot
    WebRtcRevision=if ($Architecture -eq 'ARM') { Get-SourceRevision $WebRtcSource } else { '801b01361857fd9afd40f0efd29034b0e48001c7' }
    WindowsSdkVersion=$WindowsSdkVersion
    MSBuildSha256=(Get-FileHash -LiteralPath $MSBuildPath -Algorithm SHA256).Hash
    InputManifestSha256=(Get-FileHash -LiteralPath $manifestPath -Algorithm SHA256).Hash
}
if ($Architecture -eq 'x64') {
    if (!$WebRtcOverlay -or !$WebRtcOutputDirectory) { throw 'x64 provenance requires WebRTC overlay and output.' }
    $fingerprint = & (Join-Path $PSScriptRoot 'Test-X64WebRtcSource.ps1') -SourceRoot $WebRtcSource -OverlayRoot $WebRtcOverlay -SdkVersion $WindowsSdkVersion
    $expectedOut = [IO.Path]::GetFullPath((Join-Path $WebRtcOverlay 'out/msvc/uwp/Release/x64-vpx'))
    if ((Resolve-Path -LiteralPath $WebRtcOutputDirectory).Path -ine $expectedOut) { throw 'Unexpected WebRTC output directory.' }
    $argsFile = Join-Path $WebRtcOutputDirectory 'args.gn'
    $argsText = Get-Content -LiteralPath $argsFile -Raw
    foreach ($flag in @('rtc_libvpx_build_vp9 = true','rtc_build_libvpx = true','target_cpu = "x64"','target_os = "winuwp"')) {
        if (!$argsText.Contains($flag)) { throw "WebRTC build flag missing: $flag" }
    }
    $capture = Get-Content -LiteralPath (Join-Path $WebRtcOutputDirectory 'obj/modules/video_capture/video_capture_internal_impl.ninja') -Raw
    $vpx = Get-Content -LiteralPath (Join-Path $WebRtcOutputDirectory 'obj/third_party/libvpx/libvpx.ninja') -Raw
    if (!$capture.Contains('/await') -or !$vpx.Contains('libvpx/source/config/win/x64')) { throw 'Unexpected WebRTC generated configuration.' }
    $expected.WebRtcArgsSha256 = (Get-FileHash -LiteralPath $argsFile -Algorithm SHA256).Hash
    $archive = Join-Path $WebRtcOutputDirectory 'obj/webrtc.lib'
    if (!(Test-Path -LiteralPath $archive -PathType Leaf)) { throw 'WebRTC archive missing.' }
    $expected.WebRtcRevision = '801b01361857fd9afd40f0efd29034b0e48001c7'
    $expected.WebRtcOverlayFingerprint = $fingerprint
    $expected.WebRtcArchiveSha256 = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash
}
$path = Join-Path $root "native-provenance-$Architecture.json"
if ($Create) {
    if (Test-Path -LiteralPath $path) { throw 'Provenance already exists.' }
    $expected | ConvertTo-Json | Set-Content -LiteralPath $path -Encoding utf8
} else {
    $actual = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
    if ($Rebind) {
        & (Join-Path $PSScriptRoot 'Test-NativeRevisionCompatibility.ps1') -RepositoryRoot $RepositoryRoot -PreviousRevision $actual.SourceRevision -CurrentRevision $expected.SourceRevision
    }
    foreach ($key in $expected.Keys) {
        if ($Rebind -and $key -eq 'SourceRevision') { continue }
        if ([string]$actual.$key -cne [string]$expected[$key]) { throw "Provenance mismatch: $key" }
    }
    if ($Rebind) {
        $actual.SourceRevision = $expected.SourceRevision
        $actual | ConvertTo-Json | Set-Content -LiteralPath $path -Encoding utf8
    }
}
'PASS: native input provenance and hashes.'
