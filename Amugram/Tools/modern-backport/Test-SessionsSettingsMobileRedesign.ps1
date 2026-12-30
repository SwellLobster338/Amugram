$ErrorActionPreference = 'Stop'

# Keep the prior page, token, resource, virtualization and route contracts green.
& (Join-Path $PSScriptRoot 'Test-SettingsSessionsMobileLayout.ps1')

$app = Join-Path $PSScriptRoot '../../Amugram'
$pagePath = Join-Path $app 'Views/Settings/SettingsSessionsPage.xaml'
$codePath = Join-Path $app 'Views/Settings/SettingsSessionsPage.xaml.cs'
$viewModelPath = Join-Path $app 'ViewModels/Settings/SettingsSessionsViewModel.cs'

$page = [IO.File]::ReadAllText((Resolve-Path $pagePath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
$viewModel = [IO.File]::ReadAllText((Resolve-Path $viewModelPath))

try { [xml]$xml = $page }
catch { throw "SettingsSessionsPage.xaml is not valid XML: $_" }

if ($xml.DocumentElement.LocalName -ne 'HostedPage' -or $page -match 'Microsoft\.UI\.Xaml|muxc:') {
    throw 'The sessions page must keep its native UWP page root and W10M-compatible controls.'
}

$titleIndex = $page.IndexOf('Text="{Binding Key.Title}"', [StringComparison]::Ordinal)
$footerIndex = $page.IndexOf('Text="{Binding Key.Footer}"', [StringComparison]::Ordinal)
if ($titleIndex -lt 0 -or $footerIndex -lt 0 -or $titleIndex -gt $footerIndex) {
    throw 'Each remote-session group needs its heading before the supporting explanation.'
}
if ($page -notmatch 'Text="\{Binding Key\.Title\}"[\s\S]*?AmugramMobileSectionTextStyle[\s\S]*?TextWrapping="Wrap"' -or
    $page -notmatch 'Text="\{Binding Key\.Footer\}"[\s\S]*?AmugramMobileSecondaryTextStyle[\s\S]*?TextWrapping="Wrap"') {
    throw 'Group title and supporting text must retain distinct, localized phone-readable styles.'
}

# Preserve the actual SessionCell as the recycled list template root. The page
# code-behind updates that root during virtualization and opens session details.
if ($page -notmatch '<ListView\.ItemTemplate>\s*<DataTemplate>\s*<cells:SessionCell\s*/>\s*</DataTemplate>\s*</ListView\.ItemTemplate>') {
    throw 'Remote-device rows must keep SessionCell as the recycled template root.'
}
if ($code -notmatch 'cell\.UpdateSession\(args\.Item as Session\)' -or
    $code -notmatch 'ViewModel\.TerminateCommand\.Execute\(e\.ClickedItem\)' -or
    $viewModel -notmatch 'new DesktopSessionPopup\(session\)' -or
    $viewModel -notmatch 'popup\.ShowQueuedAsync\(\)') {
    throw 'The recycled session detail/termination route was changed.'
}

if ($page -notmatch 'Session="\{x:Bind ViewModel\.Current, Mode=OneWay\}"' -or
    $code -notmatch 'ViewModel\.TerminateCommand\.Execute\(ViewModel\.Current\)') {
    throw 'The dedicated current-session section and its detail action are no longer connected.'
}
if ($page -notmatch 'Command="\{x:Bind ViewModel\.TerminateOthersCommand\}"' -or
    $viewModel -notmatch 'Strings\.Resources\.AreYouSureSessions' -or
    $viewModel -notmatch 'ContentDialogResult\.Primary' -or
    $viewModel -notmatch 'new TerminateAllOtherSessions\(\)') {
    throw 'Terminate-all must remain behind its existing confirmation.'
}
if ($viewModel -notmatch 'Strings\.Resources\.TerminateSessionQuestion' -or
    $viewModel -notmatch 'new TerminateSession\(session\.Id\)' -or
    $viewModel -notmatch 'ShowSessionErrorAsync') {
    throw 'Individual session termination and error alert flows changed.'
}

if ($page -notmatch 'x:Name="SessionTtlOptionsPanel"' -or
    $code -notmatch 'ViewModel\.SessionTtlOptions\.Count' -or
    $code -notmatch 'ViewModel\.SessionTtl = index' -or
    $code -notmatch 'option\.IsEnabled = ViewModel\.IsTtlEnabled' -or
    $viewModel -notmatch 'new SetInactiveSessionTtl\(_ttlDays\[index\]\)') {
    throw 'The inactive-session TTL selector lost its localized values or guarded save route.'
}

'PASS: session group hierarchy, SessionCell recycling/detail flow, current and remote device sections, confirmation/alert routes, TTL selector and API 15063 source contracts verified statically; no account or session operation was executed.'
