$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$theme = Get-Content -LiteralPath (Join-Path $root 'Amugram/Common/Theme.cs') -Raw
$helper = Get-Content -LiteralPath (Join-Path $root 'Amugram/Common/EmojiFontFallback.cs') -Raw
$story = Get-Content -LiteralPath (Join-Path $root 'Amugram/Controls/Messages/Content/StoryContent.cs') -Raw

if (-not $theme.Contains('this.Add("EmojiThemeFontFamily", new FontFamily("XamlAutoFontFamily"))')) {
    throw 'Ordinary XAML text must keep the platform font family.'
}
if (-not $theme.Contains('this.Add("SelectedEmojiFontFamily", CreateEmojiFontFamily(emojiSet.Id, emojiSet.Version))')) {
    throw 'The selected emoji face must remain separate from the ordinary text family.'
}
if (-not $helper.Contains('if (segment.FontFamily != null) run.FontFamily = segment.FontFamily;')) {
    throw 'Only identified emoji runs may receive a selected emoji font.'
}
if (-not $story.Contains('EmojiFontFallback.ApplySelectedEmoji(captionBlock, text)')) {
    throw 'Story captions must use selected emoji glyphs while retaining normal text styling.'
}
$caption = [regex]::Match($story, '(?s)var captionBlock = new TextBlock\s*\{.*?\};').Value
if (-not $caption -or $caption.Contains('FontFamily')) {
    throw 'Story caption prose must inherit the stock XAML font.'
}
Write-Output 'PASS: story prose keeps the stock XAML font and selected emoji stay isolated.'
