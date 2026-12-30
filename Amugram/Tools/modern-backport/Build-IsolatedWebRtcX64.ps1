#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$SourceRoot,
    [Parameter(Mandatory)][string]$OverlayRoot,
    [Parameter(Mandatory)][string]$VisualStudioRoot,
    [Parameter(Mandatory)][string]$NinjaPath,
    [Parameter(Mandatory)][string]$PythonDirectory,
    [ValidatePattern('^10[.]0[.][0-9]+[.]0$')][string]$SdkVersion = '10.0.26100.0',
    [ValidateRange(1,32)][int]$Jobs = 4,
    [switch]$GenerateOnly
)
$ErrorActionPreference = 'Stop'
$source = (Resolve-Path -LiteralPath $SourceRoot).Path.TrimEnd('\')
$overlay = [IO.Path]::GetFullPath($OverlayRoot).TrimEnd('\')
$vs = (Resolve-Path -LiteralPath $VisualStudioRoot).Path
$sdk = Join-Path ([Environment]::GetEnvironmentVariable('ProgramFiles(x86)')) 'Windows Kits\10'
foreach ($relative in @("Include/$SdkVersion/um","Include/$SdkVersion/shared","Include/$SdkVersion/winrt","Include/$SdkVersion/ucrt","Lib/$SdkVersion/um/x64","Lib/$SdkVersion/ucrt/x64")) {
    if (!(Test-Path -LiteralPath (Join-Path $sdk $relative) -PathType Container)) { throw "Incomplete SDK: $relative" }
}
if ($overlay -eq $source -or $overlay.StartsWith($source + '\', [StringComparison]::OrdinalIgnoreCase) -or
    $source.StartsWith($overlay + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Source and overlay must be disjoint.' }
if (Test-Path -LiteralPath $overlay) { throw 'Overlay must be a new directory.' }
$python = Join-Path $PythonDirectory 'python3.exe'
if (!(Test-Path -LiteralPath $python -PathType Leaf)) { throw "Python missing: $python" }
$gn = Join-Path $source 'buildtools/win/gn.exe'
foreach ($path in @($gn,$NinjaPath,(Join-Path $vs 'VC/Auxiliary/Build/vcvarsall.bat'))) {
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing tool: $path" }
}
New-Item -ItemType Directory -Path $overlay | Out-Null
# Copy the toolchain configuration; junction only the large source directories.
# Never write through a junction. Generated output stays under the overlay.
foreach ($item in Get-ChildItem -LiteralPath $source -Force) {
    if ($item.Name -in @('.git','out','modules')) { continue }
    $destination = Join-Path $overlay $item.Name
    if ($item.PSIsContainer -and $item.Name -ne 'build') {
        New-Item -ItemType Junction -Path $destination -Target $item.FullName | Out-Null
    } else {
        Copy-Item -LiteralPath $item.FullName -Destination $destination -Recurse
    }
}
# Shadow only modules/video_coding/BUILD.gn for the audio-first VPX graph.
# The shared source tree remains untouched.
$modules = Join-Path $overlay 'modules'
$video = Join-Path $modules 'video_coding'
New-Item -ItemType Directory -Path $modules | Out-Null
foreach ($item in Get-ChildItem -LiteralPath (Join-Path $source 'modules') -Force) {
    if ($item.Name -eq 'video_coding') { continue }
    $destination = Join-Path $modules $item.Name
    if ($item.PSIsContainer) { New-Item -ItemType Junction -Path $destination -Target $item.FullName | Out-Null }
    else { Copy-Item -LiteralPath $item.FullName -Destination $destination }
}
New-Item -ItemType Directory -Path $video | Out-Null
foreach ($item in Get-ChildItem -LiteralPath (Join-Path $source 'modules/video_coding') -Force) {
    $destination = Join-Path $video $item.Name
    if ($item.PSIsContainer) { New-Item -ItemType Junction -Path $destination -Target $item.FullName | Out-Null }
    else { Copy-Item -LiteralPath $item.FullName -Destination $destination }
}
$videoGn = Join-Path $video 'BUILD.gn'
$videoText = [IO.File]::ReadAllText($videoGn)
$pattern = '(?s)(# UNIGRAM_ARM32_AUDIO_ONLY_LIBVPX_STUB\s*if \(is_win && current_cpu == ")arm(" && !rtc_build_libvpx\))'
if ([regex]::Matches($videoText,$pattern).Count -ne 3) { throw 'Expected three audio-first VPX guards.' }
$videoText = [regex]::Replace($videoText,$pattern,'$1x64$2')
[IO.File]::WriteAllText($videoGn,$videoText,[Text.UTF8Encoding]::new($false))
foreach ($relative in @('build/toolchain/win/setup_toolchain.py','build/vs_toolchain.py')) {
    $path = Join-Path $overlay $relative
    $text = [IO.File]::ReadAllText($path)
    $pattern = "(?m)^SDK_VERSION\s*=\s*'[^']+'\s*$"
    if ([regex]::Matches($text,$pattern).Count -ne 1) { throw "Unexpected SDK pin in $relative" }
    $text = [regex]::Replace($text,$pattern,"SDK_VERSION = '$SdkVersion'",1)
    [IO.File]::WriteAllText($path,$text,[Text.UTF8Encoding]::new($false))
}
$out = 'out/msvc/uwp/Release/x64'
$outDir = Join-Path $overlay $out
New-Item -ItemType Directory -Path $outDir -Force | Out-Null
$argsText = @(
    'is_debug = false','use_lld = false','is_clang = false','rtc_include_tests = false',
    'rtc_build_tools = false','rtc_win_video_capture_winrt = true','target_os = "winuwp"',
    'rtc_build_examples = false','rtc_win_use_mf_h264 = true','rtc_enable_protobuf = false',
    'rtc_disable_metrics = true','rtc_include_dav1d_in_internal_decoder_factory = false',
    'enable_libaom = false','rtc_libvpx_build_vp9 = false','rtc_build_libvpx = false',
    'treat_warnings_as_errors = false','use_custom_libcxx = false',
    'fatal_linker_warnings = false','target_cpu = "x64"'
) -join [Environment]::NewLine
[IO.File]::WriteAllText((Join-Path $outDir 'args.gn'),$argsText,[Text.UTF8Encoding]::new($false))
$env:PATH = $PythonDirectory + [IO.Path]::PathSeparator + $env:PATH
$env:DEPOT_TOOLS_WIN_TOOLCHAIN = '0'
$env:GYP_MSVS_VERSION = '2022'
$env:GYP_MSVS_OVERRIDE_PATH = $vs
$env:vs2022_install = $vs
$env:PYTHONDONTWRITEBYTECODE = '1'
Push-Location $overlay
try {
    & $gn gen $out
    if ($LASTEXITCODE -ne 0) { throw "GN generation failed: $LASTEXITCODE" }
    if (!$GenerateOnly) {
        & $NinjaPath -C $out -j $Jobs webrtc
        if ($LASTEXITCODE -ne 0) { throw "Ninja failed: $LASTEXITCODE" }
        $lib = Join-Path $outDir 'obj/webrtc.lib'
        if (!(Test-Path -LiteralPath $lib -PathType Leaf)) { throw 'WebRTC library missing.' }
        Write-Output "WebRTC x64: $lib"
    }
} finally { Pop-Location }