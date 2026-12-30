param(
    [string]$Root = "C:\Projects\UnigramMobile\Amugram"
)

$ErrorActionPreference = "Stop"

$outDir = Join-Path $Root "_chat_archives"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

$stage = Join-Path $env:TEMP ("phase23.2-src-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $stage | Out-Null

$wanted = @(
    "Amugram\Controls\Messages\MessageBubble.xaml",
    "Amugram\Controls\Messages\MessageBubble.xaml.cs",
    "Amugram\Controls\Messages\MessageReference.xaml",
    "Amugram\Controls\Messages\MessageReference.xaml.cs",
    "Amugram\Controls\Messages\MessageReferenceBase.cs",
    "Amugram\Controls\Messages\MessageFooter.xaml",
    "Amugram\Controls\Messages\MessageFooter.xaml.cs",

    "Amugram\Controls\Messages\Content\DocumentContent.xaml",
    "Amugram\Controls\Messages\Content\DocumentContent.xaml.cs",
    "Amugram\Controls\Messages\Content\DocumentPhotoContent.xaml",
    "Amugram\Controls\Messages\Content\DocumentPhotoContent.xaml.cs",
    "Amugram\Controls\Messages\Content\AlbumContent.xaml",
    "Amugram\Controls\Messages\Content\AlbumContent.xaml.cs",

    "Amugram\Views\Chats\ChatSharedMediaView.xaml",
    "Amugram\Views\Chats\ChatSharedMediaView.xaml.cs",
    "Amugram\Views\Chats\ChatSharedMediaPage.xaml",
    "Amugram\Views\Chats\ChatSharedMediaPage.xaml.cs",
    "Amugram\ViewModels\Chats\ChatSharedMediaViewModel.cs",

    "Amugram\Controls\Cells\SharedFileCell.xaml",
    "Amugram\Controls\Cells\SharedFileCell.xaml.cs",
    "Amugram\Controls\Cells\SharedAudioCell.xaml",
    "Amugram\Controls\Cells\SharedAudioCell.xaml.cs",
    "Amugram\Controls\Cells\SharedLinkCell.xaml",
    "Amugram\Controls\Cells\SharedLinkCell.xaml.cs",
    "Amugram\Controls\Cells\SharedVoiceCell.xaml",
    "Amugram\Controls\Cells\SharedVoiceCell.xaml.cs",

    "Amugram\Views\ProfilePage.xaml",
    "Amugram\Views\ProfilePage.xaml.cs",
    "Amugram\ViewModels\ProfileViewModel.cs",

    "Amugram\Views\SettingsPage.xaml",
    "Amugram\Views\SettingsPage.xaml.cs",
    "Amugram\ViewModels\SettingsViewModel.cs",

    "Amugram\Views\VoIPPage.xaml",
    "Amugram\Views\VoIPPage.xaml.cs",

    "Amugram\Amugram.csproj"
)

$copied = 0
foreach ($rel in $wanted) {
    $src = Join-Path $Root $rel
    if (Test-Path $src -PathType Leaf) {
        $dst = Join-Path $stage $rel
        New-Item -ItemType Directory -Force -Path (Split-Path $dst -Parent) | Out-Null
        Copy-Item -LiteralPath $src -Destination $dst
        $copied++
    }
}

if ($copied -eq 0) {
    Remove-Item -Recurse -Force $stage
    throw "No source files found. Check extraction root: $Root"
}

$zip = Join-Path $outDir "phase23.2-regression-sources.zip"
if (Test-Path $zip) { Remove-Item -Force $zip }

Compress-Archive -Path (Join-Path $stage "*") -DestinationPath $zip -CompressionLevel Optimal
Remove-Item -Recurse -Force $stage

Write-Host ""
Write-Host "Collected $copied files."
Write-Host "Archive: $zip"
Write-Host "No bin/obj/.vs/*.pfx/Constants.Secret.cs are collected."
