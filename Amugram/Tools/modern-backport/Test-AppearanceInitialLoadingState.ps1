$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$xamlPath = Join-Path $app 'Views/Settings/SettingsAppearancePage.xaml'
$codePath = Join-Path $app 'Views/Settings/SettingsAppearancePage.xaml.cs'
$xamlText = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
try { [xml]$xaml = $xamlText } catch { throw "Appearance page XAML is invalid: $_" }

$loading = $xaml.SelectSingleNode("//*[@*[local-name()='Name' and namespace-uri()='http://schemas.microsoft.com/winfx/2006/xaml'] = 'AppearanceLoading']")
if ($null -eq $loading -or $loading.GetAttribute('Visibility') -ne 'Visible' -or $loading.GetAttribute('IsHitTestVisible') -ne 'False') {
    throw 'The first-visit appearance loading affordance must be visible initially and must not block settings interaction.'
}
if ($loading.GetAttribute('AutomationProperties.Name') -ne '{CustomResource Loading}') { throw 'Loading affordance must have a localized accessible name.' }
if ($xamlText -notmatch '<ProgressRing[^>]*IsActive="True"' -or $xamlText -notmatch 'Text="\{CustomResource Loading\}"') {
    throw 'The first-visit loading affordance must show a localized progress indicator and label.'
}
foreach ($language in @('ru', 'en')) {
    $resourcesPath = Join-Path $app "Strings/$language/Resources.resw"
    [xml]$resources = [IO.File]::ReadAllText((Resolve-Path $resourcesPath))
    if ($null -eq $resources.SelectSingleNode("/root/data[@name='Loading']")) { throw "$language loading label is missing." }
}
foreach ($contract in @(
    'ViewModel.Items.CollectionChanged += ThemeItems_CollectionChanged;',
    'ViewModel.Items.CollectionChanged -= ThemeItems_CollectionChanged;',
    'AppearanceLoading.Visibility = ViewModel.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;')) {
    if (-not $code.Contains($contract)) { throw "Appearance loading lifecycle contract missing: $contract" }
}
if ($code -notmatch 'protected override void OnNavigatedFrom\(NavigationEventArgs e\)[\s\S]*?ViewModel\.Items\.CollectionChanged -= ThemeItems_CollectionChanged;') {
    throw 'Theme collection subscription must detach when navigating away.'
}
if ($xamlText -match '\bSpacing=') { throw 'Avoid StackPanel.Spacing, which is not supported on the Windows 10 Mobile target.' }

'PASS: Appearance loading label is localized, accessible, non-blocking, and visible only while the theme list is empty; collection subscription is detached on navigation.'
