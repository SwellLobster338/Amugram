[CmdletBinding()]
param(
    [string]$VsWherePath = 'C:\Program Files (x86)\Microsoft Visual Studio\Installer\vswhere.exe',
    [string]$CandidateDll
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$projectPath = Join-Path $repoRoot 'Amugram\Amugram.Native\Amugram.Native.vcxproj'
$abiProbePath = Join-Path $repoRoot 'Amugram\Tools\modern-backport\Test-FFmpegAbi.cpp'
$ffmpegRoot = Join-Path $repoRoot 'Amugram\Libraries\ffmpeg'

if (-not (Test-Path -LiteralPath $VsWherePath)) {
    throw "vswhere.exe not found at '$VsWherePath'. Install VS Installer or pass -VsWherePath. No toolchain change was made."
}
if (-not (Test-Path -LiteralPath $projectPath) -or -not (Test-Path -LiteralPath $abiProbePath)) {
    throw 'Native project or FFmpeg ABI probe is missing.'
}

[xml]$project = Get-Content -LiteralPath $projectPath -Raw
$ns = [Xml.XmlNamespaceManager]::new($project.NameTable)
$ns.AddNamespace('m', 'http://schemas.microsoft.com/developer/msbuild/2003')
$releaseArm = $project.SelectSingleNode("/m:Project/m:PropertyGroup[@Condition=`"'`$(Configuration)|`$(Platform)'=='Release|ARM'`"]", $ns)
if ($null -eq $releaseArm) { throw 'Release|ARM native configuration is missing.' }
if ($releaseArm.PlatformToolset -ne 'v141' -or $releaseArm.UseDebugLibraries -ne 'false') {
    throw 'Expected Release|ARM to use v141 with UseDebugLibraries=false.'
}

$includeHeader = Join-Path $ffmpegRoot 'include\libavcodec\avcodec.h'
$armCodecLib = Join-Path $ffmpegRoot 'link\ARM\avcodec.lib'
if (-not (Test-Path -LiteralPath $includeHeader) -or -not (Test-Path -LiteralPath $armCodecLib)) {
    throw 'Checked-in FFmpeg ARM headers or avcodec import library are missing.'
}
$headerText = Get-Content -LiteralPath $includeHeader -Raw
if ($headerText -notmatch 'AV_CODEC_ID_HEVC') { throw 'Checked-in FFmpeg headers do not expose the HEVC codec ID.' }

$instance = & $VsWherePath -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.v141.ARM -property installationPath
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace(($instance | Out-String).Trim())) {
    $known = & $VsWherePath -latest -products '*' -property installationPath
    $knownPath = ($known | Out-String).Trim()
    if (-not $knownPath) { $knownPath = '(no Visual Studio instance found)' }
    throw "Release ARM decoder build is blocked: Microsoft.VisualStudio.Component.VC.v141.ARM is not installed. Found VS instance: $knownPath. Add the component with VS Installer, then rerun this script; do not use Debug CRT."
}

$installPath = ($instance | Select-Object -First 1).Trim()
$devCmd = Join-Path $installPath 'Common7\Tools\VsDevCmd.bat'
if (-not (Test-Path -LiteralPath $devCmd)) { throw "VsDevCmd.bat is missing under '$installPath'." }

if ($CandidateDll) {
    $CandidateDll = (Resolve-Path -LiteralPath $CandidateDll).Path
    $dumpbin = Join-Path $installPath 'VC\Tools\MSVC'
    $dumpbinPath = Get-ChildItem -LiteralPath $dumpbin -Filter dumpbin.exe -Recurse -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match '\\Hostx64\\x86\\dumpbin\.exe$' } |
        Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName
    if (-not $dumpbinPath) { throw 'VS dumpbin.exe was not found.' }
    $imports = & $dumpbinPath /dependents $CandidateDll 2>&1 | Out-String
    if ($LASTEXITCODE -ne 0) { throw "dumpbin could not inspect candidate '$CandidateDll': $imports" }
    if ($imports -match '(?i)(ucrtbased|vcruntime\d+d_app|msvcp\d+d_app|vccorlib\d+d_app)') {
        throw "Candidate imports a Debug CRT and cannot ship: $CandidateDll`n$imports"
    }
    "PASS: candidate imports no detected Debug CRT: $CandidateDll"
}

"PASS: v141 ARM toolchain present at '$installPath'; Release|ARM disables debug libraries; FFmpeg ARM headers/libs include HEVC; ABI compile probe is ready at '$abiProbePath'."
