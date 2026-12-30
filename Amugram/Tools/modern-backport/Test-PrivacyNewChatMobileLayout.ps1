$ErrorActionPreference = 'Stop'
$app = Join-Path $PSScriptRoot '../../Amugram'
$xamlPath = Join-Path $app 'Views/Desktop/DesktopPrivacyNewChatPage.xaml'
$codePath = Join-Path $app 'Views/Desktop/DesktopPrivacyNewChatPage.xaml.cs'
$hubPath = Join-Path $app 'Views/Settings/SettingsPrivacyAndSecurityPage.xaml.cs'
$vmPath = Join-Path $app 'Views/Desktop/DesktopPrivacyNewChatViewModel.cs'
$xamlText = [IO.File]::ReadAllText($xamlPath)
$codeText = [IO.File]::ReadAllText($codePath)
$hubText = [IO.File]::ReadAllText($hubPath)
$vmText = [IO.File]::ReadAllText($vmPath)
try { [xml]$xaml = $xamlText } catch { throw "Invalid XAML: $_" }
if ($xamlText -notmatch 'AmugramMobileCanvasBrush' -or $xamlText -notmatch 'AmugramMobileSurfaceBrush' -or $xamlText -notmatch 'AmugramMobileRowMinimum') { throw 'Mobile canvas, card surface, or touch-sized rows are missing.' }
if ($xamlText -notmatch 'HorizontalScrollMode="Disabled"' -or $xamlText -notmatch 'MaxWidth="640"') { throw 'Phone viewport can scroll horizontally or ignores the compact content width.' }
if ($xamlText -match 'SlideNavigationTransitionInfo[^>]*\bEffect=') { throw 'The navigation transition uses an API added after the 15063 target.' }
if ($xamlText -notmatch 'x:Name="Price"') { throw 'Paid-message price control is missing.' }
if ($xamlText -match 'controls:HeaderedControl|<ItemsPresenter') { throw 'The phone page reintroduced the HeaderedControl/ItemsPresenter layout that fails during first measure on Lumia 640.' }
if ($xamlText -notmatch '<Border[^>]+CornerRadius="\{StaticResource AmugramMobileRadiusCard\}"' -or $xamlText -notmatch 'MaxWidth="640"') { throw 'Mobile card surfaces or bounded content width are missing.' }
if ($xamlText -notmatch 'Command="\{x:Bind ViewModel.SendCommand\}"') { throw 'Save button no longer delegates to the existing SaveCommand.' }
if ($xamlText -notmatch 'Click="PrivacyChoice_Click"' -or $codeText -notmatch 'ViewModel.Enable\(\)') { throw 'Premium capability click gating was removed.' }
if ($xamlText -notmatch '<Button x:Name="AllowAllChoice"' -or $xamlText -notmatch '<Button x:Name="AllowContactsChoice"' -or $xamlText -notmatch '<Button x:Name="DisallowAllChoice"' -or $xamlText -notmatch 'MobileNewChatExceptionButtonStyle') { throw 'The three native mobile privacy choice rows or shared exception styling are missing.' }
if ($xamlText -notmatch 'Background="\{StaticResource AmugramMobileSurfaceBrush\}"' -or $xamlText -notmatch 'MinHeight="\{StaticResource AmugramMobileRowMinimum\}"' -or $codeText -notmatch 'ViewModel.SelectedItem = value') { throw 'Mobile choices must keep their surface, touch-row sizing, and selected-state update path.' }
if ($hubText -notmatch 'DesktopPrivacyNewChatPage') { throw 'Settings Privacy & Security no longer routes to this page.' }
if ($vmText -notmatch 'GetNewChatPrivacySettings' -or $vmText -notmatch 'SetNewChatPrivacySettings' -or $vmText -notmatch 'CanSetNewChatPrivacySettings') { throw 'TDLib fetch/save or Premium capability guard changed.' }
foreach ($language in @('en','ru')) {
    $path=Join-Path $app "Strings/$language/Additional.resw"
    try { [xml]$resources=[IO.File]::ReadAllText($path) } catch { throw "$language Additional.resw is invalid XML: $_" }
    foreach($key in @('DesktopPrivacyMessages','DesktopPrivacyMessagesTitle','DesktopPrivacyMessagesContactsAndPremium','DesktopPrivateMessagesChargePrice','DesktopPrivateMessagesPriceHeader','DesktopPrivateMessagesExceptionsHeader','DesktopPrivateMessagesExceptionsInfo')) {
        $node=$resources.SelectSingleNode("/root/data[@name='$key']/value")
        if ($language -eq 'en' -and ($null -eq $node -or [string]::IsNullOrWhiteSpace($node.InnerText))) { throw "English fallback resource $key is missing." }
        if ($null -ne $node -and [string]::IsNullOrWhiteSpace($node.InnerText)) { throw "$language override $key is empty." }
    }
}
Write-Output 'PASS: new-chat privacy route keeps TDLib/Premium/SaveCommand behavior and uses bounded, scroll-safe mobile card layout; Desktop resources resolve through Additional.resw with valid RU overrides/fallback.'
