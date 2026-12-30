$ErrorActionPreference = 'Stop'

$appRoot = Join-Path $PSScriptRoot '../../Amugram'
$pagePath = Join-Path $appRoot 'Views/Settings/SettingsThemePage.xaml'
$pageCodePath = Join-Path $appRoot 'Views/Settings/SettingsThemePage.xaml.cs'
$themesPageCodePath = Join-Path $appRoot 'Views/Settings/SettingsThemesPage.xaml.cs'
$themesViewModelPath = Join-Path $appRoot 'ViewModels/Settings/SettingsThemesViewModel.cs'
$rootPagePath = Join-Path $appRoot 'Views/Host/RootPage.xaml'
$rootPageCodePath = Join-Path $appRoot 'Views/Host/RootPage.xaml.cs'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'
foreach ($path in @($pagePath, $pageCodePath, $themesPageCodePath, $themesViewModelPath, $rootPagePath, $rootPageCodePath, $tokensPath)) {
    if (-not (Test-Path -LiteralPath $path)) { throw "Missing theme editor source: $path" }
}

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw "FAIL: $message" }
    $script:checks++
}

function Contains([string]$text, [string]$value, [string]$message) {
    Require $text.Contains($value) $message
}

function Read-Xml([string]$path) {
    $document = New-Object System.Xml.XmlDocument
    $document.XmlResolver = $null
    $document.Load((Resolve-Path $path))
    return $document
}

function Get-ResourceValue([System.Xml.XmlDocument]$document, [string]$key) {
    $node = $document.SelectSingleNode("/root/data[@name='$key']/value")
    if ($null -eq $node) { throw "Missing localized resource '$key'." }
    return $node.InnerText
}

$script:checks = 0
$pageText = [IO.File]::ReadAllText((Resolve-Path $pagePath))
$pageCode = [IO.File]::ReadAllText((Resolve-Path $pageCodePath))
$themesPageCode = [IO.File]::ReadAllText((Resolve-Path $themesPageCodePath))
$themesViewModel = [IO.File]::ReadAllText((Resolve-Path $themesViewModelPath))
$rootPage = [IO.File]::ReadAllText((Resolve-Path $rootPagePath))
$rootPageCode = [IO.File]::ReadAllText((Resolve-Path $rootPageCodePath))
$page = Read-Xml $pagePath
$tokens = Read-Xml $tokensPath
$xNamespace = 'http://schemas.microsoft.com/winfx/2006/xaml'

Require ($page.DocumentElement.LocalName -eq 'HostedPage' -and
    $page.DocumentElement.GetAttribute('Class', $xNamespace) -eq 'Amugram.Views.Settings.SettingsThemePage') 'Theme editor must keep its registered HostedPage class.'

# Verify the actual runtime path from the themes screen into the 320px editor host.
Contains $themesPageCode 'ViewModel.ThemeEditCommand' 'The themes screen no longer exposes the theme edit command.'
Contains $themesViewModel 'ThemeEditCommand = new RelayCommand<ThemeCustomInfo>(ThemeEditExecute);' 'The selected custom theme is no longer routed through ThemeEditExecute.'
Contains $themesViewModel 'await SetThemeAsync(theme);' 'Editing must continue to activate the selected theme before showing the editor.'
Contains $themesViewModel 'root.ShowEditor(theme);' 'The selected theme no longer opens the actual hosted editor.'
Contains $rootPage 'x:Name="ThemePage" x:Load="False" Width="320"' 'The real mobile editor host width/lazy-load contract changed.'
Contains $rootPageCode 'ThemePage.Load(theme);' 'RootPage no longer loads the selected theme into the editor host.'
Contains $rootPageCode 'view.TryResizeView(new Size(size.Width + 320, size.Height));' 'The editor host no longer expands alongside the existing 720px phone viewport.'

# Preserve the existing editor workflow, color palette, live theme updates and persistence.
foreach ($sourceFragment in @(
    'public void Load(ThemeCustomInfo theme)',
    'List.ItemsSource = collection.View;',
    'collection.IsSourceGrouped = true;',
    'items.Add(group.AddColor("SystemAccentColor"));',
    'items.Add(group.AddColor("MessageBackgroundColor"));',
    'items.Add(group.AddColor("MessageBackgroundOutColor"));',
    'var picker = new Microsoft.UI.Xaml.Controls.ColorPicker();',
    'picker.Color = part.Value;',
    'part.Value = picker.Color;',
    'part.Reset();',
    'private void Boolean_Click(object sender, RoutedEventArgs e)',
    'Theme.Current.MergedDictionaries[0].MergedDictionaries.Add(dict);',
    'SerializeAsync(file, _theme)')) {
    Contains $pageCode $sourceFragment "Existing editor behavior changed or disappeared: $sourceFragment"
}

# Validate the compact portrait composition and live incoming/outgoing message preview.
$list = $page.SelectSingleNode('//*[local-name()="ListView" and @*[local-name()="Name" and namespace-uri()="http://schemas.microsoft.com/winfx/2006/xaml"]="List"]')
Require ($null -ne $list -and
    $list.GetAttribute('AutomationProperties.Name') -eq '{CustomResource EditThemeColors}' -and
    $list.GetAttribute('AutomationProperties.LandmarkType') -eq 'Main' -and
    $list.GetAttribute('ItemClick') -eq 'List_ItemClick' -and
    $list.GetAttribute('ContainerContentChanging') -eq 'List_ContainerContentChanging') 'The editor list lost its accessible, virtualized color editing route.'
Require ($pageText.Contains('ScrollViewer.VerticalScrollMode="Auto"') -and
    $pageText.Contains('ScrollViewer.HorizontalScrollMode="Disabled"') -and
    $pageText.Contains('ItemContainerTransitions="{x:Null}"')) 'The editor must remain a vertical, lightweight list on the narrow phone host.'
foreach ($fragment in @(
    'Text="{CustomResource EditThemeColors}"',
    'ThemeResource MessageBackgroundColor',
    'ThemeResource MessageForegroundColor',
    'ThemeResource MessageBackgroundOutColor',
    'ThemeResource MessageForegroundOutColor',
    'AutomationProperties.Name="{CustomResource ThemeEditorSectionIncomingMessages}"',
    'AutomationProperties.Name="{CustomResource ThemeEditorSectionOutgoingMessages}"',
    'MaxWidth="220"')) {
    Contains $pageText $fragment "Missing mobile color preview contract: $fragment"
}

$previewColors = @('MessageForegroundColor', 'MessageBackgroundColor', 'MessageForegroundOutColor', 'MessageBackgroundOutColor')
$greenTheme = Read-Xml (Join-Path $appRoot 'Themes/ThemeGreen.xaml')
$themeNamespace = New-Object System.Xml.XmlNamespaceManager($greenTheme.NameTable)
$themeNamespace.AddNamespace('x', $xNamespace)
foreach ($key in $previewColors) {
    Require ($null -ne $greenTheme.SelectSingleNode("//*[@x:Key='$key']", $themeNamespace) -and
        $pageCode.Contains('AddColor("' + $key + '"')) "The live preview color '$key' is not backed by a theme value and editor palette entry."
}

# Touch target, keyboard focus, palette value and reset behavior stay accessible.
Contains $pageText 'MinHeight="{StaticResource AmugramMobileTouchPreferred}"' 'Header actions must retain a phone-sized target.'
Contains $pageText 'MinHeight="{StaticResource AmugramMobileRowMinimum}"' 'Palette rows must retain the 56px mobile minimum.'
Contains $pageText 'UseSystemFocusVisuals="True"' 'Keyboard focus visuals were removed from editor controls.'
Contains $pageText 'AutomationProperties.Name="{x:Bind Key}"' 'Palette rows need an accessible color name.'
Contains $pageText 'AutomationProperties.HelpText="{x:Bind HexValue}"' 'Palette rows need an accessible current color value.'
Contains $pageText 'AutomationProperties.Name="{x:Bind Key}"' 'Boolean theme options need a spoken label.'
Contains $pageText 'Glyph="&#xE10B;"' 'The Done affordance was removed.'
Contains $pageCode 'if (popup != null && popup.IsOpen)' 'Back must allow an active color picker or rename dialog to close first.'
Contains $pageCode 'root.HideEditor();' 'Done/Back no longer returns from the editor host.'
Contains $pageCode 'BootStrapper.BackRequested -= Page_BackRequested;' 'Back event subscription must be released when the editor unloads.'

$tokenNames = @('AmugramMobileCanvasBrush', 'AmugramMobileSurfaceCardStyle', 'AmugramMobileListRowPadding', 'AmugramMobileRowMinimum', 'AmugramMobileTouchPreferred', 'AmugramMobileRadiusCard', 'AmugramMobileAccentBrush', 'AmugramMobileBodyTextStyle', 'AmugramMobileSectionTextStyle')
$tokenNamespace = New-Object System.Xml.XmlNamespaceManager($tokens.NameTable)
$tokenNamespace.AddNamespace('x', $xNamespace)
$availableTokens = @($tokens.SelectNodes('//*[@x:Key]', $tokenNamespace) | ForEach-Object { $_.GetAttribute('Key', $xNamespace) })
foreach ($token in $tokenNames) {
    Require ($availableTokens -contains $token) "Missing shared mobile design token '$token'."
    Contains $pageText $token "Theme editor does not use mobile design token '$token'."
}

# Every visible localized label in this XAML must resolve in RU and EN catalogs.
$customKeys = @([regex]::Matches($pageText, '\{CustomResource\s+([A-Za-z0-9_.]+)\s*\}') | ForEach-Object { $_.Groups[1].Value.Replace('.', '') } | Sort-Object -Unique)
foreach ($culture in @('ru', 'en')) {
    $resources = Read-Xml (Join-Path $appRoot "Strings/$culture/Resources.resw")
    $duplicates = @($resources.SelectNodes('/root/data') | Group-Object { $_.GetAttribute('name') } | Where-Object Count -gt 1)
    Require ($duplicates.Count -eq 0) "$culture resource catalog contains duplicate keys."
    foreach ($key in $customKeys) {
        Require (-not [string]::IsNullOrWhiteSpace((Get-ResourceValue $resources $key))) "Missing $culture label '$key'."
    }
}

Write-Output "PASS: $script:checks theme editor route, 320px portrait composition, live palette preview, editing/persistence workflow, touch, accessibility, Back, and RU/EN resources. Source-only; no build/install."
