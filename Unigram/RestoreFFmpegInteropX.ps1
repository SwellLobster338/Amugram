param(
    [Parameter(Mandatory = $true)]
    [string]$SolutionRoot
)

$ErrorActionPreference = "Stop"
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$root = $SolutionRoot.Trim().Trim('"').TrimEnd('\\')
$root = (Resolve-Path -LiteralPath $root).Path
$packages = Join-Path $root "packages"
$packageName = "FFmpegInteropX.FFmpegUWP.4.4.100"
$packageDir = Join-Path $packages $packageName
$nativeDir = Join-Path $packageDir "build\\native"

if (Test-Path -LiteralPath $nativeDir) {
    Write-Host "FFmpegInteropX.FFmpegUWP 4.4.100 already restored."
    exit 0
}

New-Item -ItemType Directory -Path $packages -Force | Out-Null

$url = "https://api.nuget.org/v3-flatcontainer/ffmpeginteropx.ffmpeguwp/4.4.100/ffmpeginteropx.ffmpeguwp.4.4.100.nupkg"
$temp = Join-Path $env:TEMP "ffmpeginteropx.ffmpeguwp.4.4.100.nupkg"

Write-Host "Downloading FFmpegInteropX.FFmpegUWP 4.4.100..."
Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $temp

if (Test-Path -LiteralPath $packageDir) {
    Remove-Item -LiteralPath $packageDir -Recurse -Force
}
New-Item -ItemType Directory -Path $packageDir -Force | Out-Null

Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::ExtractToDirectory($temp, $packageDir)
Remove-Item -LiteralPath $temp -Force -ErrorAction SilentlyContinue

if (-not (Test-Path -LiteralPath $nativeDir)) {
    throw "Package was downloaded, but build\\native is missing: $nativeDir"
}

Write-Host "FFmpegInteropX.FFmpegUWP 4.4.100 restored to: $packageDir"
