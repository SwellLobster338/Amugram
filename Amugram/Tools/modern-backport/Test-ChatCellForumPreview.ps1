$ErrorActionPreference = 'Stop'

$cellPath = Join-Path $PSScriptRoot '../../Amugram/Controls/Cells/ChatCell.xaml.cs'
$cell = [IO.File]::ReadAllText((Resolve-Path $cellPath))

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function ExtractMethod([string]$source, [string]$signature) {
    $start = $source.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Method not found: $signature" }

    $open = $source.IndexOf('{', $start)
    if ($open -lt 0) { throw "Method body not found: $signature" }

    $depth = 1
    $index = $open + 1
    while ($index -lt $source.Length -and $depth -gt 0) {
        if ($source[$index] -eq '{') { $depth++ }
        elseif ($source[$index] -eq '}') { $depth-- }
        $index++
    }

    if ($depth -ne 0) { throw "Unbalanced method body: $signature" }
    return $source.Substring($start, $index - $start)
}

$forumMode = ExtractMethod $cell 'private void UpdateForumMode(Chat chat, bool loadTopics = true)'
$loadTopics = ExtractMethod $cell 'private async void UpdateForumTopicsAsync(Chat chat)'
$applyTopics = ExtractMethod $cell 'private void ApplyForumTopics(long chatId, int generation, IList<ForumTopicPreview> topics)'
$photo = ExtractMethod $cell 'public void UpdateChatPhoto(Chat chat)'
$archiveRow = ExtractMethod $cell 'public void UpdateChatList(IProtoService protoService, IChatListDelegate delegato, ChatList chatList)'
$mockup = ExtractMethod $cell 'public void Mockup(ChatType type, int color, string title, string from, string message, bool sent, int unread, bool muted, bool pinned, DateTime date, bool online = false)'
$photoFingerprintReset = ExtractMethod $cell 'private void ResetChatPhotoFingerprint()'
$fileUpdate = ExtractMethod $cell 'public void UpdateFile(Chat chat, File file)'
$online = ExtractMethod $cell 'private void UpdateOnlineBadge(bool visible)'

Require ($cell.Contains('private const int ForumPreviewCacheLimit = 128;') -and
    $cell.Contains('Dictionary<long, ForumPreviewCacheEntry> _forumPreviewCache')) `
    'Forum preview caching must stay bounded in the recycled-cell implementation.'
Require ($loadTopics.Contains('TotalSeconds < 30') -and $loadTopics.Contains('lock (_forumPreviewSync)')) `
    'The forum preview cache must use its short TTL and synchronize shared access.'
Require ($loadTopics.Contains('if (_forumPreviewLoadingChatId == chatId && _forumPreviewLoadingGeneration == _forumPreviewGeneration)') -and
    $loadTopics.Contains('var generation = ++_forumPreviewGeneration;')) `
    'Repeated updates for the same row must reuse the in-flight request and protect its generation.'
Require ($loadTopics.Contains('new GetForumTopics(chatId, string.Empty, 0, 0, 0, 5)') -and
    $loadTopics.Contains('if (items.Count >= 5)')) `
    'The chat-row preview must request and retain no more than five topics.'
Require ($loadTopics.Contains('if (entry.Value.UpdatedAt < oldestUpdatedAt)') -and
    $loadTopics.Contains('_forumPreviewCache.Remove(oldestChatId)')) `
    'The cache must evict the oldest entry when it exceeds its configured limit.'
Require ($loadTopics.Contains('catch') -and $loadTopics.Contains('decorative in the chat list')) `
    'A failed decorative forum preview request must not disrupt the chat row.'
Require ($forumMode.Contains('InvalidateForumPreviewRequest();') -and
    $forumMode.Contains('ClearForumTopics();')) `
    'Switching to a non-forum chat must invalidate pending topic work and clear the previous row.'
Require ($applyTopics.Contains('!_isForum || _chat == null || _chat.Id != chatId || generation != _forumPreviewGeneration')) `
    'A recycled row must reject a forum response for another chat or generation.'
Require ($applyTopics.IndexOf('AreForumTopicsEqual(_forumDisplayedTopics, topics)', [StringComparison]::Ordinal) -lt
    $applyTopics.IndexOf('ForumTopicsPanel.Children.Clear();', [StringComparison]::Ordinal)) `
    'An unchanged topic preview must return before clearing and recreating its XAML children.'
Require ($applyTopics.Contains('_forumDisplayedTopics = topics?.ToList();')) `
    'Displayed topic state must be copied instead of retaining a mutable response list.'
Require ($archiveRow.Contains('UpdateForumMode(null, false);') -and
    $archiveRow.Contains('BriefInfo.Visibility = Visibility.Visible;') -and
    $archiveRow.Contains('BriefRichInfo.Visibility = Visibility.Collapsed;')) `
    'Recycling a forum chat cell for the archive row must cancel/clear the preview and restore the row brief layout.'
Require ($archiveRow.IndexOf('UpdateForumMode(null, false);', [StringComparison]::Ordinal) -lt
    $archiveRow.IndexOf('TitleLabel.Text = Strings.Resources.ArchivedChats;', [StringComparison]::Ordinal)) `
    'The recycled archive row must invalidate its forum preview before updating its visible content.'

$photoFingerprint = @(
    'ReferenceEquals(_photoProtoService, protoService)',
    '_photoChatId == (chat?.Id ?? 0)',
    '_photoChatFileId == chatPhotoId',
    '_photoUserFileId == userPhotoId',
    'string.Equals(_photoTitle, title, StringComparison.Ordinal)',
    '_photoIsSavedMessages == isSavedMessages',
    '_photoIsReplies == isReplies'
)
foreach ($condition in $photoFingerprint) {
    Require ($photo.Contains($condition)) "Avatar rebinding fingerprint is missing '$condition'."
}
Require ($photo.IndexOf('return;', [StringComparison]::Ordinal) -lt
    $photo.IndexOf('Photo.SetChat(protoService, chat, 48);', [StringComparison]::Ordinal)) `
    'An identical avatar binding must return before scheduling another image binding.'
foreach ($field in @(
    '_photoProtoService = null;',
    '_photoChatId = long.MinValue;',
    '_photoChatFileId = int.MinValue;',
    '_photoUserFileId = int.MinValue;',
    '_photoTitle = null;',
    '_photoIsSavedMessages = false;',
    '_photoIsReplies = false;'
)) {
    Require ($photoFingerprintReset.Contains($field)) "Avatar fingerprint reset is missing '$field'."
}
Require ($archiveRow.IndexOf('ResetChatPhotoFingerprint();', [StringComparison]::Ordinal) -lt
    $archiveRow.IndexOf('Photo.Source =', [StringComparison]::Ordinal)) `
    'Recycling an archive row must invalidate the chat avatar fingerprint before setting its glyph.'
Require ($mockup.IndexOf('ResetChatPhotoFingerprint();', [StringComparison]::Ordinal) -lt
    $mockup.IndexOf('Photo.Source =', [StringComparison]::Ordinal)) `
    'Recycling a mockup row must invalidate the chat avatar fingerprint before setting its placeholder.'
Require ($fileUpdate.Contains('UpdateAvatarFallback(chat);') -and
    -not $fileUpdate.Contains('Photo.SetChat(')) `
    'A file progress update must not rebind the cell over its own completed avatar subscription.'

Require ($online.Contains('_onlineBadgeVisible == visible && OnlineBadge.Visibility == Visibility.Visible') -and
    $online.IndexOf('return;', [StringComparison]::Ordinal) -lt
    $online.IndexOf('CreateVector3KeyFrameAnimation()', [StringComparison]::Ordinal)) `
    'An unchanged online state must skip composition animation allocation.'

'PASS: forum previews deduplicate in-flight requests, reject stale recycled-row responses, cap topic/cache work, clean up on archive-row reuse, preserve unchanged XAML, and avatar placeholder overrides invalidate stale recycled-cell bindings.'
