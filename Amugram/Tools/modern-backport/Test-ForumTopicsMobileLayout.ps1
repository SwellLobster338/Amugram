$ErrorActionPreference = 'Stop'

$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Views/ForumTopicsPage.xaml'
$codePath = Join-Path $PSScriptRoot '../../Amugram/Views/ForumTopicsPage.xaml.cs'
$xaml = Get-Content -LiteralPath $xamlPath -Raw
$code = Get-Content -LiteralPath $codePath -Raw
[xml]$document = $xaml

function Get-CSharpMethodBody([string]$Source, [string]$Signature) {
    $start = $Source.IndexOf($Signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "C# method was not found: $Signature" }
    $open = $Source.IndexOf('{', $start)
    if ($open -lt 0) { throw "C# method body was not found: $Signature" }

    $depth = 0
    for ($i = $open; $i -lt $Source.Length; $i++) {
        if ($Source[$i] -eq '{') { $depth++ }
        elseif ($Source[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $Source.Substring($open, $i - $open + 1) }
        }
    }

    throw "C# method body is unterminated: $Signature"
}

$customEmojiLoaded = Get-CSharpMethodBody $code 'private void TopicCustomEmoji_Loaded(object sender, RoutedEventArgs e)'
if (-not $customEmojiLoaded.Contains('CreatePlaceholder(item.Initial, 26)')) {
    throw 'A forum topic must retain its initial-letter fallback while a custom icon is loading or unavailable.'
}

foreach ($required in @(
    'ForumSearchInputStyle',
    'Setter Property="MinHeight" Value="48"',
    'Padding="12,4,12,4"',
    'Width="48"',
    'Height="48"',
    'FontSize="16"',
    'FontSize="14"',
    'CornerRadius="24"',
    'IconBackgroundBrush',
    'ThemeResource ApplicationPageBackgroundThemeBrush',
    'ThemeResource SystemControlForegroundBaseHighBrush',
    'TextTrimming="CharacterEllipsis"',
    'Visibility="{Binding UnreadVisibility}"',
    'Visibility="{Binding AttentionVisibility}"',
    'Glyph="&#xE198;"',
    'Visibility="{Binding MutedVisibility}"',
    'Holding="Topic_Holding"',
    'RightTapped="Topic_RightTapped"',
    'AutomationProperties.Name="{Binding AutomationName}"',
    'ContainerContentChanging="TopicsList_ContainerContentChanging"'
)) {
    if (-not $xaml.Contains($required)) { throw "Mobile forum layout contract is missing: $required" }
}

if ($xaml -notmatch 'MinHeight="(?:72|76)"') {
    throw 'Forum topic rows need a compact, stable touch height (72–76 DIP).'
}

if ($xaml -match 'Grid\.Row="2"[\s\S]{0,180}Height="1"') {
    throw 'Forum topic rows should use breathing space instead of a redundant full-width separator.'
}

$titleHierarchy = [regex]::Match($xaml, '<TextBlock\s+Text="\{Binding Name\}"(?<title>[\s\S]*?)</Grid>\s*<TextBlock\s+Grid\.Row="1"')
if (-not $titleHierarchy.Success -or
    $titleHierarchy.Groups['title'].Value -notmatch 'StatusGlyph' -or
    $titleHierarchy.Groups['title'].Value -notmatch 'MutedVisibility') {
    throw 'Pinned/closed and muted indicators must sit beside the topic title, with the time kept in the trailing metadata column.'
}
if ($xaml -notmatch '<ColumnDefinition Width="\*"\s*/>\s*<ColumnDefinition Width="Auto"\s*/>\s*<ColumnDefinition Width="Auto"\s*/>' -or
    $xaml -notmatch 'Grid\.Column="2"') {
    throw 'Topic title and pinned/closed/muted icons must have three explicit columns so status icons stay beside the topic name.'
}

if ($xaml -notmatch '<Grid MinHeight="76" Padding="12,4,12,4"[\s\S]*?<ColumnDefinition Width="60"\s*/>[\s\S]*?<ColumnDefinition Width="\*"\s*/>[\s\S]*?<ColumnDefinition Width="80"\s*/>') {
    throw 'Forum topic rows must retain a touch-safe 76-DIP row and the Android dialog-cell 72-DIP avatar-to-text start (12 + 60 DIP).'
}
if ($xaml -notmatch 'Text="\{Binding Name\}"[\s\S]*?FontSize="16"[\s\S]*?<TextBlock\s+Grid\.Row="1"[\s\S]*?FontSize="14"[\s\S]*?TextTrimming="CharacterEllipsis"') {
    throw 'Forum rows need a clear Android-like title/preview hierarchy with a single-line trimmed preview.'
}

foreach ($required in @(
    'new GetForumTopics(',
    'new CreateForumTopic(',
    'new ToggleForumTopicIsPinned(',
    'new ToggleForumTopicIsClosed(',
    'new DeleteForumTopic(',
    'TopicsList_ItemClick',
    'new EditForumTopic(',
    'Interlocked.Increment(ref _loadGeneration)',
    'generation != Volatile.Read(ref _loadGeneration)',
    'if (item == null || item.IsGeneral)'
)) {
    if (-not $code.Contains($required)) { throw "Existing forum behavior is missing: $required" }
}
if ($code -notmatch 'public string AutomationName[\s\S]*?UnreadCount[\s\S]*?UnreadMentionCount[\s\S]*?UnreadReactionCount[\s\S]*?Sender[\s\S]*?Preview[\s\S]*?Time') {
    throw 'Forum topic accessibility summary must include unread and last-message context.'
}
if ($code -notmatch 'GetString\("NewMessages",\s*UnreadCount\)') {
    throw 'Forum topic accessibility summary must use localized plural text for unread messages.'
}

$topicItemConstructor = Get-CSharpMethodBody $code 'public ForumTopicItem(IProtoService protoService, long chatId, ForumTopic topic)'
foreach ($required in @(
    'topic?.NotificationSettings',
    'notificationSettings.UseDefaultMuteFor',
    'notificationSettings.MuteFor > 0',
    'protoService.GetNotificationSettingsMuteFor(chat)',
    'IsMuted = chat != null'
)) {
    if (-not $topicItemConstructor.Contains($required)) {
        throw "Topic mute indicator must resolve both per-topic and inherited forum settings: $required"
    }
}
if ($code -notmatch 'public Visibility MutedVisibility => IsMuted \? Visibility\.Visible : Visibility\.Collapsed;') {
    throw 'Muted topic notification state must be exposed to the topic row.'
}

$loadMethod = Get-CSharpMethodBody $code 'private async Task LoadTopicsAsync(string query, bool append = false)'
foreach ($required in @(
    'append && (_isLoadingTopics || !_hasMoreTopics)',
    'Interlocked.Increment(ref _loadGeneration)',
    'generation != Volatile.Read(ref _loadGeneration)',
    'var normalizedQuery = (query ?? string.Empty).Trim()',
    'new GetForumTopics(',
    'previousDate, previousMessageId, previousTopicId, 100',
    'Topics.Add(item)',
    '_nextOffsetDate = topics.NextOffsetDate',
    '_hasMoreTopics = topics.Topics.Count > 0',
    'generation == Volatile.Read(ref _loadGeneration)'
)) {
    if (-not $loadMethod.Contains($required)) {
        throw "Latest-query loading contract is missing: $required"
    }
}

$pagingMethod = Get-CSharpMethodBody $code 'private void TopicsList_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)'
foreach ($required in @(
    '_activeQuery',
    '_hasMoreTopics',
    '_isLoadingTopics',
    'Topics.Count - 5',
    'LoadTopicsAsync(_activeQuery, true)'
)) {
    if (-not $pagingMethod.Contains($required)) {
        throw "Incremental forum pagination contract is missing: $required"
    }
}
if ($loadMethod -match 'for\s*\(int page\s*=\s*0;\s*page\s*<\s*12') {
    throw 'The initial forum load must not eagerly fetch up to twelve pages.'
}

$searchMethod = Get-CSharpMethodBody $code 'private async void SearchBox_TextChanged(object sender, TextChangedEventArgs e)'
foreach ($required in @(
    'if (query.Length == 0)',
    'await LoadTopicsAsync(query)'
)) {
    if (-not $searchMethod.Contains($required)) {
        throw "Immediate local forum-topic search contract is missing: $required"
    }
}
if ($xaml.Contains('ClearSearchButton') -or $xaml.Contains('ClearSearch_Click') -or $code.Contains('ClearSearch_Click')) {
    throw 'Forum search must keep a single clear affordance: the TextBox built-in clear button.'
}

if ($loadMethod -notmatch 'if\s*\(normalizedQuery\.Length > 0\)[\s\S]*?_allTopics\.Where[\s\S]*?Topics\.Add\(cachedTopic\)[\s\S]*?foreach \(var item in result\) Topics\.Add\(item\)') {
    throw 'Remote forum search must merge/dedupe the server page with locally seeded topic hits.'
}
if ($loadMethod -notmatch 'if \(normalizedQuery\.Length == 0\) _allTopics\.Clear\(\)') {
    throw 'Clearing/new full-topic search must reset the cached page base.'
}

$navigationMethod = Get-CSharpMethodBody $code 'protected override async void OnNavigatedTo(NavigationEventArgs e)'
if ($code -notmatch 'NavigationCacheMode = NavigationCacheMode\.Enabled' -or
    $navigationMethod -notmatch 'e\.NavigationMode == NavigationMode\.Back[\s\S]*?Topics\.Count > 0[\s\S]*?if \(!returningToSameForum\)[\s\S]*?LoadTopicsAsync\(string\.Empty\)') {
    throw 'Back navigation to the same forum must retain the cached topic list, query and scroll state.'
}

$manageMethod = Get-CSharpMethodBody $code 'private void ShowTopicMenu(FrameworkElement target, ForumTopicItem item)'
if ($manageMethod -notmatch 'if\s*\(!item\.IsGeneral\)[\s\S]*?var close[\s\S]*?var delete') {
    throw 'Close and delete actions must remain restricted to non-General topics.'
}
if ($manageMethod -notmatch 'var mute\s*=\s*new MenuFlyoutItem[\s\S]*?IsTopicMuted\(item\)[\s\S]*?mute\.Click[\s\S]*?ToggleTopicMutedAsync\(item\)[\s\S]*?menu\.Items\.Add\(mute\)') {
    throw 'Every topic context menu must expose the correct mute/unmute action.'
}
if ($manageMethod -match 'MarkTopicUnread|Unread.*Click|Toggle.*Unread') {
    throw 'Forum context menu must not add an unsupported mark-unread action.'
}

$mutedMethod = Get-CSharpMethodBody $code 'private bool IsTopicMuted(ForumTopicItem item)'
foreach ($required in @('settings.UseDefaultMuteFor', 'settings.MuteFor > 0', 'GetNotificationSettingsMuteFor(chat)')) {
    if (-not $mutedMethod.Contains($required)) {
        throw "Topic mute state must resolve default/chat settings: $required"
    }
}

$toggleMuteMethod = Get-CSharpMethodBody $code 'private async Task ToggleTopicMutedAsync(ForumTopicItem item)'
foreach ($required in @(
    'item == null || item.MessageThreadId == 0',
    'if (current == null)',
      'var settings = new ChatNotificationSettings(',
      'current.UseDefaultSound, current.SoundId',
      'current.UseDefaultShowPreview, current.ShowPreview',
      'current.UseDefaultMuteStories, current.MuteStories',
      'current.UseDefaultStorySound, current.StorySoundId',
      'current.UseDefaultShowStoryPoster, current.ShowStoryPoster',
    'settings.UseDefaultMuteFor = false',
    'IsTopicMuted(item) ? 0 : int.MaxValue',
    'new SetForumTopicNotificationSettings(',
    'unchecked((int)item.MessageThreadId)',
    'response is Error error',
    'response is Ok'
)) {
    if (-not $toggleMuteMethod.Contains($required)) {
        throw "Topic mute settings contract is missing: $required"
    }
}

$renameMethod = Get-CSharpMethodBody $code 'private async Task EditTopicAsync(ForumTopicItem item)'
foreach ($required in @(
    'if (!_canManageTopics || item == null || item.IsGeneral)',
    'new EditForumTopic(',
    'name,',
    'item.CustomEmojiId'
)) {
    if (-not $renameMethod.Contains($required)) {
        throw "Topic rename permission/preservation contract is missing: $required"
    }
}

$pinMethod = Get-CSharpMethodBody $code 'private async Task ToggleTopicPinnedAsync(ForumTopicItem item)'
$closeMethod = Get-CSharpMethodBody $code 'private async Task ToggleTopicClosedAsync(ForumTopicItem item)'
$deleteMethod = Get-CSharpMethodBody $code 'private async Task DeleteTopicAsync(ForumTopicItem item)'
$createMethod = Get-CSharpMethodBody $code 'private async void CreateTopic_Click(object sender, RoutedEventArgs e)'
$paletteMatch = [regex]::Match($code, 'TopicIconColorPalette\s*=\s*\{(?<colors>[\s\S]*?)\};')
if (-not $paletteMatch.Success) { throw 'Topic icon color palette was not found.' }
$palette = [regex]::Matches($paletteMatch.Groups['colors'].Value, '0x[0-9A-Fa-f]{6}') |
    ForEach-Object { [Convert]::ToInt32($_.Value.Substring(2), 16) }
if ($palette.Count -ne 6 -or ($palette | Select-Object -Unique).Count -ne 6) {
    throw 'Topic color palette must contain six distinct API-supported choices.'
}
$allowedPalette = @(0x6FB9F0, 0xFFD67E, 0xCB86DB, 0x8EEE98, 0xFF93B2, 0xFB6F5F)
if (($palette -join ',') -ne ($allowedPalette -join ',')) {
    throw 'Topic color palette must match Telegram API-supported colors in the intended order.'
}
if ($palette[0] -ne 0x6FB9F0) { throw 'The default topic icon color changed unexpectedly.' }

foreach ($required in @(
    'var selectedColor = TopicIconColorPalette[0]',
    'foreach (var color in TopicIconColorPalette)',
    'Width = 48',
    'Height = 48',
    'Tag = color',
    'selectedColor = color',
    'new ForumTopicIcon(selectedColor, 0)'
)) {
    if (-not $createMethod.Contains($required)) {
        throw "Topic icon color selection contract is missing: $required"
    }
}

if ($createMethod -notmatch 'if\s*\(response is Ok\)[\s\S]*?SearchBox\.Text = string\.Empty[\s\S]*?await LoadTopicsAsync\(string\.Empty\)') {
    throw 'Topic creation must clear search and refresh only after explicit TDLib Ok.'
}

foreach ($entry in @(
    @{ Name = 'rename'; Body = $renameMethod },
    @{ Name = 'pin'; Body = $pinMethod },
    @{ Name = 'close'; Body = $closeMethod },
    @{ Name = 'delete'; Body = $deleteMethod },
    @{ Name = 'create'; Body = $createMethod }
)) {
    if ($entry.Body -notmatch 'response is Error error[\s\S]*?ShowTopicErrorAsync') {
        throw "Topic $($entry.Name) action must show the TDLib error to the user."
    }
    if ($entry.Body -notmatch 'response is Ok') {
        throw "Topic $($entry.Name) action must refresh only after explicit TDLib success."
    }
}

$errorMethod = Get-CSharpMethodBody $code 'private static async Task ShowTopicErrorAsync(string title, Error error)'
$errorDisplayMethod = Get-CSharpMethodBody $code 'private static async Task ShowTopicErrorAsync(string title, string message)'
if ($errorMethod -notmatch 'ShowTopicErrorAsync\(title, error\.Message\)' -or
    $errorDisplayMethod -notmatch 'Content\s*=\s*message') {
    throw 'Topic action error dialog must show TDLib error details.'
}

foreach ($required in @('new CreateForumTopic(', 'SearchBox.Text = string.Empty', 'await LoadTopicsAsync(string.Empty)')) {
    if (-not $createMethod.Contains($required)) {
        throw "Topic creation/refresh contract is missing: $required"
    }
}

$navigationMethod = Get-CSharpMethodBody $code 'private void TopicsList_ItemClick(object sender, ItemClickEventArgs e)'
if ($navigationMethod -notmatch 'Navigate\(typeof\(ChatThreadPage\),\s*\$"\{_chatId\};\{item\.MessageThreadId\}"\)') {
    throw 'Topic row must navigate to its chat and forum topic id.'
}

$topicTimeMethod = Get-CSharpMethodBody $code 'internal static string FormatTopicTime(int unixTime)'
foreach ($required in @(
    'if (unixTime <= 0)',
    'DateTimeOffset.FromUnixTimeSeconds(unixTime).ToLocalTime()',
    'if (valueDate == today)',
    'date.ToString("HH:mm")',
    'valueDate >= today.AddDays(-6)',
    'date.ToString("ddd")',
    'date.ToString("d")'
)) {
    if (-not $topicTimeMethod.Contains($required)) {
        throw "Topic last-message time must follow Telegram day/week formatting: $required"
    }
}
if ((Get-CSharpMethodBody $code 'public string Time') -notmatch 'FormatTopicTime\(message.Date\)') {
    throw 'Topic row must use the localized day/week-aware message time.'
}

Write-Output 'PASS: forum touch layout, latest-query handling, General invariants, management permission, rename/create refresh, and topic navigation contracts.'
