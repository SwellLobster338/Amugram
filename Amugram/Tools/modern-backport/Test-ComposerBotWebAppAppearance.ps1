$ErrorActionPreference = 'Stop'
$path = Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.xaml'
$source = [IO.File]::ReadAllText((Resolve-Path $path))
[xml]$source | Out-Null
$button = [regex]::Match($source, '(?s)<controls:SimpleButton x:Name="ButtonOpenBotMainApp".*?</controls:SimpleButton>')
if (-not $button.Success) { throw 'Bot Web App button missing' }
foreach ($required in @(
    'MinHeight="48"', 'Background="Transparent"',
    'Height="32" CornerRadius="16"', 'SystemControlBackgroundBaseLowBrush',
    'SystemControlForegroundAccentBrush', 'TextTrimming="CharacterEllipsis"',
    'Click="OpenBotMainApp_Click"', 'AutomationProperties.Name=',
    'x:Name="BotMainAppIcon"', 'x:Name="BotMenuWebAppIcon"'
)) {
    if (-not $button.Value.Contains($required)) { throw "Missing bot button property: $required" }
}
if ($button.Value -match '#FF168FD4') { throw 'Opaque blue button fill returned' }
if ($button.Value -match 'MaxWidth="112"' -or $source -notmatch 'SizeChanged="TextFieldPanel_SizeChanged"') {
    throw 'Bot menu width must adapt to the composer.'
}
$code = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.xaml.cs')))
if ($code -notmatch 'displayWidth \* 0\.6' -or
    $code -notmatch 'e.NewSize.Width - attachWidth - textReserve - buttonMargin' -or
    $code -notmatch 'ButtonOpenBotMainApp.MaxWidth = maximum') {
    throw 'Bot menu width must respect the Android display limit and remaining composer space.'
}
if ($code -notmatch '(?s)_composerBotMenu = menu;\s*BotMainAppIcon.Visibility = Visibility.Collapsed;\s*BotMenuWebAppIcon.Visibility = Visibility.Visible;') {
    throw 'Menu Web App must show the window icon separately from the main app.'
}
'PASS: Bot Web App composer button has a themed 32px surface and 48px touch target.'
