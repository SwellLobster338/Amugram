$ErrorActionPreference = 'Stop'

$app = Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')
$privacyXamlPath = Join-Path $app 'Views/Settings/SettingsPrivacyAndSecurityPage.xaml'
$privacyCodePath = Join-Path $app 'Views/Settings/SettingsPrivacyAndSecurityPage.xaml.cs'
$privacyVmPath = Join-Path $app 'ViewModels/Settings/SettingsPrivacyAndSecurityViewModel.cs'
$hubXamlPath = Join-Path $app 'Views/SettingsPage.xaml'
$hubCodePath = Join-Path $app 'Views/SettingsPage.xaml.cs'
$commonStylesPath = Join-Path $app 'Common/CommonStyles.xaml'
$settingsButtonCodePath = Join-Path $app 'Controls/DesktopSettingsButton.cs'

$privacyXamlText = [IO.File]::ReadAllText($privacyXamlPath)
$privacyCodeText = [IO.File]::ReadAllText($privacyCodePath)
$privacyVmText = [IO.File]::ReadAllText($privacyVmPath)
$hubXamlText = [IO.File]::ReadAllText($hubXamlPath)
$hubCodeText = [IO.File]::ReadAllText($hubCodePath)
$commonStylesText = [IO.File]::ReadAllText($commonStylesPath)
$settingsButtonCodeText = [IO.File]::ReadAllText($settingsButtonCodePath)
[xml]$privacyXaml = $privacyXamlText
[xml]$hubXaml = $hubXamlText

if ($privacyXamlText -match 'Content="\{CustomResource Devices\}"|Click="Sessions_Click"|ActiveSessions') { throw 'Device sessions remain duplicated in Privacy & Security.' }
if ($privacyCodeText -match '\bSessions_Click' -or $privacyVmText -match 'GetActiveSessions|ActiveSessions') { throw 'Privacy & Security still fetches session data after removing its duplicate route.' }
if ($hubXamlText -notmatch 'Content="\{CustomResource Desktop\.Devices\}"' -or $hubXamlText -notmatch 'Click="Devices_Click"') { throw 'The main Settings device route is missing.' }
if ($hubCodeText -notmatch 'Devices_Click[\s\S]*?Navigate\(typeof\(SettingsSessionsPage\)\)') { throw 'The main Settings device row no longer opens the sessions page.' }
$changePhoneRow = $hubXaml.SelectSingleNode("//*[local-name()='DesktopSettingsButton' and @*[local-name()='Name']='ChangePhoneNumberButton']")
if ($null -eq $changePhoneRow -or
    $changePhoneRow.GetAttribute('Style') -ne '{StaticResource SettingsHubRowStyle}' -or
    [string]::IsNullOrWhiteSpace($changePhoneRow.GetAttribute('Glyph')) -or
    $changePhoneRow.GetAttribute('Content') -ne '{CustomResource ChangePhoneNumber}' -or
    $changePhoneRow.GetAttribute('Click') -ne 'Phone_Click') {
    throw 'The Change Phone Number row must use the shared DesktopSettingsButton template and label column.'
}
if ($commonStylesText -notmatch '<FontIcon x:Name="GlyphPresenter"[\s\S]{0,400}Glyph="\{TemplateBinding Glyph\}"' -or
    $settingsButtonCodeText -notmatch 'SetVisibility\("GlyphPresenter"') { throw 'The shared settings row template does not render DesktopSettingsButton glyph icons.' }
if ($hubCodeText -notmatch 'EmojiStatusButton\.Visibility\s*=\s*user\.IsPremium\s*\|\|\s*statusEmojiId\s*!=\s*0') { throw 'The emoji-status star is not gated by Premium or an existing status.' }

Write-Output 'PASS: device sessions appear only on the main Settings hub; privacy page no longer queries session count; phone-number row aligns with peer rows; free accounts do not get the empty emoji-status star.'
