$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')).Path
$xaml = Get-Content (Join-Path $root 'Views/MainPage.xaml') -Raw
$code = Get-Content (Join-Path $root 'Views/MainPage.xaml.cs') -Raw
foreach ($name in 'ArchivedChats', 'ArchivedChatsCompact') {
    if ($xaml -notmatch ('(?s)<cells:ChatCell\s+x:Name="' + $name + '"\s+x:Load="False"')) {
        throw "Archive cell $name must be deferred."
    }
    if ($code -notmatch ('FindName\(nameof\(' + $name + '\)\)')) {
        throw "Archive cell $name must be materialized before use."
    }
}
if ($code -notmatch '(?s)EnsureArchivePreviewCells\(\);\s*StartupDiagnostics.Stage\("Main.archivePreview.update.begin"\)' -or
    $code -notmatch '(?s)void ToggleArchive\(\)\s*\{\s*EnsureArchivePreviewCells\(\);' -or
    $code -notmatch 'ArchivedChats\?\.UpdateViewState' -or
    $code -notmatch 'if \(!_archivePreviewStartupReady \|\| _startupChatsGateActive \|\| _archivePreviewUpdateQueued\) return;' -or
    $code -notmatch '(?s)firstRowGate.released.*?if \(_archivePreviewUpdateRequested && _archivePreviewStartupReady\)\s*RequestArchivePreviewUpdate\(\)') {
    throw 'Archive preview initialization or layout guard is missing.'
}
Write-Output 'PASS: archive preview cells are deferred and materialized before updates and animation.'
