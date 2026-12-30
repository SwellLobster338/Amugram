#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$MSBuildPath,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [Parameter(Mandatory)][string]$WebRtcSource,
    [Parameter(Mandatory)][string]$MediaDirectory,
    [Parameter(Mandatory)][string]$TdInputDirectory,
    [Parameter(Mandatory)][string]$WebRtcOutputDirectory,
    [Parameter(Mandatory)][string]$WebRtcOverlay,
    [ValidatePattern('^10[.]0[.][0-9]+[.]0$')][string]$WindowsSdkVersion,
    [switch]$UseLegacyCppWinRTCompatibility,
    [switch]$WriteProvenance,
    [ValidateRange(1,32)][int]$MaxBuildWorkers = 2,
    [string]$RepositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
)
$ErrorActionPreference = 'Stop'
if ($WriteProvenance -and !$WindowsSdkVersion) { throw 'Provenance requires an explicit Windows SDK version.' }
$root = (Resolve-Path -LiteralPath $RepositoryRoot).Path
if (Test-Path -LiteralPath $OutputDirectory) { throw 'Output directory must be new.' }
if (!(Test-Path -LiteralPath $MSBuildPath -PathType Leaf)) { throw 'MSBuild missing.' }
$webrtc = (Resolve-Path -LiteralPath $WebRtcSource).Path
$webrtcOut = (Resolve-Path -LiteralPath $WebRtcOutputDirectory).Path
$overlay = (Resolve-Path -LiteralPath $WebRtcOverlay).Path
$expectedOut = [IO.Path]::GetFullPath((Join-Path $overlay 'out/msvc/uwp/Release/x64-vpx'))
if ($webrtcOut -ine $expectedOut) { throw 'Unexpected x64 VPX output directory.' }
& (Join-Path $PSScriptRoot 'Test-X64WebRtcSource.ps1') -SourceRoot $webrtc -OverlayRoot $overlay -SdkVersion $WindowsSdkVersion | Out-Null
$td = (Resolve-Path -LiteralPath $TdInputDirectory).Path
& (Join-Path $PSScriptRoot 'Test-X64TdInputs.ps1') -InputDirectory $td
$media = (Resolve-Path -LiteralPath $MediaDirectory).Path
& (Join-Path $PSScriptRoot 'Test-X64MediaInputs.ps1') -MediaDirectory $media
if (!(Test-Path -LiteralPath (Join-Path $webrtcOut 'obj/webrtc.lib') -PathType Leaf)) {
    throw 'Build the matching x64 UWP WebRTC library before building Telegram.Native.Calls.'
}
$solutionDir = (Join-Path $root 'Amugram').Replace('\','/') + '/'
foreach ($project in @('Amugram.Native/Amugram.Native.vcxproj','Amugram.Native.Media/Amugram.Native.Media.vcxproj','Telegram.Native.Calls/Telegram.Native.Calls.vcxproj')) {
    $buildArgs = @((Join-Path $solutionDir $project), '/t:Build', '/p:Configuration=Release', '/p:Platform=x64', "/p:SolutionDir=$solutionDir", "/p:WebRtcSrc=$webrtc", "/p:WebRtcOut=$webrtcOut", "/p:WebRtcLib=$webrtcOut/obj/webrtc.lib", "/p:AmugramX64MediaLibDir=$media", "/m:$MaxBuildWorkers", "/p:CL_MPCount=$MaxBuildWorkers")
    if ($WindowsSdkVersion) { $buildArgs += "/p:WindowsTargetPlatformVersion=$WindowsSdkVersion" }
    if ($project -eq 'Telegram.Native.Calls/Telegram.Native.Calls.vcxproj') {
        # Keep C++/WinRT generated files out of the tracked shared directory.
        $generated = Join-Path $solutionDir 'x64/Release/Telegram.Native.Calls/Generated Files/'
        $buildArgs += "/p:GeneratedFilesDir=$generated"
        if ($UseLegacyCppWinRTCompatibility) {
            $compat = Join-Path $PSScriptRoot 'X64CppWinRTCompatibility.targets'
            if (!(Test-Path -LiteralPath $compat -PathType Leaf)) { throw 'C++/WinRT compatibility targets missing.' }
            $buildArgs += "/p:ForceImportAfterCppTargets=$compat"
        }
    }
    $previousClMpCount = $env:CL_MPCount
    try {
        $env:CL_MPCount = [string]$MaxBuildWorkers
        & $MSBuildPath @buildArgs
        if ($LASTEXITCODE -ne 0) { throw "Native build failed: $project" }
    } finally {
        $env:CL_MPCount = $previousClMpCount
    }
}
$paths = @(
    'Amugram/x64/Release/Amugram.Native/Unigram.Native.winmd',
    'Amugram/x64/Release/Amugram.Native/Unigram.Native.dll',
    'Amugram/x64/Release/Amugram.Native.Media/Unigram.Native.Media.winmd',
    'Amugram/x64/Release/Amugram.Native.Media/Unigram.Native.Media.dll',
    'Amugram/x64/Release/Telegram.Native.Calls/Telegram.Native.Calls.dll',
    'Amugram/x64/Release/Telegram.Native.Calls/Merged/Telegram.Native.Calls.winmd',
    'Amugram/Libraries/rlottie/x64/RLottie.winmd',
    'Amugram/Libraries/rlottie/x64/RLottie.dll',
    'Amugram/Libraries/rlottie/x64/RLottie.pri',
    'Amugram/Libraries/rlottie/x64/zlib1.dll',
    'Amugram/Libraries/libtgvoip/x64/libtgvoip.winmd',
    'Amugram/Libraries/libtgvoip/x64/libtgvoip.dll',
    'Amugram/Libraries/libtgvoip/x64/libtgvoip.pri'
)
function Get-X64NativeSourcePath([string]$Relative) {
    if ($Relative -match '^Amugram/Libraries/(rlottie|libtgvoip)/x64/') {
        # These legacy binaries are tracked in the upstream client tree.
        $tracked = 'Unigram/' + $Relative.Substring('Amugram/'.Length)
        & git -c "safe.directory=$root" -C $root ls-files --error-unmatch -- $tracked 2>$null | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "Legacy input is not tracked: $tracked" }
        return (Join-Path $root $tracked)
    }
    return (Join-Path $root $Relative)
}
foreach ($relative in $paths) {
    if (!(Test-Path -LiteralPath (Get-X64NativeSourcePath $relative) -PathType Leaf)) { throw "Native output missing: $relative" }
}
New-Item -ItemType Directory -Path $OutputDirectory | Out-Null
$mediaCopy = Join-Path $OutputDirectory 'media'
New-Item -ItemType Directory -Path $mediaCopy | Out-Null
foreach ($name in @('avcodec.lib','avformat.lib','avutil.lib','swscale.lib','swresample.lib','chromium-zlib.lib','media-inputs-x64.json')) {
    Copy-Item -LiteralPath (Join-Path $media $name) -Destination (Join-Path $mediaCopy $name)
}
& (Join-Path $PSScriptRoot 'Test-X64MediaInputs.ps1') -MediaDirectory $mediaCopy
$files = [ordered]@{}
foreach ($relative in $paths) {
    $destination = Join-Path $OutputDirectory $relative
    New-Item -ItemType Directory -Force -Path (Split-Path $destination) | Out-Null
    Copy-Item -LiteralPath (Get-X64NativeSourcePath $relative) -Destination $destination
    $files[$relative] = (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash
}
$tdCopy = Join-Path $OutputDirectory 'Amugram/Libraries/Telegram.Td/x64'
New-Item -ItemType Directory -Force -Path $tdCopy | Out-Null
foreach ($name in @('Telegram.Td.dll','Telegram.Td.winmd','Telegram.Td.pri','libcrypto-1_1-x64.dll','libssl-1_1-x64.dll','zlib1.dll')) {
    $relative = "Amugram/Libraries/Telegram.Td/x64/$name"
    $destination = Join-Path $OutputDirectory $relative
    Copy-Item -LiteralPath (Join-Path $td $name) -Destination $destination
    $files[$relative] = (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash
}
Copy-Item -LiteralPath (Join-Path $td 'td-inputs-x64.json') -Destination (Join-Path $OutputDirectory 'td-inputs-x64.json')
& (Join-Path $PSScriptRoot 'Test-X64TdInputs.ps1') -InputDirectory $tdCopy -ManifestPath (Join-Path $OutputDirectory 'td-inputs-x64.json')
@{ Architecture='x64'; Files=$files; TdManifestSha256=(Get-FileHash -LiteralPath (Join-Path $OutputDirectory 'td-inputs-x64.json') -Algorithm SHA256).Hash; MediaManifestSha256=(Get-FileHash -LiteralPath (Join-Path $mediaCopy 'media-inputs-x64.json') -Algorithm SHA256).Hash } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $OutputDirectory 'native-inputs-x64.json') -Encoding utf8
if ($WriteProvenance) {
    & (Join-Path $PSScriptRoot 'Test-NativeInputProvenance.ps1') -InputRoot $OutputDirectory -Architecture x64 -RepositoryRoot $root -MSBuildPath $MSBuildPath -WindowsSdkVersion $WindowsSdkVersion -WebRtcSource $webrtc -WebRtcOverlay $overlay -WebRtcOutputDirectory $webrtcOut -Create
}
