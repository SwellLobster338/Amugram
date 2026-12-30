#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$MSBuildPath,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [Parameter(Mandatory)][string]$WebRtcSource,
    [Parameter(Mandatory)][ValidatePattern('^10[.]0[.][0-9]+[.]0$')][string]$WindowsSdkVersion,
    [string]$RepositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $RepositoryRoot).Path
if (Test-Path -LiteralPath $OutputDirectory) { throw 'Output directory must be new.' }
if (!(Test-Path -LiteralPath $MSBuildPath -PathType Leaf)) { throw 'MSBuild missing.' }
$webrtc = (Resolve-Path -LiteralPath $WebRtcSource).Path
$webrtcOut = Join-Path $webrtc 'out/msvc/uwp/Release/arm'
if (!(Test-Path -LiteralPath (Join-Path $webrtcOut 'obj/webrtc.lib') -PathType Leaf)) {
    throw 'Build the matching ARM UWP WebRTC library before building Telegram.Native.Calls.'
}
$solutionDir = (Join-Path $root 'Amugram').Replace('\','/') + '/'
foreach ($project in @('Amugram.Native/Amugram.Native.vcxproj','Amugram.Native.Media/Amugram.Native.Media.vcxproj','Telegram.Native.Calls/Telegram.Native.Calls.vcxproj')) {
    $buildArgs = @((Join-Path $solutionDir $project), '/t:Build', '/p:Configuration=Release', '/p:Platform=ARM', "/p:SolutionDir=$solutionDir", "/p:WebRtcSrc=$webrtc", "/p:WebRtcOut=$webrtcOut", "/p:WebRtcLib=$webrtcOut/obj/webrtc.lib", '/m')
    if ($WindowsSdkVersion) { $buildArgs += "/p:WindowsTargetPlatformVersion=$WindowsSdkVersion" }
    if ($project -eq 'Telegram.Native.Calls/Telegram.Native.Calls.vcxproj') {
        # Keep C++/WinRT generated files out of the tracked shared directory.
        $generated = Join-Path $solutionDir 'ARM/Release/Telegram.Native.Calls/Generated Files/'
        $buildArgs += "/p:GeneratedFilesDir=$generated"

    }
    & $MSBuildPath @buildArgs
    if ($LASTEXITCODE -ne 0) { throw "Native build failed: $project" }
}
# MSBuild emits the merged metadata under the solution's ARM output directory.
# The managed project references the legacy Calls metadata path. Stage the
# freshly built file there before hashing the native inputs.
$callsMetadata = Join-Path $root 'Amugram/ARM/Release/Telegram.Native.Calls/Merged/Telegram.Native.Calls.winmd'
$managedMetadata = Join-Path $root 'Amugram/Telegram.Native.Calls/ARM/Release/Telegram.Native.Calls/Merged/Telegram.Native.Calls.winmd'
if (!(Test-Path -LiteralPath $callsMetadata -PathType Leaf)) { throw "Built Calls metadata missing: $callsMetadata" }
[IO.Directory]::CreateDirectory((Split-Path $managedMetadata)) | Out-Null
Copy-Item -LiteralPath $callsMetadata -Destination $managedMetadata -Force
$paths = @(
    'Amugram/ARM/Release/Amugram.Native/Unigram.Native.winmd',
    'Amugram/ARM/Release/Amugram.Native/Unigram.Native.dll',
    'Amugram/ARM/Release/Amugram.Native.Media/Unigram.Native.Media.winmd',
    'Amugram/ARM/Release/Amugram.Native.Media/Unigram.Native.Media.dll',
    'Amugram/ARM/Release/Telegram.Native.Calls/Telegram.Native.Calls.dll',
    'Amugram/Telegram.Native.Calls/ARM/Release/Telegram.Native.Calls/Merged/Telegram.Native.Calls.winmd',
    'Amugram/Libraries/rlottie/ARM/RLottie.winmd',
    'Amugram/Libraries/rlottie/ARM/RLottie.dll',
    'Amugram/Libraries/rlottie/ARM/RLottie.pri',
    'Amugram/Libraries/rlottie/ARM/zlib1.dll',
    'Amugram/Libraries/libtgvoip/ARM/libtgvoip.winmd',
    'Amugram/Libraries/libtgvoip/ARM/libtgvoip.dll',
    'Amugram/Libraries/libtgvoip/ARM/libtgvoip.pri'
)
foreach ($relative in $paths) {
    if (!(Test-Path -LiteralPath (Join-Path $root $relative) -PathType Leaf)) { throw "Native output missing: $relative" }
}
New-Item -ItemType Directory -Path $OutputDirectory | Out-Null
$files = [ordered]@{}
foreach ($relative in $paths) {
    $destination = Join-Path $OutputDirectory $relative
    New-Item -ItemType Directory -Force -Path (Split-Path $destination) | Out-Null
    Copy-Item -LiteralPath (Join-Path $root $relative) -Destination $destination
    $files[$relative] = (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash
}
@{ Architecture='ARM'; Files=$files } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $OutputDirectory 'native-inputs-ARM.json') -Encoding utf8
& (Join-Path $PSScriptRoot 'Test-NativeInputProvenance.ps1') -InputRoot $OutputDirectory -Architecture ARM -RepositoryRoot $root -MSBuildPath $MSBuildPath -WindowsSdkVersion $WindowsSdkVersion -WebRtcSource $webrtc -Create
