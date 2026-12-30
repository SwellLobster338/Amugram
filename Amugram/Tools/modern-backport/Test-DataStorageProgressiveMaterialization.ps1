$ErrorActionPreference = 'Stop'

$appRoot = Join-Path $PSScriptRoot '../../Amugram'
$xamlPath = Join-Path $appRoot 'Views/Settings/SettingsDataAndStoragePage.xaml'
$codePath = Join-Path $appRoot 'Views/Settings/SettingsDataAndStoragePage.xaml.cs'
$viewModelPath = Join-Path $appRoot 'ViewModels/Settings/SettingsDataAndStorageViewModel.cs'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$xamlText = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
$viewModel = [IO.File]::ReadAllText((Resolve-Path $viewModelPath))
$project = [IO.File]::ReadAllText((Resolve-Path $projectPath))
try { [xml]$xaml = $xamlText } catch { throw "Data & Storage XAML is invalid: $_" }

if ($project -notmatch '<TargetPlatformMinVersion>10\.0\.15063\.0</TargetPlatformMinVersion>') {
    throw 'The target minimum must remain Windows 10 Mobile 15063.'
}
if ($xamlText -notmatch 'Loaded="Page_Loaded"') { throw 'Deferred settings materialization must begin from the rendered page lifecycle.' }

$expectedSections = [ordered]@{
    AutoDownloadSection = 'IsAutoDownloadSectionLoaded'
    DownloadAndStreamingSection = 'IsDownloadAndStreamingSectionLoaded'
    AutoplaySection = 'IsAutoplaySectionLoaded'
    OtherPreferencesSection = 'IsOtherPreferencesSectionLoaded'
}
foreach ($section in $expectedSections.GetEnumerator()) {
    $nodes = @($xaml.SelectNodes("//*[local-name()='StackPanel' and @*[local-name()='Name' and namespace-uri()='http://schemas.microsoft.com/winfx/2006/xaml']='$($section.Key)']"))
    if ($nodes.Count -ne 1 -or $nodes[0].GetAttribute('Load', 'http://schemas.microsoft.com/winfx/2006/xaml') -ne "{x:Bind ViewModel.$($section.Value), Mode=OneWay}") {
        throw "The $($section.Key) section must start unloaded and use its observable progressive-load flag."
    }
    if ($viewModel -notmatch "public bool $($section.Value)\s*\{") { throw "Missing observable ViewModel state $($section.Value)." }
}

$statsButton = $xaml.SelectSingleNode("//*[local-name()='DesktopSettingsButton' and @Click='Storage_Click']")
if ($null -eq $statsButton -or $statsButton.ParentNode.ParentNode.GetAttribute('Load', 'http://schemas.microsoft.com/winfx/2006/xaml')) {
    throw 'The first real storage/network card must be available before deferred detail sections.'
}
if ($xamlText -notmatch 'ViewModel\.IsDetailsLoading, Mode=OneWay' -or $xamlText -notmatch '<ProgressRing[^>]*IsActive="True"') {
    throw 'A non-blocking loading indicator must stay visible while the detail sections are still materializing.'
}
if ($xamlText -notmatch 'AutomationProperties\.Name="\{CustomResource Loading\}"' -or $xamlText -notmatch 'IsHitTestVisible="False"') {
    throw 'The loading indicator must be localized, accessible and non-blocking.'
}

$loadHandler = [regex]::Match($code, 'private async void Page_Loaded\([^)]*\)\s*\{(?<body>(?:[^{}]|\{(?<d>)|\}(?<-d>))*(?(d)(?!)))\}')
if (-not $loadHandler.Success) { throw 'The progressive section materialization handler is missing.' }
$body = $loadHandler.Groups['body'].Value
$lastIndex = -1
foreach ($flag in $expectedSections.Values) {
    $index = $body.IndexOf("ViewModel.$flag = true", [StringComparison]::Ordinal)
    if ($index -le $lastIndex) { throw 'Detail sections must be materialized once, in their visual order.' }
    $lastIndex = $index
}
if ([regex]::Matches($body, 'Dispatcher\.RunAsync\(CoreDispatcherPriority\.Low').Count -ne 4 -or
    [regex]::Matches($body, 'await Task\.Delay\(32\)').Count -ne 3) {
    throw 'Each section must materialize at low dispatcher priority with frame-yield gaps.'
}
if ($body -match 'await\s+Dispatcher\.RunAsync') {
    throw 'UWP IAsyncAction from CoreDispatcher.RunAsync is not directly awaitable with the project C# 7.3 toolchain.'
}

foreach ($binding in @('ViewModel.AutoDownloadEnabled, Mode=TwoWay', 'ViewModel.IsStreamingEnabled, Mode=TwoWay', 'ViewModel.IsAutoPlayAnimationsEnabled, Mode=TwoWay', 'ViewModel.IsAutoPlayVideosEnabled, Mode=TwoWay', 'ViewModel.ClearDraftsCommand')) {
    if (-not $xamlText.Contains($binding)) { throw "Existing setting/action binding was removed: $binding" }
}

'PASS: Data & Storage keeps the first real stats card available, materializes detail sections progressively on 15063, exposes loading state until completion, and preserves preference/action bindings.'
