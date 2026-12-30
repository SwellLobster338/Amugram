$ErrorActionPreference = 'Stop'
[xml]$doc = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Views/Settings/SettingsDataAndStoragePage.xaml')
$label = $doc.SelectSingleNode('//*[local-name()="TextBlock" and @Text="{CustomResource Loading}"]')
if (!$label -or $label.GetAttribute('TextWrapping') -ne 'Wrap' -or !$label.GetAttribute('MaxWidth')) {
    throw 'Loading label must wrap within the mobile card'
}
Write-Output 'Data settings loading layout passed'
