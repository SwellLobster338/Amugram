$ErrorActionPreference = 'Stop'

$projectRoot = Join-Path $PSScriptRoot '../../Amugram'
$pagePath = Join-Path $projectRoot 'Views/Settings/SettingsDataAndStoragePage.xaml'
$pageCodePath = Join-Path $projectRoot 'Views/Settings/SettingsDataAndStoragePage.xaml.cs'
$viewModelPath = Join-Path $projectRoot 'ViewModels/Settings/SettingsDataAndStorageViewModel.cs'
$storagePagePath = Join-Path $projectRoot 'Views/Settings/SettingsStoragePage.xaml'
$storageViewModelPath = Join-Path $projectRoot 'ViewModels/Settings/SettingsStorageViewModel.cs'
$optimizationPagePath = Join-Path $projectRoot 'Views/Settings/SettingsStorageOptimizationPage.xaml'
$optimizationPageCodePath = Join-Path $projectRoot 'Views/Settings/SettingsStorageOptimizationPage.xaml.cs'
$tokensPath = Join-Path $projectRoot 'Themes/AmugramMobileTokens.xaml'
$projectFilePath = Join-Path $projectRoot 'Amugram.csproj'
$stringsRoot = Join-Path $projectRoot 'Strings'

function Assert([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Read-Xml([string]$path) {
    $document = New-Object System.Xml.XmlDocument
    $document.PreserveWhitespace = $true
    $document.Load((Resolve-Path $path))
    return $document
}

$page = Read-Xml $pagePath
$tokens = Read-Xml $tokensPath
$pageText = [IO.File]::ReadAllText((Resolve-Path $pagePath))
$pageCode = [IO.File]::ReadAllText((Resolve-Path $pageCodePath))
$viewModel = [IO.File]::ReadAllText((Resolve-Path $viewModelPath))
$storagePage = [IO.File]::ReadAllText((Resolve-Path $storagePagePath))
$storageViewModel = [IO.File]::ReadAllText((Resolve-Path $storageViewModelPath))
$optimizationPage = [IO.File]::ReadAllText((Resolve-Path $optimizationPagePath))
$optimizationPageCode = [IO.File]::ReadAllText((Resolve-Path $optimizationPageCodePath))
$project = [IO.File]::ReadAllText((Resolve-Path $projectFilePath))

Assert ($page.DocumentElement.LocalName -eq 'HostedPage') 'Data and Storage must remain a HostedPage with native back navigation.'
Assert ($page.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.Settings.SettingsDataAndStoragePage') 'The XAML class changed unexpectedly.'
Assert ($pageText -notmatch 'Microsoft\.UI\.Xaml|\bmuxc:|NavigationView|ItemsRepeater|TeachingTip|CommandBarFlyout') 'The page introduced a control/API outside the Windows 10 Mobile 15063 surface.'
Assert ($pageText -match 'VerticalScrollMode="Auto"' -and $pageText -match 'HorizontalScrollMode="Disabled"') 'The portrait settings list must scroll vertically without horizontal drift.'
Assert ($pageText -match 'AmugramMobileCanvasBrush' -and $pageText -match 'AmugramMobileSurfaceCardStyle' -and $pageText -match 'AmugramMobileSectionTextStyle') 'The mobile canvas, card surfaces and section hierarchy must be present.'

# Every tappable row and toggle uses the shared phone row minimum.
$rowControls = @($page.SelectNodes("//*[local-name()='DesktopSettingsButton' or local-name()='ToggleSwitch']"))
Assert ($rowControls.Count -ge 12) 'Expected the complete data/storage action and preference set.'
foreach ($control in $rowControls) {
    Assert ($control.GetAttribute('MinHeight') -eq '{StaticResource AmugramMobileRowMinimum}') "A $($control.LocalName) lost the mobile touch-row height."
}
$switchesWithWrongTypeSize = @($rowControls | Where-Object { $_.LocalName -eq 'ToggleSwitch' -and $_.GetAttribute('FontSize') -ne '{StaticResource AmugramMobileTypeBody}' })
Assert ($switchesWithWrongTypeSize.Count -eq 0) 'A preference switch lost the mobile body type size.'

# Data counters and navigation must remain on the existing destinations.
$xamlNs = New-Object System.Xml.XmlNamespaceManager($page.NameTable)
$xamlNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$storageButton = $page.SelectSingleNode("//*[local-name()='DesktopSettingsButton'][@Click='Storage_Click']", $xamlNs)
$networkButton = $page.SelectSingleNode("//*[local-name()='DesktopSettingsButton'][@Click='Stats_Click']", $xamlNs)
$proxyButton = $page.SelectSingleNode("//*[local-name()='DesktopSettingsButton'][@Click='Proxy_Click']", $xamlNs)
Assert ($storageButton -ne $null -and $storageButton.GetAttribute('Badge') -eq '{x:Bind ViewModel.StorageUsage, Mode=OneWay}') 'The storage usage row lost its live size and route.'
Assert ($networkButton -ne $null -and $networkButton.GetAttribute('Badge') -eq '{x:Bind ViewModel.NetworkUsage, Mode=OneWay}') 'The network usage row lost its live counter and route.'
Assert ($proxyButton -ne $null) 'Proxy settings must remain reachable.'
Assert ($pageCode -match 'Storage_Click[\s\S]*?Frame\.Navigate\(typeof\(SettingsStoragePage\)\)' -and $pageCode -match 'Stats_Click[\s\S]*?Frame\.Navigate\(typeof\(SettingsNetworkPage\)\)' -and $pageCode -match 'Proxy_Click[\s\S]*?Frame\.Navigate\(typeof\(SettingsProxiesPage\)\)') 'An existing storage, network or proxy navigation target changed.'
Assert ($viewModel -match 'new GetStorageStatisticsFast\(\)' -and $viewModel -match 'new GetNetworkStatistics\(false\)' -and $viewModel -match 'ReceivedBytes\s*\+\s*x\.SentBytes') 'Storage/network statistics must keep their current data sources and byte aggregation.'

# Auto-download editor routes and all existing media preferences remain bound to the same model.
$autoRows = @($page.SelectNodes("//*[local-name()='DesktopSettingsButton']", $xamlNs) | Where-Object { $_.GetAttribute('Command') -match 'ViewModel\.AutoDownloadCommand' })
Assert ($autoRows.Count -eq 4) 'The page must expose exactly four existing auto-download detail routes.'
foreach ($type in @('Photos', 'Videos', 'Documents', 'VoiceMessages')) {
    $expectedParameter = "{x:Bind settings:AutoDownloadType.$type}"
    $rows = @($autoRows | Where-Object { $_.GetAttribute('CommandParameter') -eq $expectedParameter })
    Assert ($rows.Count -eq 1) "The $type auto-download option is missing or duplicated."
    Assert ($rows[0].GetAttribute('IsEnabled') -match 'ViewModel\.AutoDownloadEnabled') "The $type option no longer follows the master switch."
    Assert ($rows[0].GetAttribute('Description') -match 'ConvertAutoDownload') "The $type option must show its current rule summary."
}
Assert ($pageText -match 'IsOn="\{x:Bind ViewModel\.AutoDownloadEnabled, Mode=TwoWay\}"' -and $pageText -match 'ViewModel\.ResetAutoDownloadCommand') 'The master auto-download switch and guarded reset action must remain.'
foreach ($binding in @('ViewModel.DownloadLocationCommand', 'ViewModel.IsStreamingEnabled, Mode=TwoWay', 'ViewModel.IsAutoPlayAnimationsEnabled, Mode=TwoWay', 'ViewModel.IsAutoPlayVideosEnabled, Mode=TwoWay', 'ViewModel.UseLessDataCommand', 'ViewModel.CreateAndSaveGifThumbnails, Mode=TwoWay', 'ViewModel.SaveCameraMediaInGallery, Mode=TwoWay', 'ViewModel.ClearDraftsCommand')) {
    Assert ($pageText.Contains($binding)) "The page lost an existing preference/action binding: $binding"
}

# Destructive operations and settings changes continue through their existing confirmation flows.
Assert ($viewModel -match 'ResetAutoDownloadExecute[\s\S]*?MessagePopup\.ShowAsync\(Strings\.Resources\.ResetAutomaticMediaDownloadAlert' -and $viewModel -match 'confirm\s*==\s*ContentDialogResult\.Primary') 'Auto-download reset must remain confirmation gated.'
Assert ($viewModel -match 'DownloadLocationExecute[\s\S]*?ShowQueuedAsync\(\)[\s\S]*?confirm\s*==\s*ContentDialogResult\.Primary') 'Download-location changes must remain behind the existing picker confirmation.'
Assert ($viewModel -match 'ClearDraftsExecute[\s\S]*?MessagePopup\.ShowAsync\(Strings\.Resources\.AreYouSureClearDrafts[\s\S]*?confirm\s*!=\s*ContentDialogResult\.Primary[\s\S]*?ClearAllDraftMessages\(true\)') 'Cloud draft deletion must remain confirmation gated.'
Assert ($storagePage -match 'Command="\{x:Bind ViewModel\.ClearCacheCommand\}"') 'The existing cache clear action is missing from Storage Usage.'
Assert ($storagePage -match 'ItemClick="ListView_ItemClick"' -and $storageViewModel -match 'new SettingsStorageOptimizationPage\(ProtoService, byChat\)' -and $storageViewModel -match 'await dialog\.ShowQueuedAsync\(\)' -and $storageViewModel -match 'confirm != ContentDialogResult\.Primary[\s\S]*?new OptimizeStorage\(') 'Cache cleanup must still show the per-chat/media confirmation before OptimizeStorage.'
Assert ($optimizationPage -match 'PrimaryButtonClick="ContentDialog_PrimaryButtonClick"' -and $optimizationPageCode -match 'PrimaryButtonText = Strings\.Resources\.CacheClear' -and $optimizationPageCode -match 'SelectedItems = items\.Where') 'The cache cleanup confirmation must retain its clear action and selected-file summary.'

# Ensure every mobile token referenced by this screen resolves in the shared dictionary.
$tokenNs = New-Object System.Xml.XmlNamespaceManager($tokens.NameTable)
$tokenNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$tokenKeys = @($tokens.SelectNodes('//*[@x:Key]', $tokenNs) | ForEach-Object { $_.GetAttribute('Key', 'http://schemas.microsoft.com/winfx/2006/xaml') })
foreach ($token in [regex]::Matches($pageText, '\{StaticResource (AmugramMobile[A-Za-z0-9]+)\}') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique) {
    Assert ($tokenKeys -contains $token) "Referenced mobile design token '$token' is undefined."
}

# Verify the localized strings used by this screen and the platform minimum.
foreach ($language in @('en', 'ru')) {
    foreach ($key in @('AutomaticMediaDownload', 'AutoDownloadAudioInfo', 'AutoDownloadMedia', 'AutoDownloadPhotos', 'AutoDownloadVideos', 'AutoDownloadFiles', 'AudioAutodownload', 'ResetAutomaticMediaDownload', 'AutoplayMedia', 'AutoplayVideoInfo', 'AutoplayGifs', 'AutoplayVideo', 'ChatCamera', 'SaveToGallery')) {
        $resourcePath = Join-Path $stringsRoot "$language/Resources.resw"
        $resources = Read-Xml $resourcePath
        Assert ($resources.SelectSingleNode("/root/data[@name='$key']") -ne $null) "$language resource key '$key' is missing."
    }
}
$englishAdditional = Read-Xml (Join-Path $stringsRoot 'en/Additional.resw')
foreach ($key in @('DesktopDataSettings', 'DesktopDataUsage', 'DesktopStorageUsage', 'DesktopNetworkUsage', 'DesktopDownloadPath', 'DesktopTemporaryFolderHint', 'DesktopStreaming', 'DesktopEnableStreaming', 'DesktopEnableAllStreamingInfo', 'DesktopCalls', 'DesktopVoipUseLessData', 'DesktopProxy', 'DesktopProxySettings', 'DesktopPrivacyDeleteCloudDrafts')) {
    Assert ($englishAdditional.SelectSingleNode("/root/data[@name='$key']") -ne $null) "Existing desktop-compatible resource fallback '$key' is missing."
}
$englishAdditionalUi = Read-Xml (Join-Path $stringsRoot 'en/Additional.resw')
$russianAdditionalUi = Read-Xml (Join-Path $stringsRoot 'ru/Additional.resw')
foreach ($key in @('Thumbnails', 'SettingsThumbnailsGif', 'DesktopTemporaryFolder')) {
    Assert ($englishAdditionalUi.SelectSingleNode("/root/data[@name='$key']") -ne $null) "English Additional resource '$key' is missing."
    Assert ($russianAdditionalUi.SelectSingleNode("/root/data[@name='$key']") -ne $null) "Russian Additional resource '$key' is missing."
}
Assert ($project -match '<LangVersion>7\.3</LangVersion>') 'The project language version must remain C# 7.3.'
Assert ($project -match '<TargetPlatformMinVersion>10\.0\.15063\.0</TargetPlatformMinVersion>') 'The project minimum platform version must remain Windows 10 Mobile 15063.'

# The storage card heading must share the left edge of the free-space summary.
$storagePageXml = Read-Xml $storagePagePath
$storageNs = New-Object System.Xml.XmlNamespaceManager($storagePageXml.NameTable)
$storageNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$deviceStorageHeading = $storagePageXml.SelectSingleNode("//*[local-name()='TextBlock'][@Text='{CustomResource DeviceStorage}']")
$deviceStorageSummary = $storagePageXml.SelectSingleNode("//*[local-name()='TextBlock'][@x:Name='DeviceStorageSummary']", $storageNs)
Assert ($deviceStorageHeading -ne $null -and $deviceStorageHeading.GetAttribute('Margin') -eq '0,0,0,8' -and $deviceStorageHeading.GetAttribute('TextAlignment') -eq 'Left' -and $deviceStorageHeading.GetAttribute('HorizontalAlignment') -eq 'Stretch') 'Device storage heading should align left with the free-space summary.'
Assert ($deviceStorageSummary -ne $null -and [string]::IsNullOrEmpty($deviceStorageSummary.GetAttribute('Margin'))) 'Free-space summary should keep its unindented text origin.'

Write-Output 'PASS: portrait mobile hierarchy, touch rows, native XAML/API 15063, live statistics/routes, auto-download and media bindings, existing confirmation flows, aligned device storage heading, shared tokens, RU/EN resources and C# 7.3 source contracts.'
