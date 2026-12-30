$ErrorActionPreference = 'Stop'

$rootPath = Join-Path $PSScriptRoot '../../Amugram/Views/Host/RootPage.xaml.cs'
$settingsPath = Join-Path $PSScriptRoot '../../Amugram/Views/SettingsPage.xaml.cs'
$settingsXamlPath = Join-Path $PSScriptRoot '../../Amugram/Views/SettingsPage.xaml'
$root = [IO.File]::ReadAllText((Resolve-Path $rootPath))
$settings = [IO.File]::ReadAllText((Resolve-Path $settingsPath))
$settingsXaml = [IO.File]::ReadAllText((Resolve-Path $settingsXamlPath))
$settingsAppCode = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '../../Amugram/Views/SettingsPage.xaml.cs')))
$appXaml = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '../../Amugram/App.xaml')))
$sessionService = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '../../Amugram/Services/SessionService.cs')))
$locationService = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '../../Amugram/Services/LocationService.cs')))
$secretExample = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '../../Amugram/Constants.Secret.cs.example')))
$upstreamLocationService = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '../../../Unigram/Unigram/Services/LocationService.cs')))
$upstreamSecretExample = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '../../../Unigram/Unigram/Constants.Secret.cs.example')))

if (-not $settings.Contains('AccountHeader.AddHandler(UIElement.PointerPressedEvent') -or
    -not $settings.Contains('AccountHeader.AddHandler(UIElement.PointerReleasedEvent') -or
    -not $settingsXaml.Contains('x:Name="AccountsListCard"') -or
    -not $settingsXaml.Contains('x:Name="AccountsList"') -or
    -not $settingsXaml.Contains('Visibility="Collapsed"')) {
    throw 'The profile header must expand an inline, initially collapsed account list.'
}
if (-not $settings.Contains('AccountsListCard.Visibility = _accountsExpanded ? Visibility.Visible : Visibility.Collapsed;') -or
    -not $settings.Contains('root.AccountSessions') -or
    -not $settings.Contains('if (session.UserId == 0) continue;') -or
    $settings.Contains('session.UserId == 0 ? Strings.Resources.AddAccount') -or
    -not $settings.Contains('as RootPage)?.Switch(session);') -or
    -not $settings.Contains('as RootPage)?.Create();')) {
    throw 'The inline account list must show existing sessions and provide switch/add actions.'
}
if (-not $settingsAppCode.Contains('Style = Application.Current.Resources["EmptyButtonStyle"] as Style,') -or
    -not $settingsAppCode.Contains('Style = Application.Current.Resources["AmugramMobileSecondaryTextStyle"] as Style,') -or
    $settingsAppCode.Contains('Style = Resources["EmptyButtonStyle"] as Style,') -or
    -not $appXaml.Contains('ms-appx:///Common/CommonStyles.xaml') -or
    -not $appXaml.Contains('ms-appx:///Themes/AmugramMobileTokens.xaml')) {
    throw 'Dynamic account-row styles must be resolved from the application dictionaries that define them.'
}
if (-not $root.Contains('public IList<ISessionService> AccountSessions => _lifetime.Items;')) {
    throw 'RootPage must expose the existing per-session collection to the inline account picker.'
}
foreach ($stage in @(
    'e.NavigationMode == NavigationMode.Back && e.Content is BlankPage',
    'activeSession.UserId == 0',
    'previousSession.UserId > 0',
    'SettingsService.Current.PreviousSession',
    'Root.accountEntry.cancel.restore.queued:session=',
    'Root.accountEntry.cancel.restore:session=',
    'Switch(returnSession);'
)) {
    if (-not $root.Contains($stage)) { throw "Account-entry cancellation must restore the prior signed-in session: $stage" }
}
if (-not $settings.Contains('PhoneNumber.Format(user.PhoneNumber)') -or
    -not $settings.Contains('user.GetActiveUsername()') -or
    -not $settings.Contains('AccountDetails.Text = hasUsername ? "@" + username : string.Empty;') -or
    -not $settingsXaml.Contains('x:Name="AccountDetails"')) {
    throw 'The signed-in profile header must display formatted phone and available username.'
}

$switchFrameAssignment = $root.LastIndexOf('Navigation.Content = service.Frame;', [StringComparison]::Ordinal)
$watchdogRestart = $root.IndexOf('StartAuthorizationWatchdog();', $switchFrameAssignment, [StringComparison]::Ordinal)
if ($switchFrameAssignment -lt 0 -or $watchdogRestart -lt 0 -or $watchdogRestart -gt $switchFrameAssignment + 300) {
    throw 'Switch must restart the authorization watchdog after assigning the selected session frame.'
}
if (-not $root.Contains('StopAuthorizationWatchdog();') -or
    -not $root.Contains('_authorizationWatchdog.Tick -= _authorizationWatchdogTick;') -or
    -not $root.Contains('navigationService.Handle(state);')) {
    throw 'The watchdog must detach prior ticks and route delayed authorization state through the selected frame.'
}
if (-not $sessionService.Contains('var initializationTask = concreteProtoService?.InitializationTask;') -or
    -not $sessionService.Contains('Services.session.initialUnreadCount.deferred:') -or
    -not $sessionService.Contains('await initializationTask.ConfigureAwait(false);') -or
    -not $sessionService.Contains('CacheService.GetUnreadCount(new ChatListMain())')) {
    throw 'A newly created session must defer its initial unread query until TDLib client initialization completes.'
}
if (-not $locationService.Contains('Constants.FoursquareClientId') -or
    -not $locationService.Contains('Constants.FoursquareClientSecret') -or
    $locationService -match 'client_(?:id|secret)"\s*,\s*"[A-Z0-9]{20,}"' -or
    -not $upstreamLocationService.Contains('Constants.FoursquareClientId') -or
    -not $upstreamLocationService.Contains('Constants.FoursquareClientSecret') -or
    $upstreamLocationService -match 'client_(?:id|secret)"\s*,\s*"[A-Z0-9]{20,}"' -or
    -not $secretExample.Contains('FoursquareClientSecret = string.Empty;') -or
    -not $upstreamSecretExample.Contains('FoursquareClientId = string.Empty;') -or
    -not $upstreamSecretExample.Contains('FoursquareClientSecret = string.Empty;')) {
    throw 'Optional location-service credentials in both source trees must come from local configuration; embedded API credentials are not allowed.'
}
foreach ($stage in @(
    'Root.switch.begin:session=',
    'Root.switch.service.lookup:session=',
    'Root.switch.service.created:session=',
    'Root.switch.initialState:session=',
    'Root.switch.frame.assigned:session=',
    'Root.authorizationWatchdog.tick:session='
)) {
    if (-not $root.Contains($stage)) { throw "Missing bounded account-switch diagnostic: $stage" }
}

Write-Output 'Mobile account entry, authorization watchdog, and switch diagnostics contracts passed.'
