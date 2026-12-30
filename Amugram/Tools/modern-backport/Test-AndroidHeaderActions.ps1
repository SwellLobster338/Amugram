$ErrorActionPreference = 'Stop'

$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml'
$codePath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'
$xaml = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))

foreach ($required in @(
    'Text="Amugram"',
    'x:Name="ChatTabsSearch"',
    'Click="Search_Click"',
    'x:Name="StoriesStripHost"',
    'x:Name="StoriesStrip"',
    'x:Name="ChatMore"',
    'Click="ChatMore_Click"',
    'x:Name="NewChatFab"',
    'Click="ComposeNewMessage_Click"'
)) {
    if (-not $xaml.Contains($required)) { throw "Android-style chat header action is missing: $required" }
}

foreach ($required in @(
    'private void ChatMore_Click',
    'AddAction(Strings.Resources.NewGroup',
    'AddAction(Strings.Resources.NewSecretChat',
    'AddAction(Strings.Resources.NewChannel',
    'RootDestination.SavedMessages',
    'RootDestination.News',
    'Strings.Resources.ProxySettings',
    'proxy.Click += Proxy_Click',
    'private void Proxy_Click',
    'Navigate(typeof(SettingsProxiesPage))'
)) {
    if (-not $code.Contains($required)) { throw "Chat overflow route is missing: $required" }
}

Write-Output 'Android-style title, collapsible Stories, search, overflow and compose routes are present.'
