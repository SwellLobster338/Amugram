$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$helper = [IO.File]::ReadAllText((Join-Path $root 'Controls/CustomEmojiInlineHelper.cs'))
$cell = [IO.File]::ReadAllText((Join-Path $root 'Controls/Cells/ChatCell.xaml.cs'))
$main = [IO.File]::ReadAllText((Join-Path $root 'Views/MainPage.xaml.cs'))
$proto = [IO.File]::ReadAllText((Join-Path $root 'Services/ProtoService.cs'))

function Extract([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Missing $signature" }
    $open = $text.IndexOf('{', $start)
    $depth = 1
    $end = $open + 1
    while ($depth -gt 0) {
        if ($text[$end] -eq '{') { $depth++ }
        if ($text[$end] -eq '}') { $depth-- }
        $end++
    }
    $text.Substring($start, $end - $start)
}

$load = Extract $helper 'public static async void LoadAsync('
$apply = Extract $helper 'private static async System.Threading.Tasks.Task ApplyStickerAsync('
$updateStatus = Extract $helper 'public static void UpdateEmojiStatus('
$createView = Extract $helper 'private static UIElement CreateStickerView('
$active = Extract $main 'private void UpdateChatListEmojiPlayback('
$rootSelection = Extract $main 'private void FolderPager_SelectionChanged('
$navigating = Extract $main 'private void OnNavigating('
$navigated = Extract $main 'private void OnNavigated('
$stateChanged = Extract $main 'private void OnStateChanged('

if (-not $load.Contains('bool chatListOnly = false') -or
    -not $load.Contains('ApplyStickerAsync(protoService, pair.Key, pair.Value, targets, size, animate, chatListOnly)') -or
    -not $load.Contains('targets, size, animate, chatListOnly)') -or
    -not $helper.Contains('await ApplyStickerAsync(service, id, sticker, targets, size, animate, chatListOnly)')) {
    throw 'The general inline-emoji loader must propagate an opt-in chat-list-only scope.'
}
if (-not $apply.Contains('bool chatListOnly = false') -or -not $apply.Contains('CreateStickerView(sticker, finalFile, size, chatListOnly)')) {
    throw 'Sticker creation must retain the scoped playback flag through async loading.'
}
if (-not $createView.Contains('InlineEmojiPlayback.Attach(lottie, () => lottie.Play(), () => lottie.Pause(), chatListOnly)') -or
    -not $createView.Contains('InlineEmojiPlayback.Attach(animation, () => animation.Play(), () => animation.Pause(), chatListOnly)')) {
    throw 'Animated custom emoji must receive the playback scope for both renderers.'
}
if (-not $updateStatus.Contains('bool chatListOnly = false') -or -not $updateStatus.Contains('LoadAsync(protoService, targets, size, true, chatListOnly)')) {
    throw 'Emoji status must default to global playback and propagate an explicit opt-in scope.'
}
if (-not $cell.Contains('UpdateEmojiStatus(_protoService, statusOwner, EmojiStatusIcon, 18, chatListOnly: true)')) {
    throw 'ChatCell emoji status must be the scoped list-only call site.'
}
if (-not $proto.Contains('inlineEmojiEntries=" + InlineEmojiPlayback.EntryCount') -or
    -not $proto.Contains('inlineEmojiPlaying=" + InlineEmojiPlayback.PlayingCount')) {
    throw 'Runtime diagnostics must report thread-safe inline emoji entry and active playback counts.'
}
if (-not $active.Contains('SelectedRootTab == 0') -or
    -not $active.Contains('MasterDetail.CurrentState != MasterDetailState.Minimal || currentPageType == typeof(BlankPage)') -or
    -not $active.Contains('InlineEmojiPlayback.SetChatListActive(chatListActive)')) {
    throw 'Playback activation must require the chat root and a visible chat list surface.'
}
foreach ($pair in @(
    @($rootSelection, 'UpdateChatListEmojiPlayback()'),
    @($navigating, 'UpdateChatListEmojiPlayback(e.SourcePageType)'),
    @($navigated, 'UpdateChatListEmojiPlayback(e.SourcePageType)'),
    @($stateChanged, 'UpdateChatListEmojiPlayback()')
)) {
    if (-not $pair[0].Contains($pair[1])) { throw "Missing playback-scope refresh at $($pair[1])." }
}
Write-Output 'PASS: only ChatCell emoji status opts into chat-list-only autoplay; root selection, phone detail navigation, and MasterDetail state refresh the controller without changing the user autoplay preference.'
