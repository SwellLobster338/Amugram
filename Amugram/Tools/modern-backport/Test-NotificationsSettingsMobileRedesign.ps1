$ErrorActionPreference = 'Stop'

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

$cursor = (Get-Item -LiteralPath $PSScriptRoot).FullName
$appRoot = $null
for ($depth = 0; $depth -lt 8 -and $null -eq $appRoot; $depth++) {
    $directProject = Join-Path $cursor 'Amugram.csproj'
    $nestedProject = Join-Path $cursor 'Amugram/Amugram.csproj'
    if (Test-Path -LiteralPath $directProject) {
        $appRoot = $cursor
    }
    elseif (Test-Path -LiteralPath $nestedProject) {
        $appRoot = Join-Path $cursor 'Amugram'
    }
    else {
        $parent = Split-Path -Parent $cursor
        if ([string]::IsNullOrWhiteSpace($parent) -or $parent -eq $cursor) { break }
        $cursor = $parent
    }
}
Require ($null -ne $appRoot) 'Could not locate the Amugram app project from the test script path.'

$pagePath = Join-Path $appRoot 'Views/Settings/SettingsNotificationsPage.xaml'
$codePath = Join-Path $appRoot 'Views/Settings/SettingsNotificationsPage.xaml.cs'
$viewModelPath = Join-Path $appRoot 'ViewModels/Settings/SettingsNotificationsViewModel.cs'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$appXamlPath = Join-Path $appRoot 'App.xaml'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'
foreach ($path in @($pagePath, $codePath, $viewModelPath, $projectPath, $appXamlPath, $tokensPath)) {
    Require (Test-Path -LiteralPath $path) "Missing notification-settings source: $path"
}

$pageText = [IO.File]::ReadAllText((Resolve-Path $pagePath))
$codeText = [IO.File]::ReadAllText((Resolve-Path $codePath))
$viewModelText = [IO.File]::ReadAllText((Resolve-Path $viewModelPath))
$projectText = [IO.File]::ReadAllText((Resolve-Path $projectPath))
$appText = [IO.File]::ReadAllText((Resolve-Path $appXamlPath))
$tokensText = [IO.File]::ReadAllText((Resolve-Path $tokensPath))
try { [xml]$page = $pageText }
catch { throw "SettingsNotificationsPage.xaml is not valid XML: $_" }

Require ($page.DocumentElement.LocalName -eq 'HostedPage' -and
    $page.DocumentElement.GetAttribute('x:Class') -eq 'Amugram.Views.Settings.SettingsNotificationsPage') 'The notifications screen must remain on the existing HostedPage route.'
Require ($pageText -notmatch 'Microsoft\.UI\.Xaml|muxc:|TextLineBounds=') 'The phone screen must remain compatible with native UWP and the Windows 10 Mobile 15063 target.'
Require ($projectText.Contains('<Page Include="Views\Settings\SettingsNotificationsPage.xaml">') -and
    $codeText.Contains('class SettingsNotificationsPage : HostedPage') -and
    $codeText.Contains('TLContainer.Current.Resolve<SettingsNotificationsViewModel>()')) 'The existing notification screen registration or view-model activation changed.'

$ns = New-Object System.Xml.XmlNamespaceManager($page.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$scroll = $page.SelectSingleNode("//*[@x:Name='ScrollingHost' and local-name()='ScrollViewer']", $ns)
Require ($null -ne $scroll -and
    $scroll.GetAttribute('HorizontalScrollMode') -eq 'Disabled' -and
    $scroll.GetAttribute('VerticalScrollMode') -eq 'Auto' -and
    $scroll.GetAttribute('AutomationProperties.Name') -eq '{CustomResource NotificationsAndSounds}' -and
    $scroll.GetAttribute('AutomationProperties.LandmarkType') -eq 'Main') 'The page must scroll vertically, avoid sideways drift, and expose an accessible main landmark.'
Require ($pageText.Contains('Background="{StaticResource AmugramMobileCanvasBrush}"') -and
    $pageText.Contains('ApplicationPageBackgroundThemeBrush" ResourceKey="AmugramMobileSurfaceBrush"') -and
    $pageText.Contains('AmugramMobileRadiusCard') -and
    $pageText.Contains('AmugramMobileSeparatorBrush')) 'The redesigned groups must retain the shared canvas, surface, radius and separator tokens.'
Require ($appText.Contains('Themes/AmugramMobileTokens.xaml')) 'App.xaml must continue to merge the shared mobile token dictionary.'

$headers = @([regex]::Matches($pageText, 'Header="\{CustomResource ([A-Za-z0-9_.]+)\}"') | ForEach-Object { $_.Groups[1].Value })
$expectedOrder = @('ShowNotificationsFor', 'InAppNotifications', 'Events', 'BadgeNumber')
$headerCursor = 0
foreach ($header in $headers) {
    if ($headerCursor -lt $expectedOrder.Count -and $header -eq $expectedOrder[$headerCursor]) { $headerCursor++ }
}
Require ($headerCursor -eq $expectedOrder.Count) 'Mobile groups must place account delivery, in-app behavior, events, and badge controls in a clear top-to-bottom order after the chat scopes.'
Require ($pageText.IndexOf('ViewModel.Scopes', [StringComparison]::Ordinal) -lt
    $pageText.IndexOf('Header="{CustomResource InAppNotifications}"', [StringComparison]::Ordinal) -and
    $pageText.IndexOf('Header="{CustomResource BadgeNumber}"', [StringComparison]::Ordinal) -lt
    $pageText.IndexOf('ViewModel.ResetCommand', [StringComparison]::Ordinal)) 'Phone-first order must keep chat scopes and core alerts above secondary background and reset controls.'

$rowMinimumCount = ([regex]::Matches($pageText, 'MinHeight="\{StaticResource AmugramMobileRowMinimum\}"')).Count
Require ($rowMinimumCount -ge 13) 'Every interactive notification preference must keep the mobile minimum row height.'
Require (([regex]::Matches($pageText, 'AutomationProperties\.Name=')).Count -ge 14) 'Interactive choices and scope groups must expose explicit accessible names.'
Require ($pageText.Contains('AutomationProperties.Name="{x:Bind Title}"') -and
    $pageText.Contains('AutomationProperties.Name="{CustomResource NotificationsExceptions}"') -and
    $pageText.Contains('IsHitTestVisible="False"')) 'Scope labels, exception actions and decorative dividers must remain accessible and avoid intercepting touch input.'

$requiredBindings = @(
    'ViewModel.IsAllAccountsNotifications', 'ViewModel.Scopes',
    'x:Bind Alert, Mode=TwoWay', 'x:Bind Preview, Mode=TwoWay', 'x:Bind IsEditable, Mode=OneWay',
    'x:Bind SendExecute', 'x:Bind ExceptionsExecute', 'x:Bind ExceptionsCount, Mode=OneWay',
    'ViewModel.InAppSounds', 'ViewModel.InAppVibrate', 'ViewModel.InAppPreview',
    'ViewModel.IsVibrationAvailable, Mode=OneWay', 'ViewModel.IsContactEnabled', 'ViewModel.IsPinnedEnabled',
    'ViewModel.IncludeMutedChats', 'ViewModel.CountUnreadMessages', 'ViewModel.ResetCommand'
)
foreach ($binding in $requiredBindings) {
    Require ($pageText.Contains($binding)) "Missing existing notification setting binding: $binding"
}
Require (([regex]::Matches($pageText, 'Click="\{x:Bind SendExecute\}"')).Count -eq 2) 'Alert and preview must keep their existing shared save action.'
Require ($pageText.Contains('Click="{x:Bind ExceptionsExecute}"') -and
    $viewModelText.Contains('SettingsNotificationsExceptionsPage') -and
    $viewModelText.Contains('SettingsNotificationsExceptionsScope.PrivateChats') -and
    $viewModelText.Contains('SettingsNotificationsExceptionsScope.GroupChats') -and
    $viewModelText.Contains('SettingsNotificationsExceptionsScope.ChannelChats')) 'Each notification scope must retain its exception route.'
Require ($pageText.Contains('Content="{CustomResource Sound}"') -and
    $pageText.Contains('Badge="{CustomResource SoundDefault}"') -and
    $pageText.Contains('IsEnabled="False"')) 'The existing disabled default-sound row must stay visible; this mobile page has no custom-sound picker action to replace.'
Require ($pageText.Contains('Command="{x:Bind ViewModel.ResetCommand}"') -and
    $viewModelText.Contains('ResetAllNotificationSettings')) 'Reset must remain on the existing explicit confirmation and reset command.'
foreach ($scope in @('NotificationSettingsScopePrivateChats', 'NotificationSettingsScopeGroupChats', 'NotificationSettingsScopeChannelChats')) {
    Require ($viewModelText.Contains($scope)) "Missing notification type selector: $scope"
}

$tokenKeys = @([regex]::Matches($tokensText, 'x:Key="(AmugramMobile[A-Za-z0-9_]+)"') | ForEach-Object { $_.Groups[1].Value })
$usedTokens = @([regex]::Matches($pageText, '\{StaticResource\s+(AmugramMobile[A-Za-z0-9_]+)\}') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
foreach ($token in $usedTokens) { Require ($token -in $tokenKeys) "Undefined mobile token: $token" }

$resourceKeys = @(
    'AllAccounts', 'Alert', 'BadgeNumber', 'BadgeNumberMutedChats', 'BadgeNumberUnread', 'ContactJoined', 'Events',
    'InAppNotifications', 'InAppPreview', 'InAppSounds', 'InAppVibrate',
    'MessagePreview', 'NotificationsAndSounds', 'NotificationsExceptions',
    'NotificationsForChannels', 'NotificationsForGroups', 'NotificationsForPrivateChats', 'PinnedMessages',
    'ResetAllNotifications', 'ShowNotificationsFor', 'ShowNotificationsForInfo', 'Sound', 'SoundDefault', 'UndoAllCustom'
)
foreach ($culture in @('en', 'ru')) {
    $resourcePath = Join-Path $appRoot "Strings/$culture/Resources.resw"
    try { [xml]$resources = [IO.File]::ReadAllText((Resolve-Path $resourcePath)) }
    catch { throw "Invalid $culture notification resource file: $_" }
    $keys = @($resources.root.data | ForEach-Object { $_.name })
    foreach ($key in $resourceKeys) { Require ($key -in $keys) "Missing $culture resource '$key'." }
}

[xml]$project = $projectText
$minimum = $project.Project.PropertyGroup.TargetPlatformMinVersion | Select-Object -First 1
Require ($minimum -eq '10.0.15063.0') "Unexpected minimum Windows version: $minimum"

Write-Output 'PASS: notifications mobile groups, touch/accessibility, bindings and exception routes, resources/tokens, and Windows 10 Mobile 15063 preflight. Source-only; no settings changed.'
