$ErrorActionPreference = 'Stop'

$path = Join-Path $PSScriptRoot '../../Amugram/ViewModels/BasicGroups/BasicGroupCreateStep1ViewModel.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $path))
$sharePath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/ShareViewModel.cs'
$share = [IO.File]::ReadAllText((Resolve-Path $sharePath))
$searchPath = Join-Path $PSScriptRoot '../../Amugram/Collections/SearchChatsCollection.cs'
$search = [IO.File]::ReadAllText((Resolve-Path $searchPath))
$addStart = $source.IndexOf('private async void AddExecute()', [StringComparison]::Ordinal)
$addEnd = $source.IndexOf('public RelayCommand SendCommand', $addStart, [StringComparison]::Ordinal)
$createStart = $source.IndexOf('private async Task CreateBasicGroupAsync()', [StringComparison]::Ordinal)
$createEnd = $source.IndexOf('public RelayCommand<StorageMedia> EditPhotoCommand', $createStart, [StringComparison]::Ordinal)
if ($addStart -lt 0 -or $addEnd -lt $addStart -or $createStart -lt 0 -or $createEnd -lt $createStart) {
    throw 'Group creation participant selection flow was not found.'
}
$add = $source.Substring($addStart, $addEnd - $addStart)
$create = $source.Substring($createStart, $createEnd - $createStart)

if ($add -notmatch 'SearchChatsType\.GroupParticipants' -or
    $add -notmatch 'GetParticipantChats\(\)\.Select\(x => x\.Id\)' -or
    $add -notmatch 'chats\.Where\(IsValidParticipantChat\)') {
    throw 'The group picker must request the filtered mode, preselect valid members and filter returned selections.'
}
if ($source -notmatch 'private bool IsValidParticipantChat\(Chat chat\)' -or
    $source -notmatch 'chat\?\.Type is ChatTypePrivate' -or
    $source -notmatch 'privateChat\.UserId == CacheService\.Options\.MyId' -or
    $source -notmatch 'privateChat\.UserId == 777000' -or
    $source -notmatch 'user\?\.Type is UserTypeRegular && !user\.IsSupport') {
    throw 'Participant eligibility must allow only real regular non-support users, excluding self and Telegram service account.'
}
if ($share -notmatch 'else if \(_searchType == SearchChatsType\.GroupParticipants\)[\s\S]*?IsGroupParticipantChat\(chat\)' -or
    $share -notmatch 'private bool IsGroupParticipantChat\(Chat chat\)' -or
    $share -notmatch 'privateChat\.UserId == CacheService\.Options\.MyId' -or
    $share -notmatch 'privateChat\.UserId == 777000' -or
    $share -notmatch 'user\?\.Type is UserTypeRegular && !user\.IsSupport') {
    throw 'The recent-chat list must hide self, Telegram/support, deleted, bot and non-private peers while preserving regular users.'
}
if ($search -notmatch 'else if \(_type == SearchChatsType\.GroupParticipants\)' -or
    $search -notmatch '_protoService\.Options\.MyId' -or
    $search -notmatch 'privateChat\.UserId == 777000' -or
    $search -notmatch 'user\?\.Type is UserTypeRegular\) \|\| user\.IsSupport' -or
    $search -notmatch '_type != SearchChatsType\.GroupParticipants') {
    throw 'Search results and the Saved Messages synthetic result must use the same safe participant policy.'
}
$contactsStart = $search.IndexOf('else if (phase == 1 && !hasChat && !hasContent', [StringComparison]::Ordinal)
$contactsEnd = $search.IndexOf('else if (phase == 2', $contactsStart, [StringComparison]::Ordinal)
if ($contactsStart -lt 0 -or $contactsEnd -lt $contactsStart) {
    throw 'Global SearchContacts result phase was not found.'
}
$contactsPhase = $search.Substring($contactsStart, $contactsEnd - $contactsStart)
if ($contactsPhase -notmatch 'new SearchContacts\(_query, 100\)' -or
    $contactsPhase -notmatch '_type == SearchChatsType\.GroupParticipants' -or
    $contactsPhase -notmatch 'id == _protoService\.Options\.MyId' -or
    $contactsPhase -notmatch 'id == 777000' -or
    $contactsPhase -notmatch '!\(user\.Type is UserTypeRegular\)' -or
    $contactsPhase -notmatch 'user\.IsSupport' -or
    $contactsPhase -notmatch 'continue;[\s\S]*?_users\.Add\(id\);[\s\S]*?_local\.Add\(new SearchResult\(user') {
    throw 'Global SearchContacts must filter system, self, deleted, bot and support users before adding search rows.'
}
$publicStart = $search.IndexOf('else if (phase == 3', [StringComparison]::Ordinal)
$publicEnd = $search.IndexOf('else if (phase == 4', $publicStart, [StringComparison]::Ordinal)
if ($publicStart -lt 0 -or $publicEnd -lt $publicStart) {
    throw 'Global SearchPublicChats result phase was not found.'
}
$publicPhase = $search.Substring($publicStart, $publicEnd - $publicStart)
if ($publicPhase -notmatch '!hasChat &&[\s\r\n]+!hasContent &&[\s\r\n]+_type != SearchChatsType\.GroupParticipants' -or
    $publicPhase -notmatch 'new SearchPublicChats\(_query, null\)') {
    throw 'Public global results must be disabled only for group participants while remaining available to other picker types.'
}
if ($create -notmatch 'GetParticipantChats\(\)[\s\S]*?Select\(x => \(\(ChatTypePrivate\)x\.Type\)\.UserId\)[\s\S]*?Distinct\(\)' -or
    $create -notmatch 'if \(peers\.Length == 0\)') {
    throw 'Final group creation must independently revalidate/deduplicate participants and reject an empty eligible set.'
}

Write-Output 'New group participant picker excludes self, service, deleted, bot and non-private peers from recent/search lists and creation.'
