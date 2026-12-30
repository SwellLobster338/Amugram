$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'))

function Extract-Method([string]$Text, [string]$Signature) {
    $start = $Text.IndexOf($Signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Missing method: $Signature" }
    $open = $Text.IndexOf('{', $start)
    $depth = 1
    for ($end = $open + 1; $depth -gt 0 -and $end -lt $Text.Length; $end++) {
        if ($Text[$end] -eq '{') { $depth++ }
        elseif ($Text[$end] -eq '}') { $depth-- }
    }
    if ($depth -ne 0) { throw "Unclosed method: $Signature" }
    return $Text.Substring($start, $end - $start)
}

$schedule = Extract-Method $source 'private void ScheduleAdjacentFolderPrefetch()'
$loaded = Extract-Method $source 'private void OnLoaded('
$folders = Extract-Method $source 'public void Handle(UpdateChatFolders update)'
$service = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Services/ProtoService.cs'))

if (!$schedule.Contains('TimeSpan.FromSeconds(1)')) { throw 'Adjacent folder prefetch no longer waits for startup to settle.' }
if (!$schedule.Contains('if (!_unloaded) PrefetchAdjacentFolders()') -or $schedule.Contains('.IsLoaded')) { throw 'Deferred prefetch does not use the 15063-compatible lifecycle flag.' }
if (!$loaded.Contains('var wasUnloaded = _unloaded;') -or !$loaded.Contains('_unloaded = false;')) { throw 'Loaded event does not restore the page lifecycle flag.' }
if (!$loaded.Contains('ScheduleAdjacentFolderPrefetch()') -or $loaded.Contains('PrefetchAdjacentFolders()')) { throw 'MainPage load still performs eager folder prefetch.' }
if (!$folders.Contains('ScheduleAdjacentFolderPrefetch()') -or $folders.Contains('PrefetchAdjacentFolders()')) { throw 'Folder updates still launch eager prefetch requests.' }
if (!$schedule.Contains('_folderPrefetchTimer.Stop();') -or !$schedule.Contains('_folderPrefetchTimer.Start();')) { throw 'Repeated requests do not coalesce through the one-shot timer.' }
if ($service.Contains('GetChatListAsync(new ChatListArchive(), 0, 6)')) { throw 'Archive preview still competes with the authorization/main-list startup path.' }
if (!$source.Contains('private async Task PrefetchArchivePreviewAsync()') -or !$source.Contains('GetChatListAsync(new ChatListArchive(), 0, 6)')) { throw 'Archive preview is not retained as a deferred background request.' }

'PASS: adjacent-folder TDLib requests are coalesced and deferred until after main content settles.'
