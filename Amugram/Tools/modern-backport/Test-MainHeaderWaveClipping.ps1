$ErrorActionPreference = 'Stop'
$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml'
$xaml = Get-Content $xamlPath -Raw
[xml]$xml = $xaml
$header = [regex]::Match($xaml, '<controls:MasterDetailView\.MasterHeader>[\s\S]*?</controls:MasterDetailView\.MasterHeader>').Value
if ($header -notmatch '<Grid Grid\.Row="1" Background="{ThemeResource PageHeaderBackgroundBrush}">') { throw 'Header area must have an opaque themed surface behind the wave' }
$code = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs') -Raw
if ($code -notmatch 'private void UpdateClientLogoVisibility\(\)\s*\{\s*ClientLogo\.Visibility = SelectedRootTab == 0 && _isArchiveView\s*\? Visibility\.Collapsed\s*: Visibility\.Visible;') { throw 'Archive title must use a clear surface while main title keeps the wave' }
if ($code -notmatch '_isArchiveView = chatList is ChatListArchive;\s*ViewModel\.SetFolder\(chatList\);\s*UpdateClientLogoVisibility\(\);') { throw 'Archive changes must update the header decoration' }
Write-Output 'PASS: opaque header and archive title surface'
