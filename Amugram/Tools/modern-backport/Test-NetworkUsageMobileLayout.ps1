$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$viewPath = Join-Path $app 'Views/Settings/SettingsNetworkPage.xaml'
$codePath = Join-Path $app 'Views/Settings/SettingsNetworkPage.xaml.cs'
$viewModelPath = Join-Path $app 'ViewModels/Settings/SettingsNetworkViewModel.cs'
$tokensPath = Join-Path $app 'Themes/AmugramMobileTokens.xaml'
$ruPath = Join-Path $app 'Strings/ru/Resources.resw'
$enPath = Join-Path $app 'Strings/en/Resources.resw'

$viewText = [IO.File]::ReadAllText((Resolve-Path $viewPath))
$codeText = [IO.File]::ReadAllText((Resolve-Path $codePath))
$viewModel = [IO.File]::ReadAllText((Resolve-Path $viewModelPath))
$tokens = [IO.File]::ReadAllText((Resolve-Path $tokensPath))

try { [xml]$view = $viewText }
catch { throw "SettingsNetworkPage.xaml is not valid XML: $_" }

if ($view.DocumentElement.LocalName -ne 'HostedPage') {
    throw 'The settings network usage page lost its native HostedPage/navigation root.'
}
if ($viewText -match 'Microsoft\.UI\.Xaml|muxc:') {
    throw 'The page introduced a WinUI-only dependency incompatible with the W10M target.'
}

$ns = New-Object Xml.XmlNamespaceManager($view.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$scroll = $view.SelectSingleNode("//*[@x:Name='ScrollingHost']", $ns)
if ($null -eq $scroll -or $scroll.GetAttribute('VerticalScrollMode') -ne 'Auto' -or
    $scroll.GetAttribute('HorizontalScrollMode') -ne 'Disabled') {
    throw 'The report must scroll vertically on a phone and prevent sideways page drift.'
}

foreach ($needle in @(
    'ItemsSource="{x:Bind ViewModel.Items}"',
    'SelectedItem="{x:Bind ViewModel.SelectedItem, Mode=TwoWay}"',
    'ItemsSource="{x:Bind ViewModel.SelectedItem, Mode=OneWay}"',
    'StatsDataTemplateSelector.FileTemplate',
    'StatsDataTemplateSelector.CallTemplate',
    'ViewModel.ResetCommand',
    'AmugramMobileSecondaryTextStyle',
    'AmugramMobileRowMinimum',
    'AmugramMobileRadiusCard',
    'AmugramMobileSeparatorBrush')) {
    if (-not $viewText.Contains($needle)) { throw "The network usage layout is missing '$needle'." }
}

$dateIndex = $viewText.IndexOf('ConvertSinceDate(ViewModel.SinceDate)', [StringComparison]::Ordinal)
$statsIndex = $viewText.IndexOf('<ItemsControl ItemsSource="{x:Bind ViewModel.SelectedItem', [StringComparison]::Ordinal)
if ($dateIndex -lt 0 -or $statsIndex -lt 0 -or $dateIndex -gt $statsIndex) {
    throw 'The localized measurement period should appear before the selected network breakdown.'
}

foreach ($name in @('NetworkStatisticsEntryFile', 'NetworkStatisticsEntryCall')) {
    if ($viewText -notmatch [regex]::Escape("x:DataType=`"td:$name`"")) {
        throw "The page no longer renders $name through its typed template."
    }
}
if ($viewText -notmatch 'SystemControlErrorTextForegroundBrush') {
    throw 'Reset must remain visibly marked as a destructive action using a theme brush.'
}

$tokenNames = [regex]::Matches($viewText, '\{StaticResource (AmugramMobile[A-Za-z0-9]+)\}') |
    ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
foreach ($token in $tokenNames) {
    if ($tokens -notmatch "x:Key=`"$token`"") { throw "Shared mobile token '$token' is undefined." }
}

foreach ($language in @(@{ Name = 'RU'; Path = $ruPath }, @{ Name = 'EN'; Path = $enPath })) {
    try { [xml]$resources = [IO.File]::ReadAllText((Resolve-Path $language.Path)) }
    catch { throw "$($language.Name) resources are not valid XML: $_" }
    $keys = [regex]::Matches($viewText, '\{CustomResource ([A-Za-z0-9_.]+)\}') |
        ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
    foreach ($key in $keys) {
        if ($null -eq $resources.SelectSingleNode("/root/data[@name='$key']")) {
            throw "$($language.Name) resources are missing '$key'."
        }
    }
}

if ($codeText -notmatch 'TLContainer\.Current\.Resolve<SettingsNetworkViewModel>') {
    throw 'The page lost its existing network statistics ViewModel route.'
}
if ($codeText -notmatch 'ConvertSinceDate\(DateTime sinceDate\)' -or
    $codeText -notmatch 'sinceDate == DateTime\.MinValue') {
    throw 'The since-date binding no longer handles an empty statistics period safely.'
}
if ($viewModel -notmatch 'new\s+GetNetworkStatistics\(false\)' -or
    $viewModel -notmatch 'SelectedItem\s*=\s*Items\.FirstOrDefault\(\)') {
    throw 'The page no longer loads TDLib statistics and selects the first available network group.'
}
if ($viewModel -notmatch 'if\s*\(confirm\s*==\s*ContentDialogResult\.Primary\)[\s\S]*?new\s+ResetNetworkStatistics\(\)') {
    throw 'The existing explicit reset confirmation/API was changed.'
}
if ($viewModel -notmatch 'NetworkUsageMobileTab|NetworkUsageRoamingTab|NetworkUsageWiFiTab') {
    throw 'The network tab model no longer maps Mobile, Roaming and Wi-Fi labels.'
}
if ($viewModel -match 'new\s+(?:SetProxy|AddProxy|RemoveProxy)') {
    throw 'Network usage view unexpectedly acquired proxy mutation actions.'
}

'PASS: network usage tabs/typed rows, mobile tokens, RU/EN labels, date hierarchy, safe vertical scrolling, W10M-compatible controls, and confirmed reset route verified statically; no reset/network action was executed.'
