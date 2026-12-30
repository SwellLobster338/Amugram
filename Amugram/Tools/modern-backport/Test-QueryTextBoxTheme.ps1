$ErrorActionPreference = 'Stop'
[xml]$doc = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Common/CommonStyles.xaml')
$style = $doc.SelectSingleNode('//*[local-name()="Style" and @*[local-name()="Key"]="QueryTextBoxStyle"]')
if (!$style) { throw 'Query style missing' }
foreach ($brush in @('PageBackgroundDarkBrush','PageHeaderForegroundBrush','TelegramSeparatorMediumBrush')) {
    if (!$style.OuterXml.Contains("{ThemeResource $brush}")) { throw "Missing $brush" }
}
if ($style.SelectSingleNode('.//*[@Storyboard.TargetProperty="RequestedTheme"]')) { throw 'Query forces a theme' }
foreach ($state in @('Normal','PointerOver','Focused','Disabled')) {
    if (!$style.SelectSingleNode(".//*[local-name()='VisualState' and @*[local-name()='Name']='$state']")) { throw "Missing state $state" }
}
Write-Output 'Query style theme checks passed'
