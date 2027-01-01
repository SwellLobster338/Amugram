param()
$ErrorActionPreference = 'Stop'
$xaml = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml'))
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'))
if ($xaml -notmatch 'x:Name="GlobalGroupCallBar"\s+x:Load="False"') { throw 'Group-call bar must be deferred.' }
$start = $source.IndexOf('internal void UpdateGlobalGroupCallBar()')
$end = $source.IndexOf('private async void GlobalGroupCallMute_Click', $start)
if ($start -lt 0 -or $end -le $start) { throw 'Group-call update not found.' }
$update = $source.Substring($start, $end - $start)
$check = $update.IndexOf('groupCallId == 0 || chatId == 0')
$load = $update.IndexOf('FindName(nameof(GlobalGroupCallBar))')
$title = $update.IndexOf('GlobalGroupCallTitle.Text')
if ($check -lt 0 -or $load -le $check -or $title -le $load) { throw 'Load must follow the active-call check and precede child access.' }
if (!$update.Contains('if (GlobalGroupCallBar != null)') -or !$update.Contains('if (GlobalGroupCallBar == null) return;')) {
    throw 'Missing null guards for deferred controls.'
}
if (!$update.Contains('Visibility.Visible') -or !$update.Contains('Visibility.Collapsed')) { throw 'Visibility handling missing.' }
'PASS: group-call bar is deferred and loaded on demand before child access.'
