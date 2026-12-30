param(
    [string]$Root = "C:\Projects\UnigramMobile\Amugram",
    [string]$WebRtcRoot = "C:\webrtc"
)

$ErrorActionPreference = "Stop"

$webrtcScript = Join-Path $Root "Tools\phase18-arm32\build-webrtc-arm32.ps1"
$appScript = Join-Path $Root "Tools\phase19-arm32\build-unigram-modern-calls-arm32.ps1"
$releaseLib = Join-Path $WebRtcRoot "src\out\msvc\uwp\Release\arm\obj\webrtc.lib"

if (!(Test-Path $webrtcScript)) {
    throw "Missing WebRTC ARM32 builder: $webrtcScript"
}
if (!(Test-Path $appScript)) {
    throw "Missing Amugram calls builder: $appScript"
}

Write-Host "Phase 20.0 - optimized ARM32 WebRTC PFFFT/MSVC Release build" -ForegroundColor Green
Write-Host ""
Write-Host "[1/2] Building optimized WebRTC Release|ARM..."
Write-Host "This is a one-time build and may take a while."
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $webrtcScript `
    -WebRtcRoot $WebRtcRoot -Configuration Release -SkipAcquire
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

if (!(Test-Path $releaseLib)) {
    throw "Release WebRTC build returned success but library is missing: $releaseLib"
}

$sizeMb = [Math]::Round((Get-Item $releaseLib).Length / 1MB, 1)
Write-Host "Optimized WebRTC ready: $releaseLib ($sizeMb MB)" -ForegroundColor Green

Write-Host ""
Write-Host "[2/2] Building Amugram Debug|ARM against optimized WebRTC..."
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $appScript -Root $Root
exit $LASTEXITCODE
