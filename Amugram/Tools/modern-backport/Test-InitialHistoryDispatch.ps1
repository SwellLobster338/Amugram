$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '../../Amugram/ViewModels/DialogViewModel.cs')))
$start = $source.IndexOf('private async Task LoadInitialHistoryAsync(')
$end = $source.IndexOf('public override void OnNavigatingFrom(', $start)
if ($start -lt 0 -or $end -le $start) { throw 'Initial history dispatch helper is missing.' }
$helper = $source.Substring($start, $end - $start)
foreach ($required in @('DialogType.History', 'CoreDispatcherPriority.Low', '_chat?.Id != chatId', '_threadId != threadId',
    '_forumThreadId != forumThreadId', 'await LoadMessageSliceAsync(null, maxId, alignment, pixel)')) {
    if (-not $helper.Contains($required)) { throw "Missing initial history contract: $required" }
}
if ($helper.IndexOf('CoreDispatcherPriority.Low') -gt $helper.IndexOf('await LoadMessageSliceAsync')) {
    throw 'History must be dispatched after the initial page work.'
}
foreach ($required in @('LoadInitialHistoryAsync(chat.Id, _threadId, start, VerticalAlignment.Bottom, pixel)',
    'LoadInitialHistoryAsync(chat.Id, _threadId, start, VerticalAlignment.Bottom)',
    'LoadInitialHistoryAsync(chat.Id, _threadId, lastReadMessageId, VerticalAlignment.Top)')) {
    if (-not $source.Contains($required)) { throw "Initial history destination missing: $required" }
}
'PASS: initial history keeps its destination and checks the active chat after dispatch.'
