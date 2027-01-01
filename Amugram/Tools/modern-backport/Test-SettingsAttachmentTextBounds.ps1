$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
[xml]$settings = Get-Content (Join-Path $root 'Views/Settings/SettingsNotificationsPage.xaml') -Raw
[xml]$attachment = Get-Content (Join-Path $root 'Controls/AttachPickerFlyout.xaml') -Raw
$style = $settings.SelectSingleNode("//*[local-name()='Style' and @*[local-name()='Key']='NotificationCheckBoxStyle']")
if (!$style -or !$style.SelectSingleNode(".//*[local-name()='TextBlock' and @TextWrapping='Wrap']")) {
    throw 'Notification labels must wrap within their available column.'
}
$checks = $settings.SelectNodes("//*[local-name()='CheckBox' and @Style='{StaticResource NotificationCheckBoxStyle}']")
if ($checks.Count -ne 5) { throw 'Expected five wrapping notification checkboxes.' }
$camera = $attachment.SelectSingleNode("//*[local-name()='Grid' and @*[local-name()='Name']='ButtonCamera']")
$label = $camera.SelectSingleNode("./*[local-name()='TextBlock']")
if (!$label -or $label.MaxHeight -ne '32' -or $label.TextTrimming -ne 'CharacterEllipsis') {
    throw 'Camera label must not overlap the icon when translated text is long.'
}
'Settings and attachment text bounds PASS'