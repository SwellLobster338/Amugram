$ErrorActionPreference = 'Stop'

$appPath = Join-Path $PSScriptRoot '../../Amugram/App.xaml'
$commonPath = Join-Path $PSScriptRoot '../../Amugram/Common/CommonStyles.xaml'
$genericPath = Join-Path $PSScriptRoot '../../Amugram/Themes/Generic.xaml'
$palettePath = Join-Path $PSScriptRoot '../../Amugram/Assets/Themes/Palette.xml'
$app = [IO.File]::ReadAllText((Resolve-Path $appPath))
$common = [IO.File]::ReadAllText((Resolve-Path $commonPath))
$generic = [IO.File]::ReadAllText((Resolve-Path $genericPath))
[xml]$palette = [IO.File]::ReadAllText((Resolve-Path $palettePath))
$notificationsPath = Join-Path $PSScriptRoot '../../Amugram/Views/Settings/SettingsNotificationsPage.xaml'
$notifications = [IO.File]::ReadAllText((Resolve-Path $notificationsPath))

foreach ($type in @('TextBlock', 'RichTextBlock')) {
    $stylePattern = '<Style TargetType="' + $type + '"[^>]*>(?<body>[\s\S]*?)</Style>'
    $match = [regex]::Match($app, $stylePattern)
    if (-not $match.Success -or $match.Groups['body'].Value -notmatch 'Property="Foreground" Value="\{ThemeResource SystemControlForegroundBaseHighBrush\}"') {
        throw "The implicit $type style must use the active Amugram foreground palette so text follows the in-app dark theme."
    }
}

foreach ($source in @(@('CommonStyles.xaml', $common), @('Generic.xaml', $generic))) {
    $style = [regex]::Match($source[1], '<Style x:Key="DesktopRootSettingsButtonStyle"[\s\S]*?</Style>')
    if (-not $style.Success) { throw "$($source[0]): DesktopRootSettingsButtonStyle was not found." }
    $body = $style.Value
    if ($body -notmatch '<Setter Property="Foreground"\s+Value="\{ThemeResource SystemControlForegroundBaseHighBrush\}"' -or
        $body -notmatch '<ContentPresenter[\s\S]*?Foreground="\{TemplateBinding Foreground\}"') {
        throw "$($source[0]): Settings row text must use and propagate the active palette foreground."
    }
}

$dark = $palette.SelectSingleNode('/palettes/palette[@source="ThemeGreen" and @mode="Dark"]')
$light = $palette.SelectSingleNode('/palettes/palette[@source="ThemeGreen" and @mode="Light"]')
if (-not $dark -or -not $light) { throw 'Both ThemeGreen palettes must be present.' }
$darkText = $dark.SelectSingleNode('r[@k="SystemBaseHighColor"]')
$lightText = $light.SelectSingleNode('r[@k="SystemBaseHighColor"]')
if ($darkText.GetAttribute('v') -ne '#FFFFFFFF' -or $lightText.GetAttribute('v') -ne '#FF000000') {
    throw 'ThemeGreen primary text colors no longer contrast with their corresponding dark and light surfaces.'
}
$darkDisabledText = $dark.SelectSingleNode('r[@k="SystemBaseMediumLowColor"]')
$lightDisabledText = $light.SelectSingleNode('r[@k="SystemBaseMediumLowColor"]')
if ($darkDisabledText.GetAttribute('v') -ne '#66FFFFFF' -or $lightDisabledText.GetAttribute('v') -ne '#66000000') {
    throw 'Disabled text must use the 40% theme foreground in both dark and light palettes.'
}

$badgeStyle = [regex]::Match($generic, '<Style TargetType="local:BadgeButton"[\s\S]*?</Style>')
if (-not $badgeStyle.Success) { throw 'The default BadgeButton style was not found.' }
$disabled = [regex]::Match($badgeStyle.Value, '<VisualState x:Name="Disabled">[\s\S]*?</VisualState>')
if (-not $disabled.Success -or
    ([regex]::Matches($disabled.Value, 'SystemControlForegroundBaseMediumLowBrush').Count -lt 2) -or
    $disabled.Value -match 'SystemControlForegroundBaseLowBrush') {
    throw 'Disabled BadgeButton text and badge must retain readable theme contrast in both dark and light themes.'
}
if ($notifications -notmatch '<controls:BadgeButton\s+IsEnabled="False"[\s\S]*?Content="\{CustomResource Sound\}"[\s\S]*?Badge="\{CustomResource SoundDefault\}"') {
    throw 'The unsupported default-sound entry must remain disabled while its label is kept readable.'
}

Write-Output 'Dark theme text contrast source contract passed.'
