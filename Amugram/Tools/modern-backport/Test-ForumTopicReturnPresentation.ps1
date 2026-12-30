$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '../../Amugram/Views/ForumTopicsPage.xaml.cs')))
$navigation = $source.Substring($source.IndexOf('protected override async void OnNavigatedTo('),
    $source.IndexOf('protected override void OnNavigatedFrom(') - $source.IndexOf('protected override async void OnNavigatedTo('))
if ($navigation.IndexOf('LoadTopicsAsync(string.Empty)') -gt $navigation.IndexOf('await CanManageTopicsAsync(chat)')) {
    throw 'Topic loading must start before the permission lookup completes.'
}
if ($navigation.IndexOf('ChangeView(') -gt $navigation.IndexOf('await RefreshVisibleTopicStateAsync()')) {
    throw 'Restore the scroll position before waiting for a refresh.'
}
foreach ($required in @('_topicUpdates == null || chatId != _chatId', '!Topics[index].HasSamePresentation(item)',
    '!existing.HasSamePresentation(item)', 'Sender == other.Sender', 'Preview == other.Preview',
    'UnreadCount == other.UnreadCount', 'CustomEmojiId == other.CustomEmojiId')) {
    if (-not $source.Contains($required)) { throw "Missing topic refresh contract: $required" }
}
'PASS: topic loading and scroll restoration do not wait for refresh, and unchanged rows are retained.'
