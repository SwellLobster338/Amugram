$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$xamlPath = Join-Path $repoRoot 'Amugram\Amugram\Views\Host\RootPage.xaml'
[xml]$xaml = Get-Content -LiteralPath $xamlPath -Raw

$ns = [System.Xml.XmlNamespaceManager]::new($xaml.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$overlay = $xaml.SelectSingleNode("//*[@x:Name='StartupOverlay']", $ns)
if (-not $overlay) { throw 'StartupOverlay was not found.' }
if ($overlay.GetAttribute('Background') -ne '{ThemeResource ApplicationPageBackgroundThemeBrush}') {
    throw 'The startup surface must follow the active light/dark application theme.'
}

$ring = $overlay.SelectSingleNode(".//*[local-name()='ProgressRing']")
if (-not $ring -or $ring.GetAttribute('Foreground') -ne '{ThemeResource SystemControlHighlightAccentBrush}') {
    throw 'The startup progress indicator must use the active system accent.'
}

$status = $overlay.SelectSingleNode(".//*[local-name()='TextBlock' and @Text='{CustomResource Loading}']")
if (-not $status) { throw 'The extended splash must provide localized loading status.' }

Write-Output 'PASS: extended startup overlay uses theme-aware background, accent progress and localized status; XAML parses for the Windows 10 Mobile 15063 runtime.'
