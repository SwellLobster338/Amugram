$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$pagePath = Join-Path $app 'Views/Settings/SettingsSessionsPage.xaml'
$codePath = Join-Path $app 'Views/Settings/SettingsSessionsPage.xaml.cs'
$viewModelPath = Join-Path $app 'ViewModels/Settings/SettingsSessionsViewModel.cs'
$popupPath = Join-Path $app 'Views/Desktop/DesktopSessionPopup.xaml'
$popupCodePath = Join-Path $app 'Views/Desktop/DesktopSessionPopup.xaml.cs'
$projectPath = Join-Path $app 'Amugram.csproj'
$tokensPath = Join-Path $app 'Themes/AmugramMobileTokens.xaml'
$appXamlPath = Join-Path $app 'App.xaml'
$genericPath = Join-Path $app 'Themes/Generic.xaml'
$stringsRoot = Join-Path $app 'Strings'

$page = [IO.File]::ReadAllText((Resolve-Path $pagePath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
$viewModel = [IO.File]::ReadAllText((Resolve-Path $viewModelPath))
$popup = [IO.File]::ReadAllText((Resolve-Path $popupPath))
$popupCode = [IO.File]::ReadAllText((Resolve-Path $popupCodePath))
$project = [IO.File]::ReadAllText((Resolve-Path $projectPath))
$tokens = [IO.File]::ReadAllText((Resolve-Path $tokensPath))
$appXaml = [IO.File]::ReadAllText((Resolve-Path $appXamlPath))
$generic = [IO.File]::ReadAllText((Resolve-Path $genericPath))

try { [xml]$xml = $page }
catch { throw "SettingsSessionsPage.xaml is not valid XML: $_" }

if ($xml.DocumentElement.LocalName -ne 'HostedPage') { throw 'Sessions page no longer uses the mobile HostedPage/back navigation.' }
if ($page -match 'Microsoft\.UI\.Xaml|muxc:') { throw 'Sessions page introduced a WinUI-only dependency.' }
if ($page -notmatch 'ScrollViewer\.HorizontalScrollMode="Disabled"') { throw 'The session list may drift horizontally on the portrait phone.' }
if ($page -notmatch 'AutomationProperties\.Name="\{CustomResource Desktop\.Devices\}"') { throw 'The session list lacks an accessible group name.' }
if ($page -notmatch 'AutomationProperties\.Name="\{CustomResource Desktop\.CurrentSession\}"') { throw 'The current-session action lacks an accessible label.' }
if ($page -notmatch 'AutomationProperties\.Name="\{CustomResource Desktop\.IfInactiveFor\}"') { throw 'The inactive-session TTL selector lacks an accessible label.' }
if ($page -match '<ComboBox' -or $page -match '<controls:DesktopSettingsButton Content="\{CustomResource Desktop\.IfInactiveFor\}"') { throw 'The inactive-session TTL selector still uses the platform dropdown/badge layout.' }
if ($page -notmatch '<TextBlock Text="\{CustomResource Desktop\.IfInactiveFor\}"[\s\S]*?AmugramMobileBodyTextStyle[\s\S]*?/>[\s\S]*?<StackPanel x:Name="SessionTtlOptionsPanel"') { throw 'The inactive-session TTL choices must appear as a localized, touchable phone radio list.' }

foreach ($contract in @(
    'IsSourceGrouped="True"',
    'ContainerContentChanging="OnContainerContentChanging"',
    'ItemClick="ListView_ItemClick"',
    '<ItemsStackPanel AreStickyGroupHeadersEnabled="False" />',
    'Session="{x:Bind ViewModel.Current, Mode=OneWay}"',
    'Command="{x:Bind ViewModel.TerminateOthersCommand}"')) {
    if (-not $page.Contains($contract)) { throw "Sessions page lost source contract: $contract" }
}

foreach ($contract in @(
    'ViewModel.SessionTtlOptions.Count',
    'GroupName = "SessionTtl"',
    'option.Checked += SessionTtlOption_Checked',
    'new Windows.UI.Xaml.Shapes.Rectangle',
    'AmugramMobileSeparatorBrush',
    'SessionTtlOptionsPanel.Children.Add(option)',
    'IsEnabled = ViewModel.IsTtlEnabled',
    'ViewModel.SessionTtl = index',
    'ViewModel.TerminateCommand.Execute(e.ClickedItem)',
    'cell.UpdateSession(args.Item as Session)',
    'args.InRecycleQueue',
    'new CornerRadius(first ? 8 : 0, first ? 8 : 0, last ? 8 : 0, last ? 8 : 0)')) {
    if (-not $code.Contains($contract)) { throw "Session row lifecycle/routing changed: $contract" }
}

try { [xml]$popupXml = $popup }
catch { throw "Session details popup XAML is not valid XML: $_" }
if ($popup -match 'Microsoft\.UI\.Xaml|muxc:|TextLineBounds=') { throw 'Session popup introduced a XAML API newer than Windows 10 build 15063.' }
foreach ($contract in @(
    'MaxWidth="392"',
    'Width="64"',
    'TextWrapping="Wrap"',
    'MinHeight="48"',
    'AmugramMobileCanvasBrush',
    'AutomationProperties.Name="{CustomResource Desktop.AcceptCalls}"',
    'AutomationProperties.Name="{CustomResource Desktop.AcceptSecretChats}"')) {
    if (-not $popup.Contains($contract)) { throw "Mobile session popup layout/accessibility contract missing: $contract" }
}
$definedResources = $tokens + $appXaml + $generic
foreach ($resource in [regex]::Matches($popup, '\{StaticResource ([A-Za-z0-9_]+)\}') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique) {
    if ($definedResources -notmatch "x:Key=`"$([regex]::Escape($resource))`"") {
        throw "Session popup references missing StaticResource '$resource'."
    }
}
if (-not $popupCode.Contains('PrimaryButtonText = session.IsCurrent ? string.Empty : Label("Terminate");') -or
    -not $viewModel.Contains('if (session.IsCurrent) return;') -or
    -not $viewModel.Contains('TerminateSessionQuestion')) {
    throw 'Current sessions must not expose termination; other sessions must retain an explicit confirmed termination path.'
}

foreach ($contract in @(
    'new GetActiveSessions()',
    'new TerminateSession(session.Id)',
    'new TerminateAllOtherSessions()',
    'new SetInactiveSessionTtl(_ttlDays[index])',
    'ShowQueuedAsync()')) {
    if (-not $viewModel.Contains($contract)) { throw "Existing session action/confirmation contract changed: $contract" }
}

foreach ($token in [regex]::Matches($page, '\{StaticResource (AmugramMobile[A-Za-z0-9]+)\}') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique) {
    if ($tokens -notmatch "x:Key=`"$token`"") { throw "Mobile token '$token' is not defined." }
}

foreach ($language in @('en', 'ru')) {
    $resourcePath = Join-Path $stringsRoot "$language/Resources.resw"
    $additionalPath = Join-Path $stringsRoot "$language/Additional.resw"
    if (-not (Test-Path $resourcePath) -or -not (Test-Path $additionalPath)) { throw "Missing $language resource catalogs." }
    [xml]$resw = [IO.File]::ReadAllText((Resolve-Path $resourcePath))
    [xml]$additional = [IO.File]::ReadAllText((Resolve-Path $additionalPath))
    foreach ($key in @('Devices', 'CurrentSession')) {
        if ($null -eq $resw.SelectSingleNode("/root/data[@name='$key']")) { throw "$language resource key '$key' is missing." }
    }
    if ($null -eq $additional.SelectSingleNode("/root/data[@name='DesktopIfInactiveFor']")) { throw "$language DesktopIfInactiveFor fallback is missing." }
}

if ([regex]::Matches($project, '<Page Include="Views\\Settings\\SettingsSessionsPage\.xaml"').Count -ne 1) { throw 'Sessions page must be included exactly once as a Page.' }
if ([regex]::Matches($project, '<Compile Include="Views\\Settings\\SettingsSessionsPage\.xaml\.cs"').Count -ne 1) { throw 'Sessions code-behind must be included exactly once as Compile.' }

'PASS: SettingsSessions XAML/resource/token/API-compatible source contracts, accessible labels, portrait scroll, current/bulk/TTL bindings, recycled rows and existing confirmation routes.'
