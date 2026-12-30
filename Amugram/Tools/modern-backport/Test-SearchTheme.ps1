$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
[xml]$generic = Get-Content -Raw (Join-Path $root 'Themes/Generic.xaml')
[xml]$forum = Get-Content -Raw (Join-Path $root 'Views/ForumTopicsPage.xaml')
$style = $generic.SelectSingleNode('//*[local-name()="Style" and @TargetType="local:SearchTextBox"]')
if (!$style) { throw 'SearchTextBox style missing' }
foreach ($brush in @('PageBackgroundDarkBrush','PageHeaderForegroundBrush','TelegramSeparatorMediumBrush')) {
    if (!$style.OuterXml.Contains("{ThemeResource $brush}")) { throw "Missing $brush" }
    if (!$forum.OuterXml.Contains("{ThemeResource $brush}")) { throw "Missing forum $brush" }
}
if ($style.SelectSingleNode('.//*[@Storyboard.TargetProperty="RequestedTheme"]')) { throw 'Search forces a theme' }
foreach ($state in @('Normal','PointerOver','Focused','Disabled')) {
    if (!$style.SelectSingleNode(".//*[local-name()='VisualState' and @*[local-name()='Name']='$state']")) { throw "Missing state $state" }
}
Write-Output 'Search theme checks passed'
