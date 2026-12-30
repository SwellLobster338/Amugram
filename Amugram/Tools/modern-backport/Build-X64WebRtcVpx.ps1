#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$SourceOverlay,
    [Parameter(Mandatory)][string]$NinjaPath,
    [Parameter(Mandatory)][string]$PythonPath,
    [Parameter(Mandatory)][string]$VisualStudioRoot,
    [ValidateRange(1,32)][int]$Jobs = 8
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $SourceOverlay).Path
$out = 'out/msvc/uwp/Release/x64-vpx'
$dir = Join-Path $root $out
if (Test-Path -LiteralPath $dir) { throw 'Output must be new.' }
$base = Join-Path $root 'out/msvc/uwp/Release/x64/args.gn'
$gn = Join-Path $root 'buildtools/win/gn.exe'
foreach ($file in @($base,$gn,$NinjaPath,$PythonPath)) {
    if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Missing $file" }
}
New-Item -ItemType Directory -Path $dir | Out-Null
$argsText = [IO.File]::ReadAllText($base).Replace('rtc_libvpx_build_vp9 = false','rtc_libvpx_build_vp9 = true').Replace('rtc_build_libvpx = false','rtc_build_libvpx = true')
[IO.File]::WriteAllText((Join-Path $dir 'args.gn'),$argsText,[Text.UTF8Encoding]::new($false))
$env:DEPOT_TOOLS_WIN_TOOLCHAIN = '0'
$env:GYP_MSVS_VERSION = '2022'
$env:GYP_MSVS_OVERRIDE_PATH = $VisualStudioRoot
$env:vs2022_install = $VisualStudioRoot
$env:PYTHONDONTWRITEBYTECODE = '1'
Push-Location $root
try {
    & $gn gen $out "--script-executable=$PythonPath"
    if ($LASTEXITCODE) { throw 'GN failed.' }
    # UWP x64 uses the existing Windows x64 libvpx configuration.
    # Limit changes to generated files in this new output directory.
    foreach ($file in Get-ChildItem -LiteralPath $dir -Filter '*.ninja' -Recurse) {
        $text = [IO.File]::ReadAllText($file.FullName)
        $updated = $text.Replace('libvpx/source/config/winuwp/x64','libvpx/source/config/win/x64')
        if ($file.Name -eq 'video_capture_internal_impl.ninja') {
            # Match the Calls project's legacy C++/WinRT coroutine ABI.
            $updated = $updated.Replace('cflags_cc = /std$:c++20 /TP /GR- /EHsc','cflags_cc = /std$:c++20 /TP /GR- /EHsc /await')
        }
        if ($updated -ne $text) { [IO.File]::WriteAllText($file.FullName,$updated,[Text.UTF8Encoding]::new($false)) }
    }
    & $NinjaPath -C $out -j $Jobs webrtc
    if ($LASTEXITCODE) { throw 'Ninja failed.' }
    if (!(Test-Path (Join-Path $dir 'obj/webrtc.lib'))) { throw 'WebRTC archive missing.' }
} finally { Pop-Location }
