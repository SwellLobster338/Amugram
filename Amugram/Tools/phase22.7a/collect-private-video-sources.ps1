$ErrorActionPreference = 'Stop'

$Root = 'C:\Projects\UnigramMobile\Amugram'
$Out = Join-Path $Root '_chat_archives\phase22.7a-private-video-sources.zip'
$Stage = Join-Path $env:TEMP 'unigram-phase22.7a-private-video-sources'

$files = @(
    'Amugram\Services\CallsService.cs',
    'Amugram\Views\VoIPPage.xaml',
    'Amugram\Views\VoIPPage.xaml.cs',
    'Telegram.Native.Calls\VoipManager.cpp',
    'Telegram.Native.Calls\VoipManager.h',
    'Telegram.Native.Calls\VoipManager.idl',
    'Telegram.Native.Calls\VoipDescriptor.cpp',
    'Telegram.Native.Calls\VoipDescriptor.h',
    'Telegram.Native.Calls\VoipDescriptor.idl',
    'Telegram.Native.Calls\VoipVideoCapture.cpp',
    'Telegram.Native.Calls\VoipVideoCapture.h',
    'Telegram.Native.Calls\VoipVideoCaptureArm.idl',
    'Telegram.Native.Calls\VoipVideoOutputSink.cpp',
    'Telegram.Native.Calls\VoipVideoOutputSink.h',
    'Telegram.Native.Calls\VoipVideoOutputSinkArm.idl',
    'Telegram.Native.Calls\Telegram.Native.Calls.vcxproj'
)

if (Test-Path $Stage) { Remove-Item -Recurse -Force $Stage }
New-Item -ItemType Directory -Force -Path $Stage | Out-Null

foreach ($rel in $files) {
    $src = Join-Path $Root $rel
    if (!(Test-Path $src)) {
        throw "Missing required source: $src"
    }
    $dst = Join-Path $Stage $rel
    New-Item -ItemType Directory -Force -Path (Split-Path $dst -Parent) | Out-Null
    Copy-Item -LiteralPath $src -Destination $dst -Force
}

New-Item -ItemType Directory -Force -Path (Split-Path $Out -Parent) | Out-Null
if (Test-Path $Out) { Remove-Item -Force $Out }
Compress-Archive -Path (Join-Path $Stage '*') -DestinationPath $Out -CompressionLevel Optimal
Remove-Item -Recurse -Force $Stage
Write-Host "Created: $Out"
