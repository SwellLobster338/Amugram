$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$paths = @{
    ChatView = Join-Path $root 'Amugram/Views/ChatView.xaml'
    ChatCode = Join-Path $root 'Amugram/Views/ChatView.xaml.cs'
    UserCell = Join-Path $root 'Amugram/Controls/Cells/UserCell.xaml'
    UserCode = Join-Path $root 'Amugram/Controls/Cells/UserCell.xaml.cs'
    Profile = Join-Path $root 'Amugram/Views/ProfilePage.xaml'
    ProfileCode = Join-Path $root 'Amugram/Views/ProfilePage.xaml.cs'
    Helper = Join-Path $root 'Amugram/Common/EmojiFontFallback.cs'
    Footer = Join-Path $root 'Amugram/Controls/Messages/MessageFooter.xaml'
    ChatCell = Join-Path $root 'Amugram/Controls/Cells/ChatCell.xaml'
    ChatCellCode = Join-Path $root 'Amugram/Controls/Cells/ChatCell.xaml.cs'
}
$chatXaml = Get-Content -LiteralPath $paths.ChatView -Raw
$userXaml = Get-Content -LiteralPath $paths.UserCell -Raw
$profileXaml = Get-Content -LiteralPath $paths.Profile -Raw
$chatSource = Get-Content -LiteralPath $paths.ChatCode -Raw
$userSource = Get-Content -LiteralPath $paths.UserCode -Raw
$profileSource = Get-Content -LiteralPath $paths.ProfileCode -Raw
$helperSource = Get-Content -LiteralPath $paths.Helper -Raw
$footerXaml = Get-Content -LiteralPath $paths.Footer -Raw
$chatCellXaml = Get-Content -LiteralPath $paths.ChatCell -Raw
$chatCellSource = Get-Content -LiteralPath $paths.ChatCellCode -Raw

$controls = @(
    [regex]::Match($chatXaml, '(?s)<RichTextBlock\s+x:Name="Title".*?</RichTextBlock>').Value
    [regex]::Match($chatXaml, '(?s)<TextBlock\s+x:Name="ChatActionLabel".*?/>').Value
    [regex]::Match($userXaml, '(?s)<TextBlock\s+x:Name="TitleLabel".*?/>').Value
    [regex]::Match($userXaml, '(?s)<TextBlock\s+x:Name="SubtitleLabel".*?/>').Value
    [regex]::Match($profileXaml, '(?s)<TextBlock\s+x:Name="TitleInfo".*?/>').Value
    [regex]::Match($profileXaml, '(?s)<TextBlock\s+x:Name="Title".*?/>').Value
    [regex]::Match($profileXaml, '(?s)<RichTextBlock\s+x:Name="DescriptionLabel".*?</RichTextBlock>').Value
)
if ($chatCellXaml.Contains('EmojiThemeFontFamily')) { throw 'ChatCell previews must inherit standard prose font.' }
foreach ($marker in @('SetSelectedEmojiText(BriefInfo.Inlines', 'AppendSelectedEmojiText(BriefRichSpan.Inlines', 'ApplySelectedEmoji(TypingLabel', 'ApplySelectedEmoji(ForumBriefLabel')) {
    if (-not $chatCellSource.Contains($marker)) { throw "ChatCell preview helper missing: $marker" }
}
if ($chatCellSource.Contains('TypingLabel.Text))')) { throw 'Typing label visibility must use source text after it switches to Inline content.' }
foreach ($control in $controls) {
    if (-not $control) { throw 'Expected title, subtitle, or about control is missing.' }
    if ($control.Contains('EmojiThemeFontFamily')) { throw 'A whole-text emoji font was applied to ordinary prose.' }
}
if (-not $chatCellSource.Contains('SetTitleText(string title)') -or -not $chatCellSource.Contains('EmojiFontFallback.ApplySelectedEmoji(TitleLabel, _titleText)')) { throw 'Chat title per-emoji helper missing.' }
if (-not $userSource.Contains('EmojiFontFallback.ApplySelectedEmoji(TitleLabel, user.GetFullName())')) { throw 'User list title per-emoji helper missing.' }
if (-not $profileSource.Contains('EmojiFontFallback.ApplySelectedEmoji(Title, title)') -or -not $profileSource.Contains('EmojiFontFallback.ApplySelectedEmoji(TitleInfo, title)')) { throw 'Profile title per-emoji helper missing.' }
if (-not $profileSource.Contains('EmojiFontFallback.AppendSelectedEmojiInlines(DescriptionSpan.Inlines, text)')) { throw 'Profile about per-emoji helper missing.' }
if (-not $helperSource.Contains('SplitSelectedEmoji') -or -not $helperSource.Contains('AppendSelectedEmojiInlines')) { throw 'Shared emoji-only inline segmentation helper missing.' }
$viewsCount = [regex]::Match($footerXaml, '<Run x:Name="ViewsLabel"[^>]*/>').Value
if (-not $viewsCount -or $viewsCount.Contains('EmojiThemeFontFamily')) { throw 'Message view count must inherit the standard text font.' }
Write-Output 'PASS: chat, user, profile, preview, and footer prose inherit UI fonts; selected emoji faces apply only to emoji runs.'
