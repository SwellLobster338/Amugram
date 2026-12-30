#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$code = Get-Content (Join-Path $root 'Views/MiniAppPage.cs') -Raw
$xaml = Get-Content (Join-Path $root 'Views/MiniAppPage.xaml') -Raw
[xml]$xml = $xaml
foreach ($key in @('MiniAppHeaderStyle','MiniAppTitleStyle','MiniAppRefreshStyle')) {
    if (!$xaml.Contains('x:Key="' + $key + '"') -or !$code.Contains('Resources["' + $key + '"]')) { throw "Missing style $key" }
}
if (!$xaml.Contains('{ThemeResource PageHeaderForegroundBrush}') -or !$code.Contains('_miniAppRefreshIcon?.ClearValue(IconElement.ForegroundProperty)') -or !$code.Contains('_miniAppRefreshIcon.Foreground = brush')) { throw 'Refresh icon does not track theme and explicit header color.' }
foreach ($language in @('en','ru')) {
    [xml]$strings = Get-Content (Join-Path $root "Strings/$language/Additional.resw") -Raw
    if (!($strings.root.data | Where-Object name -EQ 'MiniAppResetChanges')) { throw "Missing reset translation $language" }
}
if (!$code.Contains('Additional.MiniAppResetChanges')) { throw 'Reset label must use client locale.' }
Write-Output 'PASS: Mini App header follows theme and close prompt follows client locale.'
