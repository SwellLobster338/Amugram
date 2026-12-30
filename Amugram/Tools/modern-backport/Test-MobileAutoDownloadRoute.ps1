$ErrorActionPreference = 'Stop'

$projectRoot = Join-Path $PSScriptRoot '../../Amugram'
$settingsPagePath = Join-Path $projectRoot 'Views/Settings/SettingsDataAndStoragePage.xaml'
$detailPagePath = Join-Path $projectRoot 'Views/Settings/SettingsDataAutoPage.xaml'
$settingsVmPath = Join-Path $projectRoot 'ViewModels/Settings/SettingsDataAndStorageViewModel.cs'
$detailVmPath = Join-Path $projectRoot 'ViewModels/Settings/SettingsDataAutoViewModel.cs'
$detailCodePath = Join-Path $projectRoot 'Views/Settings/SettingsDataAutoPage.xaml.cs'
$tokenPath = Join-Path $projectRoot 'Themes/AmugramMobileTokens.xaml'
$projectFilePath = Join-Path $projectRoot 'Amugram.csproj'

function Read-Xml([string]$path) {
    $document = New-Object System.Xml.XmlDocument
    $document.PreserveWhitespace = $true
    $document.Load($path)
    return $document
}

function Assert([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

$main = Read-Xml $settingsPagePath
$detail = Read-Xml $detailPagePath
$tokens = Read-Xml $tokenPath
$mainText = [IO.File]::ReadAllText($settingsPagePath)
$detailText = [IO.File]::ReadAllText($detailPagePath)
$settingsVm = [IO.File]::ReadAllText($settingsVmPath)
$detailVm = [IO.File]::ReadAllText($detailVmPath)
$detailCode = [IO.File]::ReadAllText($detailCodePath)

# The summary rows must invoke the existing typed command exactly once per media type.
$mainNs = New-Object System.Xml.XmlNamespaceManager($main.NameTable)
$mainNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$buttons = @($main.SelectNodes("//*[local-name()='DesktopSettingsButton'][@Command]", $mainNs) |
    Where-Object { $_.GetAttribute('Command', '') -match 'ViewModel\.AutoDownloadCommand' })
$types = @('Photos', 'Videos', 'Documents', 'VoiceMessages')
foreach ($type in $types) {
    $parameter = "{x:Bind settings:AutoDownloadType.$type}"
    $foundRows = @($buttons | Where-Object { $_.GetAttribute('CommandParameter', '') -eq $parameter })
    Assert ($foundRows.Count -eq 1) "Expected one AutoDownloadCommand row for $type."
    Assert ($foundRows[0].GetAttribute('IsEnabled', '') -match 'ViewModel.AutoDownloadEnabled') "The $type row must follow the master auto-download switch."
    Assert ($foundRows[0].GetAttribute('Description', '') -match 'ConvertAutoDownload') "The $type row must show the localized current summary."
}
Assert ($buttons.Count -eq 4) 'The main page must expose exactly four auto-download detail routes.'
Assert (-not $mainText.Contains('DesktopDataAutoView')) 'The obsolete inline desktop auto-download editor must not remain.'
Assert ($settingsVm -match 'AutoDownloadCommand\s*=\s*new RelayCommand<AutoDownloadType>\(AutoDownloadExecute\)') 'The route must use the existing typed command.'
Assert ($settingsVm -match 'NavigationService\.Navigate\(typeof\(SettingsDataAutoPage\),\s*type\)') 'The existing command must route the selected type to the mobile detail page.'
Assert ($settingsVm -match 'RefreshAutoEditorsAsync\(\)') 'Returning to the main page must refresh existing summary view models.'

# Detail page keeps staged Wi-Fi toggles, Done, and the existing video/document limit binding.
$detailNs = New-Object System.Xml.XmlNamespaceManager($detail.NameTable)
$detailNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$switches = @($detail.SelectNodes("//*[local-name()='ToggleSwitch']", $detailNs))
foreach ($name in @('Contacts', 'PrivateChats', 'Groups', 'Channels')) {
    $expected = "ViewModel.$name"
    $count = @($switches | Where-Object { $_.GetAttribute('IsOn', '') -eq "{x:Bind $expected, Mode=TwoWay}" }).Count
    Assert ($count -eq 1) "Expected one two-way category binding for $name."
}
Assert ($detail.SelectSingleNode("//*[local-name()='ButtonPageHeader'][contains(@Command, 'ViewModel.SendCommand')]", $detailNs) -ne $null) 'The Done header must keep the existing SendCommand.'
Assert ($detailText -match 'ConvertLimit\(ViewModel\.Limit\), Mode=TwoWay, BindBack=ConvertLimitBack') 'The limit slider must retain the existing conversion and two-way binding.'
Assert ($detailText -match 'ViewModel\.IsLimitSupported') 'The limit editor must remain hidden for photos and voice messages.'
Assert ($detailVm -match 'NavigationService\.GoBack\(\)') 'Done must preserve the existing back-navigation behavior.'
Assert ($detailVm -match 'mode\s*&=\s*~\(AutoDownloadMode\.WifiContacts\s*\|\s*AutoDownloadMode\.WifiPrivateChats\s*\|\s*AutoDownloadMode\.WifiGroups\s*\|\s*AutoDownloadMode\.WifiChannels\)') 'The detail editor must mask only Wi-Fi flags and preserve cellular mode flags.'
Assert ($detailVm -match 'UpdateVideosMode\(mode, _limit\)') 'The current video mode and configured size must remain editable.'
Assert ($detailVm -match 'UpdateDocumentsMode\(mode, _limit\)') 'The current document mode and configured size must remain editable.'
Assert ($detailCode -match 'ConvertLimitBack\(double progress\)') 'The existing slider conversion callback must remain available.'
Assert ($detailCode -match 'ConvertUpTo\(int limit\)') 'The limit value summary callback must remain available.'

# Every newly used design token and localized auto-download resource must exist in the source dictionaries.
$tokenKeys = @($tokens.SelectNodes('//*') |
    Where-Object { $_.HasAttribute('Key', 'http://schemas.microsoft.com/winfx/2006/xaml') } |
    ForEach-Object { $_.GetAttribute('Key', 'http://schemas.microsoft.com/winfx/2006/xaml') })
foreach ($key in @('AmugramMobileCanvasBrush', 'AmugramMobileSurfaceBrush', 'AmugramMobileRadiusCard', 'AmugramMobileRowMinimum', 'AmugramMobileTypeBody', 'AmugramMobileTextPrimaryBrush', 'AmugramMobileSeparatorBrush', 'AmugramMobileSliderStyle')) {
    Assert ($tokenKeys -contains $key) "Missing shared design token: $key"
}

$stringsRoot = Join-Path $projectRoot 'Strings'
$english = @(
    [xml](Get-Content (Join-Path $stringsRoot 'en/Resources.resw') -Raw),
    [xml](Get-Content (Join-Path $stringsRoot 'en/Additional.resw') -Raw)
)
$russian = @(
    [xml](Get-Content (Join-Path $stringsRoot 'ru/Resources.resw') -Raw),
    [xml](Get-Content (Join-Path $stringsRoot 'ru/Additional.resw') -Raw)
)
foreach ($key in @('AutomaticMediaDownload', 'AutoDownloadAudioInfo', 'AutoDownloadMedia', 'AutoDownloadPhotos', 'AutoDownloadVideos', 'AutoDownloadFiles', 'AudioAutodownload', 'ResetAutomaticMediaDownload', 'AutoDownloadContacts', 'AutodownloadPrivateChats', 'AutodownloadGroupChats', 'AutoDownloadChannels', 'AutoDownloadMaxFileSize', 'AutoDownloadPhotosTitle', 'AutoDownloadVideosTitle', 'AutoDownloadFilesTitle', 'AutoDownloadAudioTitle', 'Done')) {
    $englishHasKey = @($english | Where-Object { $_.SelectSingleNode("//data[@name='$key']") -ne $null }).Count -gt 0
    $russianHasKey = @($russian | Where-Object { $_.SelectSingleNode("//data[@name='$key']") -ne $null }).Count -gt 0
    Assert $englishHasKey "Missing English auto-download resource: $key"
    Assert $russianHasKey "Missing Russian auto-download resource: $key"
}
$projectText = [IO.File]::ReadAllText($projectFilePath)
Assert ($projectText -match '<LangVersion>7\.3</LangVersion>') 'The project C# language version must remain 7.3.'
Assert ($projectText -match '<TargetPlatformMinVersion>10\.0\.15063\.0</TargetPlatformMinVersion>') 'The project minimum platform version must remain 15063.'

Write-Output 'PASS: four typed auto-download routes, staged detail-page bindings, preservation callbacks, shared tokens, RU/EN resources, C# 7.3, API 15063 minimum, and XAML XML validity.'
