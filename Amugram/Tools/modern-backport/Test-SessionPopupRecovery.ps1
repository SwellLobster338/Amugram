$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/Settings/SettingsSessionsViewModel.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))
$pagePath = Join-Path $PSScriptRoot '../../Amugram/Views/Settings/SettingsSessionsPage.xaml'
$page = [IO.File]::ReadAllText((Resolve-Path $pagePath))

if ($source.Contains('new Error(400, Strings.Resources.Loading)')) {
    throw 'A transient TTL selection must not be manufactured into a Loading error.'
}
if (-not $source.Contains('Settings.sessions.error.suppressed=Loading') -or
    -not $source.Contains('return MessagePopup.ShowAsync(message, Strings.Resources.AppName, Strings.Resources.OK);')) {
    throw 'Loading sentinels must be suppressed while actionable session errors remain visible.'
}
if (-not $source.Contains('if (!IsTtlEnabled || index < 0 || index >= _ttlDays.Count) return null;')) {
    throw 'A transient TTL selection must be ignored until active session data is loaded.'
}
if (-not $source.Contains('Settings.sessions.ttl.selection index=')) {
    throw 'TTL selection diagnostics are missing.'
}
if (-not $source.Contains('Settings.sessions.load.result=')) {
    throw 'Active session response diagnostics are missing.'
}

$terminateStart = $source.IndexOf('private async void TerminateOtherExecute()', [StringComparison]::Ordinal)
if ($terminateStart -lt 0) { throw 'Terminate other sessions handler is missing.' }
$terminate = $source.Substring($terminateStart)
if (-not $terminate.Contains('await ShowSessionErrorAsync(error.Message);') -or
    -not $terminate.Contains('catch (Exception ex) { await ShowSessionErrorAsync(ex.Message); }') -or
    -not $terminate.Contains('finally { _editingSession = false; }')) {
    throw 'Terminate other sessions must surface API/transport failures and always release its busy guard.'
}

if (-not $source.Contains('getActiveSessions error ') -or
    -not $source.Contains('SessionsLoadError = string.Equals(error.Message')) {
    throw 'The initial active-session load must retain actionable API errors inline.'
}
$loadStart = $source.IndexOf('private void UpdateSessions()', [StringComparison]::Ordinal)
$loadEnd = $source.IndexOf('public MvxObservableCollection<KeyedList<SessionsGroup, Session>> Items', $loadStart, [StringComparison]::Ordinal)
$loadMethod = $source.Substring($loadStart, $loadEnd - $loadStart)
if ($loadMethod.Contains('ShowSessionErrorAsync') -or $loadMethod.Contains('MessagePopup')) {
    throw 'Opening Devices must not create a modal error/loading popup.'
}
if (-not $source.Contains('IsLoadingSessions = true;') -or
    -not $source.Contains('IsLoadingSessions = false;') -or
    -not $page.Contains('IsActive="{x:Bind ViewModel.IsLoadingSessions, Mode=OneWay}"')) {
    throw 'The Devices page must show real loading progress inline while keeping the page visible.'
}

Write-Output 'Session dialog recovery source contract passed.'
