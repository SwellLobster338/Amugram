$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$appRoot = Join-Path $repoRoot 'Amugram'
$pagePath = Join-Path $appRoot 'Views/Settings/SettingsNotificationsExceptionsPage.xaml'
$codePath = Join-Path $appRoot 'Views/Settings/SettingsNotificationsExceptionsPage.xaml.cs'
$viewModelPath = Join-Path $appRoot 'ViewModels/Settings/SettingsNotificationsExceptionsViewModel.cs'
$settingsPagePath = Join-Path $appRoot 'Views/Settings/SettingsNotificationsPage.xaml'
$settingsCodePath = Join-Path $appRoot 'ViewModels/Settings/SettingsNotificationsViewModel.cs'
$navigationPath = Join-Path $appRoot 'Navigation/Services/NavigationService.cs'
$cellPath = Join-Path $appRoot 'Controls/DesktopProfileCell.cs'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$appXamlPath = Join-Path $appRoot 'App.xaml'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'

$page = [IO.File]::ReadAllText((Resolve-Path $pagePath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
$viewModel = [IO.File]::ReadAllText((Resolve-Path $viewModelPath))
$settingsPage = [IO.File]::ReadAllText((Resolve-Path $settingsPagePath))
$settingsVm = [IO.File]::ReadAllText((Resolve-Path $settingsCodePath))
$navigation = [IO.File]::ReadAllText((Resolve-Path $navigationPath))
$cell = [IO.File]::ReadAllText((Resolve-Path $cellPath))
$project = [IO.File]::ReadAllText((Resolve-Path $projectPath))
$appXaml = [IO.File]::ReadAllText((Resolve-Path $appXamlPath))
$tokens = [IO.File]::ReadAllText((Resolve-Path $tokensPath))

try { [xml]$xml = $page }
catch { throw "SettingsNotificationsExceptionsPage.xaml is not valid XML: $_" }

if ($xml.DocumentElement.LocalName -ne 'HostedPage' -or
    $xml.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -ne 'Amugram.Views.Settings.SettingsNotificationsExceptionsPage') {
    throw 'The notifications exceptions page lost its native HostedPage/root identity.'
}
if ($page -match 'Microsoft\.UI\.Xaml|muxc:') { throw 'The page introduced a WinUI dependency.' }
$minPlatform = [regex]::Match($project, '<TargetPlatformMinVersion>([^<]+)</TargetPlatformMinVersion>').Groups[1].Value
if ($minPlatform -ne '10.0.15063.0') { throw "Expected API 15063 minimum, found '$minPlatform'." }
if ($appXaml -notmatch 'ms-appx:///Themes/AmugramMobileTokens\.xaml') { throw 'Mobile tokens are not loaded by App.xaml.' }

$mobileTokens = [regex]::Matches($page, '\{StaticResource (AmugramMobile[A-Za-z0-9]+)\}') |
    ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
foreach ($token in $mobileTokens) {
    if ($tokens -notmatch "x:Key=`"$token`"") { throw "Undefined shared mobile token '$token'." }
}

$resourceKeys = [regex]::Matches($page, '\{CustomResource ([A-Za-z0-9_.]+)\}') |
    ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
foreach ($culture in @('ru', 'en')) {
    $resourcesPath = Join-Path $appRoot "Strings/$culture/Resources.resw"
    $additionalPath = Join-Path $appRoot "Strings/$culture/Additional.resw"
    try {
        [xml]$resources = [IO.File]::ReadAllText((Resolve-Path $resourcesPath))
        [xml]$additional = [IO.File]::ReadAllText((Resolve-Path $additionalPath))
    }
    catch { throw "Could not parse $culture resource catalogs: $_" }
    foreach ($key in $resourceKeys) {
        if ($key.StartsWith('Desktop.', [StringComparison]::Ordinal)) {
            $localName = $key.Substring(8)
            $node = $resources.SelectSingleNode("/root/data[@name='$localName']/value")
            if ($null -eq $node -or [string]::IsNullOrWhiteSpace($node.InnerText)) {
                $node = $additional.SelectSingleNode("/root/data[@name='Desktop$localName']/value")
                if ($null -eq $node -or [string]::IsNullOrWhiteSpace($node.InnerText)) {
                    throw "$culture resources are missing '$key' and its Additional fallback."
                }
            }
        }
        else {
            $node = $resources.SelectSingleNode("/root/data[@name='$key']/value")
            if ($null -eq $node -or [string]::IsNullOrWhiteSpace($node.InnerText)) {
                throw "$culture resources are missing '$key'."
            }
        }
    }
}

foreach ($contract in @(
    'AutomationProperties.Name="{CustomResource NotificationsExceptions}"',
    'ItemsSource="{x:Bind ViewModel.Items}"',
    'ItemClick="ListView_ItemClick"',
    'IsItemClickEnabled="True"',
    'ContainerContentChanging="OnContainerContentChanging"',
    'SelectionMode="None"',
    'ItemsPanelCornerRadius="{StaticResource AmugramMobileRadiusCard}"',
    'Text="{x:Bind ViewModel.Items.Count, Mode=OneWay}"',
    'Visibility="{x:Bind ViewModel.Items.Count, Mode=OneWay, Converter={StaticResource BooleanToVisibilityConverter}, ConverterParameter=Inverse}"',
    'AutomationProperties.LiveSetting="Polite"',
    'DesktopProfileCell',
    '<Setter Property="MinHeight" Value="72"/>')) {
    if (-not $page.Contains($contract)) { throw "The mobile exceptions list is missing '$contract'." }
}
if ($page -match 'AutomationProperties\.Name="\{CustomResource NotificationsExceptions\}"\s*/>') {
    throw 'The numeric count must expose its number; the list itself carries the localized list name.'
}

# Runtime navigation passes a scope and initializes the view model before it
# explicitly refreshes compiled bindings, so the existing one-time ItemsSource
# binding still receives the per-scope incremental collection.
foreach ($scope in @('PrivateChats', 'GroupChats', 'ChannelChats')) {
    if ($settingsVm -notmatch "SettingsNotificationsExceptionsScope\.$scope") {
        throw "The settings page no longer routes the $scope exception scope."
    }
    if ($viewModel -notmatch "case SettingsNotificationsExceptionsScope\.$scope") {
        throw "The exceptions view model no longer maps the $scope scope."
    }
}
$navStart = $navigation.IndexOf('await dataContext.OnNavigatedToAsync(parameter, mode, pageState);', [StringComparison]::Ordinal)
$bindingsIndex = $navigation.IndexOf('XamlUtils.UpdateBindings(page)', [StringComparison]::Ordinal)
if ($navStart -lt 0 -or $bindingsIndex -lt $navStart) {
    throw 'The runtime navigation service no longer initializes the scoped collection before refreshing XAML bindings.'
}

if ($viewModel -notmatch 'ItemsCollection : MvxObservableCollection<Chat>, ISupportIncrementalLoading' -or
    $viewModel -notmatch 'new GetChatNotificationSettingsExceptions\(_scope, false\)' -or
    $viewModel -notmatch 'foreach \(var id in chats\.ChatIds\)[\s\S]*?Add\(chat\)' -or
    $viewModel -match 'chats\.ChatIds\.(?:OrderBy|Sort|Reverse)') {
    throw 'The exceptions list lost incremental loading or server-returned per-chat exception order.'
}

if ($code -notmatch 'ViewModel\.NavigationService\.NavigateToChat\(chat\)' -or
    $code -notmatch 'cell\.UpdateNotificationException\(ViewModel\.ProtoService, args\.InRecycleQueue \? null : args\.Item as Chat\)' -or
    $code -notmatch 'args\.Handled = true' -or
    $code -notmatch 'List\.ContainerFromItem\(chat\)' -or
    $code -notmatch 'UpdateNotificationException\(ViewModel\.ProtoService, chat\)') {
    throw 'Chat navigation or recycled/file-update cell lifecycle changed.'
}

foreach ($parentContract in @(
    'Content="{CustomResource NotificationsExceptions}"',
    'Click="{x:Bind ExceptionsExecute}"',
    'Badge="{x:Bind ExceptionsCount, Mode=OneWay}"',
    'Content="{CustomResource Sound}"')) {
    if (-not $settingsPage.Contains($parentContract)) { throw "Notification settings lost '$parentContract'." }
}
if ($settingsVm -notmatch 'new GetChatNotificationSettingsExceptions\(GetScope\(\), false\)' -or
    $settingsVm -notmatch 'ExceptionsCount = Locale\.Declension\("Chats", chats\.ChatIds\.Count\)') {
    throw 'The notification settings page no longer computes the exception count from TDLib.'
}

foreach ($captionRule in @(
    'if \(muteFor != 0\) return Label\("NotificationExceptionsAlwaysOff"\)',
    'NotificationExceptionsAlwaysOn',
    'NotificationExceptionsPreviewShow',
    'NotificationExceptionsPreviewHide',
    'NotificationExceptionsSoundCustom')) {
    if ($cell -notmatch $captionRule) { throw "Exception sound/preview caption lost '$captionRule'." }
}

'PASS: notifications exceptions route/scopes, incremental and ordered rows, count/empty state, localized accessibility name, recycled/file updates, chat navigation and sound/preview captions verified statically for API 15063; no notification settings were changed.'
