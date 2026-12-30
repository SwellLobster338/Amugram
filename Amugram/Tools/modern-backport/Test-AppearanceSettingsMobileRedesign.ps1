$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$viewPath = Join-Path $app 'Views/Settings/SettingsAppearancePage.xaml'
$codePath = Join-Path $app 'Views/Settings/SettingsAppearancePage.xaml.cs'
$appearanceVmPath = Join-Path $app 'ViewModels/Settings/SettingsAppearanceViewModel.cs'
$themesVmPath = Join-Path $app 'ViewModels/Settings/SettingsThemesViewModel.cs'
$tokensPath = Join-Path $app 'Themes/AmugramMobileTokens.xaml'
$palettePath = Join-Path $app 'Themes/ThemeGreen.xaml'
$appXamlPath = Join-Path $app 'App.xaml'
$themeServicePath = Join-Path $app 'Common/Theme.cs'

$viewText = [IO.File]::ReadAllText((Resolve-Path $viewPath))
$codeText = [IO.File]::ReadAllText((Resolve-Path $codePath))
$appearanceVm = [IO.File]::ReadAllText((Resolve-Path $appearanceVmPath))
$themesVm = [IO.File]::ReadAllText((Resolve-Path $themesVmPath))
$tokens = [IO.File]::ReadAllText((Resolve-Path $tokensPath))
$palette = [IO.File]::ReadAllText((Resolve-Path $palettePath))
$appXaml = [IO.File]::ReadAllText((Resolve-Path $appXamlPath))
$themeService = [IO.File]::ReadAllText((Resolve-Path $themeServicePath))

try { [xml]$view = $viewText }
catch { throw "SettingsAppearancePage.xaml is not valid XML: $_" }

if ($view.DocumentElement.LocalName -ne 'HostedPage') {
    throw 'The appearance page lost its native HostedPage/navigation root.'
}
if ($viewText -match 'Microsoft\.UI\.Xaml|muxc:') {
    throw 'The appearance page introduced a WinUI dependency incompatible with W10M 15063.'
}
if ($viewText -notmatch 'IsApiContractPresent\(Windows\.Foundation\.UniversalApiContract, 7\)' -or
    $viewText -notmatch 'xmlns:contract7Present=') {
    throw 'The existing API 7 gated transition markup was changed or lost its compatibility guard.'
}
if ($appXaml -notmatch 'ms-appx:///Themes/AmugramMobileTokens\.xaml') {
    throw 'The shared mobile token dictionary is no longer loaded by the application.'
}

$tokenNames = [regex]::Matches($viewText, '\{StaticResource (AmugramMobile[A-Za-z0-9]+)\}') |
    ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
foreach ($token in $tokenNames) {
    if ($tokens -notmatch "x:Key=`"$token`"") { throw "Shared mobile token '$token' is undefined." }
}
foreach ($surfaceKey in @('AppBackgroundBrush', 'AppContentBackgroundBrush')) {
    if ($tokens -notmatch [regex]::Escape($surfaceKey) -or $appXaml -notmatch [regex]::Escape($surfaceKey)) {
        throw "The actual application surface resource '$surfaceKey' is not available to the mobile tokens."
    }
}
if ($tokens -notmatch 'Color="\{ThemeResource SystemAccentColor\}"' -or
    $palette -notmatch 'x:Key="SystemAccentColor"' -or
    $themeService -notmatch 'ApplyPalette\(') {
    throw 'The dynamic app accent palette is not available to the mobile tokens.'
}
if ($viewText -match 'Value="Red"|#[0-9A-Fa-f]{6,8}') {
    throw 'The appearance page contains a hard-coded color instead of using the live theme palette or theme preview bindings.'
}

$resourceKeys = [regex]::Matches($viewText, '\{CustomResource ([A-Za-z0-9_.]+)\}') |
    ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
foreach ($language in @('en', 'ru')) {
    $keysToCheck = if ($language -eq 'en') {
        $resourceKeys
    }
    else {
        @('ChatSettings', 'ColorThemes', 'ColorPickerMainColor', 'ChatList', 'ChatListDefault', 'ChatListExpanded')
    }
    foreach ($key in $keysToCheck) {
        $parts = $key.Split('.', 2)
        if ($parts.Length -eq 2) {
            $resourceName = $parts[0]
            $resourceKey = $parts[1]
        }
        else {
            $resourceName = 'Resources'
            $resourceKey = $parts[0]
        }
        $resourcePath = Join-Path $app "Strings/$language/$resourceName.resw"
        try { [xml]$resources = [IO.File]::ReadAllText((Resolve-Path $resourcePath)) }
        catch { throw "$language resource file '$resourceName.resw' is not valid XML: $_" }
        if ($null -eq $resources.SelectSingleNode("/root/data[@name='$resourceKey']")) {
            throw "$language resources are missing '$key'."
        }
    }
}

foreach ($needle in @(
    'AmugramMobileSurfaceCardStyle',
    'AmugramMobileSectionTextStyle',
    'AmugramMobileListRowPadding',
    'AmugramMobileRowMinimum',
    'AmugramMobileTouchPreferred',
    'AmugramMobileAccentBrush',
    'AutomationProperties.Name="{CustomResource ChatSettings}"',
    'AutomationProperties.Name="{CustomResource ColorThemes}"',
    'AutomationProperties.Name="{CustomResource ColorPickerMainColor}"',
    'AutomationProperties.Name="{x:Bind Name}"',
    'Text="{CustomResource ColorPickerMainColor}"',
    'AccentRadioButtonStyle',
    'ViewModel.AccentThemeCommand',
    'ViewModel.NewThemeCommand',
    'ViewModel.Items}',
    'ViewModel.Accents, Mode=OneWay',
    'ViewModel.FontSize, Mode=TwoWay',
    'ViewModel.BubbleRadius, Mode=TwoWay',
    'ViewModel.NightMode)',
    'ViewModel.IsNightModeAvailable',
    'ViewModel.UseDefaultLayout, Mode=TwoWay',
    'ViewModel.UseThreeLinesLayout, Mode=TwoWay',
    'ViewModel.EmojiSetCommand',
    'ViewModel.DistanceUnitsCommand')) {
    if (-not $viewText.Contains($needle)) { throw "The appearance layout is missing '$needle'." }
}
if ($viewText -notmatch '<controls:BadgeButton(?=[^>]*Content="\{CustomResource DistanceUnits\}")(?=[^>]*SeparatorVisibility="Collapsed")[^>]*/>' -or
    $viewText -notmatch '<controls:BadgeButton(?=[^>]*Content="\{CustomResource StickersAndMasks\}")(?=[^>]*SeparatorVisibility="Collapsed")[^>]*/>') {
    throw 'The final Distance Units and Stickers & Masks rows must not draw trailing separators.'
}

foreach ($handler in @('Wallpaper_Click', 'NightMode_Click', 'Themes_Click', 'Stickers_Click',
                       'OnChoosingItemContainer', 'OnContainerContentChanging')) {
    if ($viewText -notmatch [regex]::Escape($handler) -or $codeText -notmatch [regex]::Escape($handler)) {
        throw "The appearance page navigation/selection handler '$handler' is no longer wired."
    }
}
if ($codeText -notmatch 'radio\.Click \+= Switch_Click' -or
    $codeText -notmatch 'ContextRequested \+= Theme_ContextRequested') {
    throw 'Theme selection or context actions are no longer attached to recycled theme rows.'
}
foreach ($route in @(
    'Frame\.Navigate\(typeof\(SettingsBackgroundsPage\)\)',
    'Frame\.Navigate\(typeof\(SettingsNightModePage\)\)',
    'Frame\.Navigate\(typeof\(SettingsThemesPage\)\)',
    'NavigationService\.Navigate\(typeof\(SettingsStickersPage\)\)',
    'ViewModel\.SetThemeAsync\(info\)',
    'ThemeCreateCommand',
    'ThemeShareCommand',
    'ThemeEditCommand',
    'ThemeDeleteCommand')) {
    if ($codeText -notmatch $route) { throw "Existing appearance navigation/command route '$route' was not found." }
}
if ($appearanceVm -notmatch 'Settings\.Appearance\.BubbleRadius\s*=\s*value' -or
    $appearanceVm -notmatch 'Settings\.UseThreeLinesLayout\s*=\s*UseThreeLinesLayout' -or
    $appearanceVm -notmatch 'Aggregator\.Publish\(new UpdateChatListLayout') {
    throw 'Existing appearance setting persistence or chat-list layout update was changed.'
}
if ($themesVm -notmatch '_themeService\.SetThemeAsync\(info\)' -or
    $themesVm -notmatch 'NewThemeCommand\s*=\s*new RelayCommand' -or
    $themesVm -notmatch 'AccentThemeCommand\s*=\s*new RelayCommand') {
    throw 'Existing theme and accent commands are no longer connected to their settings service.'
}

'PASS: appearance XAML, shared token/palette resources, RU/EN localization, theme/accent/mode navigation, selection/persistence bindings, touch sizing and API 15063 compatibility guard verified statically; no theme was changed and no build/device action was run.'
