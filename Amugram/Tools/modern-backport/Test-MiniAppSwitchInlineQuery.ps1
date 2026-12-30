$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$page = Get-Content (Join-Path $root 'Views/MiniAppPage.cs') -Raw
$route = Get-Content (Join-Path $root 'ViewModels/DialogViewModel.Messages.cs') -Raw
$popup = Get-Content (Join-Path $root 'Views/Popups/SharePopup.xaml.cs') -Raw
$share = Get-Content (Join-Path $root 'ViewModels/ShareViewModel.cs') -Raw
$search = Get-Content (Join-Path $root 'Collections/SearchChatsCollection.cs') -Raw
$messageHelper = Get-Content (Join-Path $root 'Common/MessageHelper.cs') -Raw
$profile = Get-Content (Join-Path $root 'Views/ProfilePage.xaml.cs') -Raw
$delegate = Get-Content (Join-Path $root 'ViewModels/DialogViewModel.Delegate.cs') -Raw
$sharedMedia = Get-Content (Join-Path $root 'ViewModels/Chats/ChatSharedMediaViewModel.cs') -Raw
$profileViewModel = Get-Content (Join-Path $root 'ViewModels/ProfileViewModel.cs') -Raw

foreach ($token in @(
    'web_app_switch_inline_query', 'SwitchInlineQueryAsync(envelope)',
    'private long _sourceChatId', 'data["sourceChatId"] is long sourceChatId',
    '(DateTimeOffset.UtcNow - _lastMiniAppInteraction).TotalSeconds > 10',
    'request.ContainsKey("query")', 'query.Length > 256',
    'request["chat_types"].GetArray()', 'values.Count > 4',
    'value != "users" && value != "bots" && value != "groups" && value != "channels"',
    'generation != _navigationGeneration', 'ReferenceEquals(origin, _origin)',
    'navigation?.NavigateToChat(chat, state: state)',
    'SharePopup.GetForCurrentView().ShowAsync(query, bot, chatTypes,',
    'ReferenceEquals(service, _service));')) {
    if (!$page.Contains($token)) { throw "Missing Mini App switch-inline contract: $token" }
}
foreach ($token in @('"sourceChatId"] = Chat?.Id ?? 0L', '"sourceChatId"] = chat.Id')) {
    if (!$route.Contains($token)) { throw "Missing source chat context: $token" }
}
foreach ($token in @('long sourceChatId = 0', '["sourceChatId"] = sourceChatId')) {
    if (!$messageHelper.Contains($token)) { throw "Missing external link source chat context: $token" }
}
if (!$profile.Contains('["sourceChatId"] = chat.Id')) { throw 'Profile main Mini App must carry its source chat.' }
foreach ($text in @($delegate, $sharedMedia)) {
    if (!$text.Contains('uri, Chat?.Id ?? 0L')) { throw 'Telegram link launch from a chat must preserve source chat context.' }
}
if (!$profileViewModel.Contains('uri, Chat?.Id ?? 0L') -or !$page.Contains('OpenTelegramUrl(service, navigation, target, _sourceChatId)')) {
    throw 'Profile and Mini App link navigation must preserve available source chat context.'
}
if ($popup.IndexOf('public Task<ContentDialogResult> ShowAsync(string query, User bot, IList<string> chatTypes, Func<bool> navigationGuard = null)') -lt 0 -or
    $popup.IndexOf('inlineSwitchChatTypes: ViewModel.SwitchInlineChatTypes') -lt 0) {
    throw 'Share picker must carry and apply Mini App chat type filters to search results.'
}
foreach ($token in @('SwitchInlineChatTypes', 'SearchChatsType.All', '"switch_query"] = _switchInlineQuery ?? _switchInline.Query',
    '!IsAllowedInlineSwitchChat(chat)', 'SwitchInlineNavigationGuard != null && !SwitchInlineNavigationGuard()', '_switchInlineChatTypes.Contains("users")',
    '_switchInlineChatTypes.Contains("bots")',
    '_switchInlineChatTypes.Contains(supergroup.IsChannel ? "channels" : "groups")')) {
    if (!$share.Contains($token)) { throw "Missing share picker filter contract: $token" }
}
foreach ($token in @('IList<string> inlineSwitchChatTypes = null', 'IsAllowedInlineSwitchChat(chat)',
    '_inlineSwitchChatTypes.Contains("users")', '_inlineSwitchChatTypes.Contains("bots")',
    '_inlineSwitchChatTypes.Contains(supergroup.IsChannel ? "channels" : "groups")',
    'IsAllowedInlineSwitchUser(user)', '_inlineSwitchChatTypes.Contains("users")')) {
    if (!$search.Contains($token)) { throw "Missing search-result filter contract: $token" }
}
$start = $page.IndexOf('private async System.Threading.Tasks.Task SwitchInlineQueryAsync(JsonObject envelope)')
$end = $page.IndexOf('private bool IsAllowedWebAppProtocol(', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Mini App switch-inline handler boundary missing.' }
$body = $page.Substring($start, $end - $start)
if ($body.Contains('SendMessage') -or $body.Contains('SendBotInlineResult')) {
    throw 'Switch-inline must only prefill/run inline results and must not send a message.'
}
$switchStart = $share.IndexOf('else if ((_switchInline != null || _switchInlineQuery != null)')
$switchEnd = $share.IndexOf('else if (_package != null)', $switchStart)
if ($switchStart -lt 0 -or $switchEnd -lt 0 -or
    [regex]::Replace($share.Substring($switchStart, $switchEnd - $switchStart), '(?m)^\s*//.*$', '').Contains('NavigationService.GoBack();')) {
    throw 'Picker must not close the Mini App independently of selected-chat navigation.'
}
Write-Output 'PASS: Mini App switch_inline_query uses the source chat for empty types, filters every chooser/search category, guards stale navigation, and never sends automatically.'
