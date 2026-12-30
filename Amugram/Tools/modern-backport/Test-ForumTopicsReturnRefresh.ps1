$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '../../Amugram/Views/ForumTopicsPage.xaml.cs')))
if ($source -notmatch 'returningToSameForum[\s\S]*?await RefreshVisibleTopicStateAsync\(\)' -or
    $source -notmatch 'RefreshVisibleTopicStateAsync\(\)[\s\S]*?new GetForumTopics\(chatId, query, 0, 0, 0, 100\)' -or
    $source -notmatch 'chatId != _chatId \|\| generation != Volatile.Read\(ref _loadGeneration\)' -or
    $source -notmatch 'Topics\[index\] = replacement') {
    throw 'Returning to a forum must refresh existing topic state without clearing the list.'
}
Write-Output 'Forum return refresh source contract passed.'
