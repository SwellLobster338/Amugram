$ErrorActionPreference = 'Stop'
$mainPagePath = Join-Path $PSScriptRoot '..\..\Amugram\Views\MainPage.xaml.cs'
$mainPage = Get-Content -LiteralPath $mainPagePath -Raw

if ($mainPage -match 'Dispatcher\.RunAsync\(CoreDispatcherPriority\.Low,\s*\(\)\s*=>\s*AttachStoriesToChatScrollViewer\(\)\)') {
    throw 'Story ScrollViewer lookup must not requeue itself on the dispatcher.'
}
if (-not $mainPage.Contains('ChatsList.LayoutUpdated += ChatsList_LayoutUpdated;') -or
    -not $mainPage.Contains('ChatsList.LayoutUpdated -= ChatsList_LayoutUpdated;')) {
    throw 'Story ScrollViewer attach retry must wait for and release its layout handler.'
}
if ($mainPage -notmatch 'private void DetachStoriesFromChatScrollViewer\(\)[\s\S]{0,180}StopStoriesScrollViewerAttachRetry\(\);') {
    throw 'Unloading the page must cancel a pending Story ScrollViewer attach retry.'
}
if ($mainPage -notmatch 'private void ChatsList_LayoutUpdated\(object sender, object e\)[\s\S]{0,300}AttachStoriesToChatScrollViewer\(\);') {
    throw 'A completed XAML layout must retry attaching the Story ScrollViewer.'
}

'PASS: Story ScrollViewer attachment waits for layout instead of spinning the dispatcher and cancels its pending handler on detach.'
