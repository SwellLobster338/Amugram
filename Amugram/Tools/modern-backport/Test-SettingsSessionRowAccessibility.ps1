$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$xamlPath = Join-Path $app 'Views/Settings/SettingsSessionsPage.xaml'
$codePath = Join-Path $app 'Views/Settings/SettingsSessionsPage.xaml.cs'
$xaml = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))

try { [xml]$null = $xaml } catch { throw "SettingsSessionsPage XAML is invalid: $_" }
if ($xaml -notmatch 'ContainerContentChanging="OnContainerContentChanging"' -or
    $xaml -notmatch 'ItemClick="ListView_ItemClick"') {
    throw 'The dynamic session label must keep using the existing virtualized item and click routes.'
}
if ($code -notmatch 'AutomationProperties\.SetName\(args\.ItemContainer, GetSessionAutomationName\(accessibleSession\)\)' -or
    $code -notmatch 'cell\.UpdateSession\(args\.Item as Session\)' -or
    $code -notmatch 'var accessibleSession = args\.Item as Session;') {
    throw 'Each realized list row must receive its session label without bypassing recycled-cell updates.'
}

$nameStart = $code.IndexOf('private string GetSessionAutomationName(Session session)', [StringComparison]::Ordinal)
if ($nameStart -lt 0) { throw 'The session accessibility-name builder is missing.' }
$nameEnd = $code.IndexOf("`n        }", $nameStart, [StringComparison]::Ordinal)
if ($nameEnd -lt 0) { throw 'The session accessibility-name builder is incomplete.' }
$nameMethod = $code.Substring($nameStart, $nameEnd - $nameStart)
foreach ($member in @('session.DeviceModel', 'session.ApplicationName', 'session.ApplicationVersion', 'session.Location')) {
    if ($nameMethod -notmatch [regex]::Escape($member)) { throw "Accessible session label omits $member." }
}
if ($nameMethod -notmatch 'Strings\.Resources\.Online' -or
    $nameMethod -notmatch 'BindConvert\.Current\.DateExtended\(session\.LastActiveDate\)' -or
    $nameMethod -notmatch 'Where\(value => !string\.IsNullOrWhiteSpace\(value\)\)') {
    throw 'Accessible session label must expose localized activity and skip missing details.'
}
if ($nameMethod -match 'Terminate|SendAsync|ProtoService') {
    throw 'Building an accessibility label must not request or terminate any session.'
}

Write-Output 'PASS: virtualized active-session rows expose device, app/version, location, and localized activity to UI Automation without changing session actions.'
