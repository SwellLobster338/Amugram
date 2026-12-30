$ErrorActionPreference = 'Stop'

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Get-MethodBody([string]$source, [string]$signature, [string]$label) {
    $start = $source.IndexOf($signature, [StringComparison]::Ordinal)
    Require ($start -ge 0) "Missing $label method signature."
    $open = $source.IndexOf('{', $start)
    Require ($open -ge 0) "Missing opening brace for $label."
    $depth = 0
    for ($i = $open; $i -lt $source.Length; $i++) {
        if ($source[$i] -eq '{') { $depth++ }
        elseif ($source[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $source.Substring($open, $i - $open + 1) }
        }
    }
    throw "Unclosed method body for $label."
}

function Get-ReswValue([xml]$document, [string]$key) {
    $node = $document.SelectSingleNode("//*[local-name()='data' and @name='$key']/*[local-name()='value']")
    Require ($null -ne $node -and -not [string]::IsNullOrWhiteSpace($node.InnerText)) "Resource '$key' is missing or empty."
    return $node.InnerText.Trim()
}

$cursor = (Get-Item -LiteralPath $PSScriptRoot).FullName
$appRoot = $null
for ($depth = 0; $depth -lt 8 -and $null -eq $appRoot; $depth++) {
    if (Test-Path -LiteralPath (Join-Path $cursor 'Amugram.csproj')) { $appRoot = $cursor }
    elseif (Test-Path -LiteralPath (Join-Path $cursor 'Amugram/Amugram.csproj')) { $appRoot = Join-Path $cursor 'Amugram' }
    else {
        $parent = Split-Path -Parent $cursor
        if ([string]::IsNullOrWhiteSpace($parent) -or $parent -eq $cursor) { break }
        $cursor = $parent
    }
}
Require ($null -ne $appRoot) 'Could not find the Amugram app project from this test directory.'

$paths = @{
    AutoXaml = Join-Path $appRoot 'Views/Settings/SettingsDataAutoPage.xaml'
    AutoCode = Join-Path $appRoot 'Views/Settings/SettingsDataAutoPage.xaml.cs'
    StorageXaml = Join-Path $appRoot 'Views/Settings/SettingsDataAndStoragePage.xaml'
    StorageCode = Join-Path $appRoot 'Views/Settings/SettingsDataAndStoragePage.xaml.cs'
    StorageVm = Join-Path $appRoot 'ViewModels/Settings/SettingsDataAndStorageViewModel.cs'
    AutoVm = Join-Path $appRoot 'ViewModels/Settings/SettingsDataAutoViewModel.cs'
    Tokens = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'
    Project = Join-Path $appRoot 'Amugram.csproj'
    En = Join-Path $appRoot 'Strings/en/Resources.resw'
    Ru = Join-Path $appRoot 'Strings/ru/Resources.resw'
    EnAdditional = Join-Path $appRoot 'Strings/en/Additional.resw'
    RuAdditional = Join-Path $appRoot 'Strings/ru/Additional.resw'
}
foreach ($path in $paths.Values) { Require (Test-Path -LiteralPath $path) "Missing data auto-download source: $path" }

$text = @{}
foreach ($key in $paths.Keys) { $text[$key] = [IO.File]::ReadAllText((Resolve-Path $paths[$key])) }
$xml = @{}
foreach ($key in @('AutoXaml', 'StorageXaml', 'Tokens', 'En', 'Ru', 'EnAdditional', 'RuAdditional')) {
    try { [xml]$xml[$key] = $text[$key] }
    catch { throw "Invalid XML in '$($paths[$key])': $_" }
}
$xNs = New-Object Xml.XmlNamespaceManager($xml.AutoXaml.NameTable)
$xNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$storageNs = New-Object Xml.XmlNamespaceManager($xml.StorageXaml.NameTable)
$storageNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$tokenNs = New-Object Xml.XmlNamespaceManager($xml.Tokens.NameTable)
$tokenNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')

function Get-AutoNode([string]$name) {
    $node = $xml.AutoXaml.SelectSingleNode("//*[@x:Name='$name']", $xNs)
    Require ($null -ne $node) "Data auto-download control '$name' is missing."
    return $node
}

# Real route: Settings → Data & Storage → one media type → SettingsDataAutoPage.
$root = $xml.AutoXaml.SelectSingleNode("/*[local-name()='HostedPage']")
Require ($null -ne $root -and
    $root.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.Settings.SettingsDataAutoPage') 'SettingsDataAutoPage is not the page loaded by this XAML.'
Require ($text.Project.Contains('<Page Include="Views\Settings\SettingsDataAutoPage.xaml">') -and
    $text.Project.Contains('<TargetPlatformMinVersion>10.0.15063.0</TargetPlatformMinVersion>')) 'The auto-download page registration or API 15063 floor changed.'
$categories = @(
    @('AutoDownloadPhotos', 'Photos'),
    @('AutoDownloadVideos', 'Videos'),
    @('AutoDownloadFiles', 'Documents'),
    @('AudioAutodownload', 'VoiceMessages'))
foreach ($category in $categories) {
    $typeName = $category[0]
    $enumName = $category[1]
    $button = $xml.StorageXaml.SelectSingleNode("//*[local-name()='DesktopSettingsButton' and @Content='{CustomResource $typeName}']", $storageNs)
    Require ($null -ne $button -and
        $button.GetAttribute('Command') -eq '{x:Bind ViewModel.AutoDownloadCommand}' -and
        $button.GetAttribute('CommandParameter') -eq "{x:Bind settings:AutoDownloadType.$enumName}") `
        "The Data & Storage '$typeName' row no longer routes the selected type to the editor."
}
$route = Get-MethodBody $text.StorageVm 'public void AutoDownloadExecute(AutoDownloadType type)' 'Data & Storage auto-download route'
Require ($route.Contains('NavigationService.Navigate(typeof(SettingsDataAutoPage), type);')) 'The auto-download editor route or media-type parameter changed.'
$autoPageCode = $text.AutoCode
Require ($autoPageCode.Contains('DataContext = TLContainer.Current.Resolve<SettingsDataAutoViewModel>();') -and
    -not $autoPageCode.Contains('Content =')) 'The page no longer renders its XAML or resolves its view model.'

# All per-chat scopes remain direct two-way settings with large phone touch rows.
$firstCard = $xml.AutoXaml.SelectSingleNode("//*[local-name()='HeaderedControl' and @Header='{x:Bind ViewModel.Header, Mode=OneWay}']", $xNs)
Require ($null -ne $firstCard) 'The media-specific scope card/header is missing.'
$toggleMap = @(
    @('Contacts', 'AutoDownloadContacts'),
    @('PrivateChats', 'AutodownloadPrivateChats'),
    @('Groups', 'AutodownloadGroupChats'),
    @('Channels', 'AutoDownloadChannels'))
foreach ($toggle in $toggleMap) {
    $binding = "{x:Bind ViewModel.$($toggle[0]), Mode=TwoWay}"
    $node = $firstCard.SelectSingleNode(".//*[local-name()='ToggleSwitch' and @IsOn='$binding']")
    Require ($null -ne $node -and
        $node.GetAttribute('Header') -eq "{CustomResource $($toggle[1])}" -and
        $node.GetAttribute('MinHeight') -eq '{StaticResource AmugramMobileRowMinimum}' -and
        $node.GetAttribute('Style') -eq '{StaticResource CheckButtonStyle}') `
        "The '$($toggle[0])' scope lost its two-way binding, localized label or touch row."
}
$rowToken = $xml.Tokens.SelectSingleNode("//*[@x:Key='AmugramMobileRowMinimum']", $tokenNs)
$touchToken = $xml.Tokens.SelectSingleNode("//*[@x:Key='AmugramMobileTouchPreferred']", $tokenNs)
$sliderStyle = $xml.Tokens.SelectSingleNode("//*[@x:Key='AmugramMobileSliderStyle']", $tokenNs)
Require ($null -ne $rowToken -and $rowToken.InnerText.Trim() -eq '56' -and
    $null -ne $touchToken -and $touchToken.InnerText.Trim() -eq '44' -and
    $null -ne $sliderStyle -and $sliderStyle.InnerXml.Contains('AmugramMobileTouchPreferred')) `
    'Phone toggle-row or slider touch-size tokens changed.'

# The size limit remains nonlinear and only appears for videos/files; its range is now explicit.
$limitCard = $xml.AutoXaml.SelectSingleNode("//*[local-name()='HeaderedControl' and @Header='{CustomResource AutoDownloadMaxFileSize}']", $xNs)
$slider = Get-AutoNode 'MaximumFileSizeSlider'
Require ($null -ne $limitCard -and
    $limitCard.GetAttribute('Visibility') -eq '{x:Bind ViewModel.IsLimitSupported, Mode=OneWay, Converter={StaticResource BooleanToVisibilityConverter}}' -and
    $limitCard.GetAttribute('Footer') -eq '{x:Bind ConvertUpTo(ViewModel.Limit), Mode=OneWay}') 'The supported-type or current-size summary visibility changed.'
Require ($slider.GetAttribute('Value') -eq '{x:Bind ConvertLimit(ViewModel.Limit), Mode=TwoWay, BindBack=ConvertLimitBack}' -and
    $slider.GetAttribute('Minimum') -eq '0' -and $slider.GetAttribute('Maximum') -eq '1' -and
    $slider.GetAttribute('StepFrequency') -eq '0.01' -and
    $slider.GetAttribute('Style') -eq '{StaticResource AmugramMobileSliderStyle}' -and
    $slider.GetAttribute('AutomationProperties.Name') -eq '{CustomResource AutoDownloadMaxFileSize}' -and
    $slider.GetAttribute('AutomationProperties.HelpText') -eq '{x:Bind ConvertUpTo(ViewModel.Limit), Mode=OneWay}') `
    'The accessible nonlinear file-size slider or its bind-back semantics changed.'
$range = Get-AutoNode 'MaximumFileSizeRange'
Require ($range.GetAttribute('AutomationProperties.AccessibilityView') -eq 'Raw' -and
    $null -ne $range.SelectSingleNode("./*[local-name()='TextBlock' and @Text='{x:Bind ConvertUpTo(512000)}']") -and
    $null -ne $range.SelectSingleNode("./*[local-name()='TextBlock' and @Text='{x:Bind ConvertUpTo(2097152000)}']")) `
    'The FileSizeConverter-formatted 500 KB–2 GB scale endpoints are missing or announced twice.'
Require ($text.AutoCode.Contains('private const long MAX_FILE_SIZE = 1024L * 1024L * 2000L;') -and
    $text.AutoCode.Contains('return FileSizeConverter.Convert(limit, true);')) 'Range labels no longer use the existing localized size conversion/limit.'

# Lifecycle regression: route load maps the selected media type; Done applies staged values then returns.
$loadEditor = Get-MethodBody $text.AutoVm 'public override Task OnNavigatedToAsync(object parameter, NavigationMode navigationMode, IDictionary<string, object> state)' 'auto-download editor load'
foreach ($required in @('case AutoDownloadType.Photos:', 'case AutoDownloadType.Videos:', 'case AutoDownloadType.VoiceMessages:', 'case AutoDownloadType.Documents:', 'mode = preferences.Photos;', 'mode = preferences.Videos;', 'mode = preferences.VoiceMessages;', 'mode = preferences.Documents;', 'limit = preferences.MaximumVideoSize;', 'limit = preferences.MaximumDocumentSize;', 'RaisePropertyChanged(nameof(IsLimitSupported));')) {
    Require ($loadEditor.Contains($required)) "Media-type load state changed: $required"
}
Require ($text.AutoVm.Contains('public bool IsLimitSupported => _type != AutoDownloadType.Photos && _type != AutoDownloadType.VoiceMessages;')) 'Photo/audio size-limit support semantics changed.'
Require ($text.AutoVm.Contains('if (AutoSave && !_initializing) ApplyPreferences();') -and
    -not $autoPageCode.Contains('AutoSave = true')) 'The per-type page no longer stages edits until Done, so Back could persist them unexpectedly.'
$send = Get-MethodBody $text.AutoVm 'private void SendExecute()' 'Done/apply action'
Require ($send.Contains('ApplyPreferences();') -and $send.IndexOf('ApplyPreferences();', [StringComparison]::Ordinal) -lt $send.IndexOf('NavigationService.GoBack();', [StringComparison]::Ordinal)) 'Done must apply the selected settings before returning.'
$apply = Get-MethodBody $text.AutoVm 'internal void ApplyPreferences()' 'auto-download apply semantics'
Require ($apply.Contains('mode &= ~(AutoDownloadMode.WifiContacts | AutoDownloadMode.WifiPrivateChats') -and
    $apply.Contains('AutoDownloadMode.WifiGroups | AutoDownloadMode.WifiChannels') -and
    $apply.Contains('preferences.UpdatePhotosMode(mode)') -and
    $apply.Contains('preferences.UpdateVoiceMessagesMode(mode)') -and
    $apply.Contains('preferences.UpdateVideosMode(mode, _limit)') -and
    $apply.Contains('preferences.UpdateDocumentsMode(mode, _limit)') -and
    $apply.Contains('Settings.AutoDownload = preferences;')) 'Apply no longer updates only Wi-Fi scopes while preserving other media/network flags and size limits.'

$storageLoad = Get-MethodBody $text.StorageVm 'public override async Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)' 'Data & Storage asynchronous load'
$refresh = Get-MethodBody $text.StorageVm 'private async Task RefreshAutoEditorsAsync()' 'auto-download editor refresh'
Require ($storageLoad.Contains('await RefreshAutoEditorsAsync();') -and
    $refresh.Contains('await AutoDownloadPhotos.OnNavigatedToAsync') -and
    $refresh.Contains('await AutoDownloadVideos.OnNavigatedToAsync') -and
    $refresh.Contains('await AutoDownloadDocuments.OnNavigatedToAsync') -and
    $refresh.Contains('await AutoDownloadVoiceMessages.OnNavigatedToAsync')) 'Data & Storage async preferences loading/refresh changed.'
$reset = Get-MethodBody $text.StorageVm 'private async void ResetAutoDownloadExecute()' 'reset behavior'
Require ($reset.Contains('MessagePopup.ShowAsync(Strings.Resources.ResetAutomaticMediaDownloadAlert') -and
    $reset.Contains('new GetAutoDownloadSettingsPresets()') -and
    $reset.Contains('RefreshAutoEditorsAsync();')) 'Confirmed reset/preset refresh behavior changed.'
$resetButton = $xml.StorageXaml.SelectSingleNode("//*[@x:Name='ResetAutoDownload']", $storageNs)
Require ($null -ne $resetButton -and $resetButton.GetAttribute('Command') -eq '{x:Bind ViewModel.ResetAutoDownloadCommand}') 'The existing reset command is no longer reachable from Data & Storage.'
$header = $xml.AutoXaml.SelectSingleNode("//*[local-name()='HostedPage.Header']/*[local-name()='ButtonPageHeader']", $xNs)
Require ($null -ne $header -and
    $header.GetAttribute('Text') -eq '{x:Bind ViewModel.Title, Mode=OneWay}' -and
    $header.GetAttribute('Command') -eq '{x:Bind ViewModel.SendCommand}' -and
    $header.GetAttribute('CommandToolTip') -eq '{CustomResource Done}') 'The mobile Done/apply header route changed.'

# Existing RU and EN strings already cover all displayed media and scope names.
foreach ($key in @('AutoDownloadPhotos', 'AutoDownloadVideos', 'AutoDownloadFiles', 'AudioAutodownload', 'AutoDownloadContacts', 'AutodownloadPrivateChats', 'AutodownloadGroupChats', 'AutoDownloadChannels', 'AutoDownloadMaxFileSize', 'Done')) {
    [void](Get-ReswValue $xml.En $key)
    [void](Get-ReswValue $xml.Ru $key)
}
foreach ($key in @('AutoDownloadPhotosTitle', 'AutoDownloadVideosTitle', 'AutoDownloadFilesTitle')) {
    [void](Get-ReswValue $xml.En $key)
    [void](Get-ReswValue $xml.Ru $key)
}
foreach ($key in @('AutoDownloadAudioTitle')) {
    [void](Get-ReswValue $xml.EnAdditional $key)
    [void](Get-ReswValue $xml.RuAdditional $key)
}

Write-Output 'PASS: Data & Storage → type-specific editor route; four 56px scope toggles; accessible 500 KB–2 GB limit slider; staged edits/Done/Back/reset/async-load lifecycle; RU/EN labels and API 15063 source contracts validated. Source-only; no settings writes/build/install.'
