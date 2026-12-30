$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$appRoot = Join-Path $repoRoot 'Amugram'
$xamlPath = Join-Path $appRoot 'Views/Settings/SettingsAdvancedPage.xaml'
$codePath = Join-Path $appRoot 'Views/Settings/SettingsAdvancedPage.xaml.cs'
$settingsPath = Join-Path $appRoot 'Views/SettingsPage.xaml.cs'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$appXamlPath = Join-Path $appRoot 'App.xaml'
$script:checks = 0

function Assert-That([bool]$condition, [string]$message) {
    if (-not $condition) { throw "FAIL: $message" }
    $script:checks++
}

function Read-Xml([string]$path) {
    $document = New-Object System.Xml.XmlDocument
    $document.XmlResolver = $null
    $document.PreserveWhitespace = $true
    $document.Load($path)
    return $document
}

$xamlText = [IO.File]::ReadAllText($xamlPath)
$code = [IO.File]::ReadAllText($codePath)
$settings = [IO.File]::ReadAllText($settingsPath)
$project = [IO.File]::ReadAllText($projectPath)
$appXaml = [IO.File]::ReadAllText($appXamlPath)
$xaml = Read-Xml $xamlPath
$tokens = Read-Xml $tokensPath

Assert-That ($xaml.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.Settings.SettingsAdvancedPage') 'Advanced page XAML class identity changed.'
Assert-That ($appXaml.Contains('ms-appx:///Themes/AmugramMobileTokens.xaml')) 'The shared mobile token dictionary is not merged by App.xaml.'

$xNs = New-Object System.Xml.XmlNamespaceManager($xaml.NameTable)
$xNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$names = @($xaml.SelectNodes('//@x:Name', $xNs) | ForEach-Object { $_.Value })
$duplicates = @($names | Group-Object | Where-Object { $_.Count -gt 1 })
Assert-That ($duplicates.Count -eq 0) ('Duplicate x:Name values: ' + (($duplicates | ForEach-Object Name) -join ', '))

$tokenNs = New-Object System.Xml.XmlNamespaceManager($tokens.NameTable)
$tokenNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$tokenKeys = @($tokens.SelectNodes('//*[@x:Key]', $tokenNs) | ForEach-Object { $_.GetAttribute('Key', 'http://schemas.microsoft.com/winfx/2006/xaml') })
$tokenRefs = @([regex]::Matches($xamlText, '\{(?:StaticResource|ThemeResource)\s+(AmugramMobile[A-Za-z0-9_]+)') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
foreach ($key in $tokenRefs) {
    Assert-That ($tokenKeys -contains $key) "Unresolved mobile design token: $key"
}

$resourceRefs = @([regex]::Matches($xamlText, '\{CustomResource\s+([A-Za-z0-9_.]+)\s*\}') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
foreach ($culture in @('en', 'ru')) {
    foreach ($resource in $resourceRefs) {
        $file = if ($resource.StartsWith('Additional.', [StringComparison]::Ordinal)) { 'Additional.resw' } else { 'Resources.resw' }
        $resourceName = $resource -replace '^Additional\.', ''
        $resourceDoc = Read-Xml (Join-Path $appRoot "Strings/$culture/$file")
        $resourceNode = $resourceDoc.SelectSingleNode("/root/data[@name='$resourceName']")
        Assert-That ($null -ne $resourceNode) "Missing $culture $file resource '$resourceName' used by the advanced page."
    }
}

Assert-That ($xamlText.Contains('Header="{CustomResource General}"') -and $xamlText.Contains('Header="{CustomResource Calls}"') -and $xamlText.Contains('Header="{CustomResource RecentFiles}"')) 'The mobile page is missing a localized settings section.'
Assert-That ($xamlText.Contains('AmugramMobileCanvasBrush') -and $xamlText.Contains('AmugramMobileSurfaceCardStyle') -and $xamlText.Contains('AmugramMobileRadiusCard')) 'The page must use theme-aware mobile canvas and grouped cards.'
Assert-That ($xamlText.Contains('AmugramMobileRowMinimum') -and $xamlText.Contains('AmugramMobileTypeBody')) 'Settings rows lost their mobile touch sizing or readable text scale.'
Assert-That ($xamlText.Contains('VerticalScrollMode="Auto"') -and $xamlText.Contains('HorizontalScrollMode="Disabled"')) 'The settings page must remain portrait-friendly and vertically scrollable.'

foreach ($binding in @('IsAdaptiveWideEnabled', 'PreferIpv6', 'IsTrayVisible', 'ShowRecentFiles')) {
    Assert-That ($xamlText -match ('IsOn="\{x:Bind ViewModel\.' + [regex]::Escape($binding) + ', Mode=TwoWay\}"')) "The existing two-way $binding binding changed."
}
Assert-That ($xamlText.Contains('x:Name="TraySwitch"') -and $xamlText.Contains('x:Load="False"')) 'The tray toggle must stay lazily loaded and named for the existing feature guard.'
Assert-That ($code.Contains('FindName(nameof(TraySwitch))') -and $code.Contains('ApiInformation.IsTypePresent("Windows.ApplicationModel.FullTrustProcessLauncher")')) 'The tray toggle capability guard changed.'

Assert-That ($xamlText.Contains('Click="VoIP_Click"') -and $xamlText.Contains('Click="Shortcuts_Click"')) 'A settings navigation action is missing from the mobile page.'
Assert-That ($code.Contains('Frame.Navigate(typeof(SettingsVoIPPage))') -and $code.Contains('Frame.Navigate(typeof(SettingsShortcutsPage))')) 'Call settings or keyboard shortcuts route target changed.'
Assert-That ($settings.Contains('Navigate(typeof(SettingsAdvancedPage))') -and $settings.Contains('Navigate(typeof(FoldersPage))') -and $settings.Contains('Navigate(typeof(SettingsSessionsPage))') -and $settings.Contains('Navigate(typeof(SettingsLanguagePage))')) 'The Advanced redesign must preserve the main settings routes for Advanced, folders, devices and language.'
Assert-That ($settings.Contains('//    MasterDetail.NavigationService.Navigate(typeof(SettingsStickersPage));')) 'The existing stickers route state changed; keep its current disabled state intact.'

$platformMin = [regex]::Match($project, '<TargetPlatformMinVersion>([^<]+)</TargetPlatformMinVersion>').Groups[1].Value
Assert-That ($platformMin -eq '10.0.15063.0') "Expected the Windows 10 Mobile 15063 minimum, found '$platformMin'."
Assert-That (-not $xamlText.Contains('TextLineBounds=') -and -not $xamlText.Contains('NavigationView')) 'A UI API outside the Windows 10 Mobile 15063 baseline was introduced.'

'PASS: advanced settings XAML, localization, mobile tokens, bindings, routes and 15063 preflight ({0} assertions).' -f $script:checks
