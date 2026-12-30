$ErrorActionPreference = 'Stop'
[xml]$doc = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Views/SettingsPage.xaml')
$row = $doc.SelectSingleNode('//*[local-name()="TextBlock" and @Text="{Binding}"]')
$title = $doc.SelectSingleNode('//*[local-name()="RichTextBlock" and @*[local-name()="Name"]="Title"]')
foreach ($element in @($row, $title)) {
    if (!$element -or $element.GetAttribute('Foreground') -ne '{ThemeResource PageHeaderForegroundBrush}') {
        throw 'Settings text must use the live theme foreground'
    }
}
Write-Output 'Settings text contrast checks passed'
