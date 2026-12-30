$ErrorActionPreference = 'Stop'
$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml'
$xaml = Get-Content $xamlPath -Raw
[xml]$xml = $xaml
$match = [regex]::Match($xaml, '<Grid x:Name="ChatSearchPanel"[\s\S]*?</Grid>')
if (-not $match.Success) { throw 'Chat search panel is missing' }
$panel = $match.Value
if ($panel -match '<Grid\s(?!x:Name="ChatSearchPanel")' -or $panel -notmatch 'Height="48"' -or
    $panel -notmatch 'MinHeight="48"' -or
    $panel -notmatch 'Margin="12,12,12,8"' -or
    $panel -notmatch 'AutomationProperties\.Name="{CustomResource Search}"') {
    throw 'Chat search needs a single responsive surface and a full 48px touch target'
}
if ($panel -notmatch 'SystemControlBackgroundChromeMediumLowBrush' -or
    $panel -notmatch 'SystemControlForegroundBaseMediumBrush') { throw 'Search surface must use shared theme resources' }
$archive = [regex]::Match($xaml, '<Grid x:Name="ArchivedChatsPresenter"[^>]*>')
if (-not $archive.Success -or $archive.Value -notmatch 'Margin="0,8,0,8"') {
    throw 'Archive row needs 8px spacing above and below in both expanded and compact states'
}
$code = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs') -Raw
if ($code -notmatch 'SearchField\.Focus\(FocusState\.Keyboard\)' -or
    $code -notmatch 'SearchField\.Visibility = Visibility\.Collapsed') { throw 'Active and closed search states are missing' }
Write-Output 'PASS: main chat search layout and XAML'

