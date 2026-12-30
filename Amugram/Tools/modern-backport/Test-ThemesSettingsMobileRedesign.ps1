$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$viewPath = Join-Path $app 'Views/Settings/SettingsThemesPage.xaml'
$codePath = Join-Path $app 'Views/Settings/SettingsThemesPage.xaml.cs'
$appearancePath = Join-Path $app 'Views/Settings/SettingsAppearancePage.xaml.cs'
$themesVmPath = Join-Path $app 'ViewModels/Settings/SettingsThemesViewModel.cs'
$themeServicePath = Join-Path $app 'Services/ThemeService.cs'
$tokensPath = Join-Path $app 'Themes/AmugramMobileTokens.xaml'
$stylesPath = Join-Path $app 'Common/CommonStyles.xaml'
$projectPath = Join-Path $app 'Amugram.csproj'

$viewText = [IO.File]::ReadAllText((Resolve-Path $viewPath))
$codeText = [IO.File]::ReadAllText((Resolve-Path $codePath))
$appearanceText = [IO.File]::ReadAllText((Resolve-Path $appearancePath))
$themesVmText = [IO.File]::ReadAllText((Resolve-Path $themesVmPath))
$themeServiceText = [IO.File]::ReadAllText((Resolve-Path $themeServicePath))
$tokensText = [IO.File]::ReadAllText((Resolve-Path $tokensPath))
$stylesText = [IO.File]::ReadAllText((Resolve-Path $stylesPath))
$projectText = [IO.File]::ReadAllText((Resolve-Path $projectPath))

try { [xml]$view = $viewText }
catch { throw "SettingsThemesPage.xaml is not valid XML: $_" }

if ($view.DocumentElement.LocalName -ne 'HostedPage') {
    throw 'The theme list lost its native HostedPage/navigation root.'
}
if ($viewText -match 'Microsoft\.UI\.Xaml|muxc:') {
    throw 'The theme list introduced a WinUI dependency incompatible with W10M 15063.'
}
if ($projectText -notmatch '<TargetPlatformMinVersion>10\.0\.15063\.0</TargetPlatformMinVersion>') {
    throw 'The application minimum API floor changed from Windows 10 Mobile 15063.'
}
if ($viewText -notmatch 'IsApiContractPresent\(Windows\.Foundation\.UniversalApiContract, 7\)' -or
    $codeText -notmatch 'ApiInfo\.CanUseNewFlyoutPlacementMode') {
    throw 'The guarded newer flyout-placement behavior was removed or made unconditional.'
}

$listViews = $view.SelectNodes("//*[local-name()='ListView']")
if ($listViews.Count -ne 1 -or $view.SelectNodes("//*[local-name()='ScrollViewer']").Count -ne 0) {
    throw 'Theme rows must share one virtualized list scroller; nested ListViews/ScrollViewer compromise phone scrolling and virtualization.'
}
foreach ($needle in @(
    'ItemsSource="{x:Bind ThemeRows, Mode=OneWay}"',
    'StaticListViewStyle',
    'ContainerContentChanging="OnContainerContentChanging"',
    'Click="Switch_Click"',
    'Tag="{x:Bind Theme}"',
    'ContextRequested="Theme_ContextRequested"',
    'AutomationProperties.Name="{x:Bind ThemeName}"',
    'AutomationProperties.Name="{CustomResource ColorThemes}"',
    'MinHeight="72"',
    'Width="88"',
    'Height="52"',
    'x:Bind ChatBackgroundColor',
    'x:Bind MessageBackgroundColor',
    'x:Bind MessageBackgroundOutColor',
    'ViewModel.NewThemeCommand')) {
    if (-not $viewText.Contains($needle)) { throw "The phone theme list is missing '$needle'." }
}
if ($stylesText -notmatch 'x:Key="StaticListViewStyle"[\s\S]*?<ItemsStackPanel Orientation="Vertical"') {
    throw 'StaticListViewStyle no longer uses the virtualizing vertical ItemsStackPanel.'
}
if ($viewText -match '<ScrollViewer|ItemsControl\.ItemsPanel|StackPanel Orientation="Vertical"') {
    throw 'The theme list introduced a competing scroll host or a non-virtualized all-items panel.'
}

$mobileResources = @(
    'AmugramMobileCanvasBrush',
    'AmugramMobileSurfaceCardStyle',
    'AmugramMobileSectionTextStyle',
    'AmugramMobileRadiusControl',
    'AmugramMobileTextPrimaryBrush',
    'AmugramMobileBodyTextStyle',
    'AmugramMobileTouchPreferred')
foreach ($key in $mobileResources) {
    if ($tokensText -notmatch "x:Key=`"$key`"") { throw "Shared mobile token '$key' is undefined." }
}

$resourceKeys = [regex]::Matches($viewText, '\{CustomResource ([A-Za-z0-9_.]+)\}') |
    ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
foreach ($language in @('en', 'ru')) {
    foreach ($key in $resourceKeys) {
        $parts = $key.Split('.', 2)
        if ($parts.Length -eq 2) { $resourceName = $parts[0]; $resourceKey = $parts[1] }
        else { $resourceName = 'Resources'; $resourceKey = $parts[0] }
        $resourcePath = Join-Path $app "Strings/$language/$resourceName.resw"
        try { [xml]$resources = [IO.File]::ReadAllText((Resolve-Path $resourcePath)) }
        catch { throw "$language resource file '$resourceName.resw' is not valid XML: $_" }
        if ($null -eq $resources.SelectSingleNode("/root/data[@name='$resourceKey']")) {
            throw "$language resources are missing '$key'."
        }
    }
}
foreach ($key in @('BuiltInThemes', 'CustomThemes')) {
    foreach ($language in @('en', 'ru')) {
        $resourcePath = Join-Path $app "Strings/$language/Resources.resw"
        [xml]$resources = [IO.File]::ReadAllText((Resolve-Path $resourcePath))
        if ($null -eq $resources.SelectSingleNode("/root/data[@name='$key']")) {
            throw "$language resources are missing '$key'."
        }
    }
}

foreach ($needle in @(
    'ThemeRows.ReplaceWith(rows)',
    'if (!ThemeRows[i].Matches(rows[i]))',
    'RefreshVisibleThemeSelection()',
    'ThemeList.ContainerFromItem(row)',
    'ViewModel.Items.CollectionChanged += OnThemeCollectionsChanged',
    'ViewModel.Custom.CollectionChanged += OnThemeCollectionsChanged',
    'ThemeListEntry.Section(Strings.Resources.BuiltInThemes)',
    'ThemeListEntry.Section(Strings.Resources.CustomThemes)',
    'ThemeRows',
    'IsThemeSelected(row.Theme, SettingsService.Current.Appearance)',
    'ViewModel.SetThemeAsync(info)',
    'ThemeCreateCommand',
    'ThemeShareCommand',
    'ThemeEditCommand',
    'ThemeDeleteCommand')) {
    if (-not $codeText.Contains($needle)) { throw "Theme row rebuild, selection or action contract '$needle' was lost." }
}
if ($codeText -match 'InstallThemeAsync|DownloadTheme|HttpClient|WebRequest') {
    throw 'The theme list unexpectedly started a download or package installation action.'
}
if ($appearanceText -notmatch 'Frame\.Navigate\(typeof\(SettingsThemesPage\)\)') {
    throw 'SettingsAppearancePage no longer routes to the redesigned theme list.'
}
if ($themesVmText -notmatch '_themeService\.SetThemeAsync\(info\)' -or
    $themesVmText -notmatch 'RefreshThemesAsync\(\)' -or
    $themeServiceText -notmatch '_settingsService\.Appearance\.RequestedThemeType\s*=\s*accent\.Type') {
    throw 'Theme selection/persistence and refresh semantics are no longer connected to the existing service.'
}

'PASS: theme list XAML, one virtualized phone scroller, responsive preview/accessibility, RU/EN resources, appearance route, selection/action lifecycle contracts and API 15063 floor verified statically. No theme was changed, downloaded or installed; no build or device action was run.'
