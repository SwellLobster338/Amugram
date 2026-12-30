#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$x = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml') -Raw
$c = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs') -Raw
[xml]$doc = $x
$header = $doc.SelectSingleNode("//*[@*[local-name()='Name']='PageHeader']")
if (!$header -or $header.LocalName -ne 'Grid') { throw 'Header must render directly in the page.' }
$logo = $doc.SelectSingleNode("//*[@*[local-name()='Name']='ClientLogo']")
if (!$logo -or $logo.SelectNodes(".//*[local-name()='Path']").Count -lt 5) { throw 'Wave paths missing.' }
if ($c -notmatch 'landscape && visibility == Visibility.Visible \? 48' -or
    $c -notmatch 'SetHomePaneToggleVisibility\(EvalutatePaneToggleButtonVisibility\(\)\)' -or
    $c -notmatch 'CurrentPageType == typeof\(MiniAppPage\)') { throw 'Toggle-aware header spacing missing.' }
Write-Output 'PASS: direct header rendering, wave geometry and toggle-aware spacing.'
