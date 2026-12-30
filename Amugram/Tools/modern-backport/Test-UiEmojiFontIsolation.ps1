$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$theme = Get-Content (Join-Path $root 'Common/Theme.cs') -Raw
$settings = Get-Content (Join-Path $root 'Views/Popups/SettingsEmojiSetPopup.xaml.cs') -Raw
$pinned = Get-Content (Join-Path $root 'Controls/Messages/MessagePinned.xaml.cs') -Raw
$pinnedXaml = Get-Content (Join-Path $root 'Controls/Messages/MessagePinned.xaml') -Raw
if ($theme -notmatch 'Add\("EmojiThemeFontFamily", new FontFamily\("XamlAutoFontFamily"\)\)' -or
    $theme -notmatch 'Add\("SelectedEmojiFontFamily", CreateEmojiFontFamily\(' -or
    $settings -notmatch 'Theme.Current\["SelectedEmojiFontFamily"\]' -or
    $settings -match 'Theme.Current\["EmojiThemeFontFamily"\]') { throw 'UI text and selected emoji fonts must remain independent.' }
if ($pinned -notmatch 'ApplySelectedEmoji\(TitleLabel' -or
    $pinned -notmatch 'AppendSelectedEmojiInlines\(target.Inlines' -or
    $pinnedXaml -notmatch '<Span x:Name="MessageLabel1"' -or
    $pinnedXaml -notmatch '<Span x:Name="MessageLabel2"') { throw 'Pinned preview must retain inline emoji selection.' }
foreach ($file in @('Views/ChatView.xaml.cs','Controls/CustomEmojiInlineHelper.cs','Controls/Messages/MessageBubble.xaml.cs')) {
    $source = Get-Content (Join-Path $root $file) -Raw
    if ($source -notmatch 'Resources\["SelectedEmojiFontFamily"\]') { throw "Missing selected emoji font in $file" }
}
Write-Output 'PASS: UI text and selected emoji font isolation.'
