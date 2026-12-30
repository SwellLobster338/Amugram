$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs') -Raw
$open = [regex]::Match($source, 'private void Search_Click\([\s\S]*?private void Search_LostFocus').Value
$close = [regex]::Match($source, 'private void Search_LostFocus\([\s\S]*?private int _searchRevision').Value
if ($open -notmatch 'if \(ChatSearchPanel != null\)\s*\{\s*_searchHidRootHeader = true;\s*ChatSearchPanel.Visibility = Visibility.Collapsed;') { throw 'Root search header must hide for all tabs' }
if ($close -notmatch 'if \(_searchHidRootHeader\)[\s\S]*?_searchHidRootHeader = false;[\s\S]*?SelectedRootTab == 0 && _chatSearchCompact[\s\S]*?ChatSearchPanel|if \(_searchHidRootHeader\)[\s\S]*?ChatSearchPanel.Visibility = SelectedRootTab == 0 && _chatSearchCompact') { throw 'Root search header must restore according to current tab' }
Write-Output 'PASS: root search header lifetime'

if ($source -notmatch 'private void SetChatSearchHeaderCompact\(bool compact, double verticalOffset\)\s*\{\s*if \(SelectedRootTab != 0 \|\| IsChatSearchActive \|\| _searchHidRootHeader\)\s*return;') { throw 'Queued header transitions must not reveal active search' }
Write-Output 'PASS: stale header transition guarded'
