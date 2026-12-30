$ErrorActionPreference = 'Stop'

$mainPagePath = Join-Path $PSScriptRoot '..\..\Amugram\Views\MainPage.xaml.cs'
$mainPage = Get-Content -LiteralPath $mainPagePath -Raw
$rootPagePath = Join-Path $PSScriptRoot '..\..\Amugram\Views\Host\RootPage.xaml.cs'
$rootPage = Get-Content -LiteralPath $rootPagePath -Raw

if (-not $mainPage.Contains('private bool _archivePreviewStartupReady;') -or
    -not $mainPage.Contains('private bool _archivePreviewUpdateQueued;') -or
    -not $mainPage.Contains('private bool _archivePreviewUpdateRequested;') -or
    -not $mainPage.Contains('private int _archivePreviewUpdateVersion;')) {
    throw 'Archive preview deferral must track startup readiness, coalescing, pending refresh and lifecycle generation.'
}

if ($mainPage -notmatch 'private void RequestArchivePreviewUpdate\(\)[\s\S]{0,800}if \(!_archivePreviewStartupReady \|\| _archivePreviewUpdateQueued\) return;[\s\S]{0,300}Dispatcher\.RunIdleAsync\(_ =>') {
    throw 'Archive preview must wait for the startup visibility gate and run once the UI dispatcher is idle.'
}

if ($mainPage -notmatch 'private void RequestArchivePreviewUpdate\(\)[\s\S]{0,1600}_archivePreviewUpdateRequested = false;[\s\S]{0,300}ArchivedChats\.UpdateChatList\(ViewModel\.ProtoService, ViewModel\.Chats, new ChatListArchive\(\)\);') {
    throw 'The deferred callback must consume the pending refresh and populate the archive row from the current canonical list.'
}

if ($mainPage -notmatch 'public void OnAuthorizationReady\(\)[\s\S]{0,350}_archivePreviewStartupReady = true;[\s\S]{0,200}RequestArchivePreviewUpdate\(\);') {
    throw 'Cold startup must release the archive preview after RootPage reports visible startup content.'
}

if ($rootPage -notmatch 'mainPage\.OnAuthorizationReady\(\);[\s\S]{0,650}StartupOverlay\.Visibility = Visibility\.Collapsed;') {
    throw 'The deferred archive callback must be posted before RootPage removes its overlay, so RunIdleAsync can wait until that callback returns.'
}

if ($mainPage -notmatch 'var wasUnloaded = _unloaded;[\s\S]{0,350}if \(wasUnloaded\)[\s\S]{0,200}_archivePreviewStartupReady = true;') {
    throw 'Cached MainPage re-entry must restore the visibility gate so its archive preview eventually refreshes.'
}

if ($mainPage -notmatch 'if \(\(item\.Value & ChatRowUpdate\.Archive\) != 0\)[\s\S]{0,140}RequestArchivePreviewUpdate\(\);') {
    throw 'Archive updates received while startup is pending must be retained for the deferred refresh.'
}

if ($mainPage -notmatch '_archivePreviewUpdateVersion\+\+;') {
    throw 'Unloading must invalidate a queued callback so it cannot update a detached page.'
}

$directUpdateCount = ([regex]::Matches($mainPage, 'ArchivedChats\.UpdateChatList\(ViewModel\.ProtoService, ViewModel\.Chats, new ChatListArchive\(\)\);')).Count
if ($directUpdateCount -ne 1) {
    throw "Expected one archive preview mutation site inside the deferred callback, found $directUpdateCount."
}

'PASS: Startup archive preview requests coalesce behind the visible-content gate and eventually update from the canonical archive list.'
