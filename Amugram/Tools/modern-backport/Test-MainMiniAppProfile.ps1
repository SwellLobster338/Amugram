$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '..\..\Amugram\Views'
$xaml = [IO.File]::ReadAllText((Join-Path $root 'ProfilePage.xaml'))
$code = [IO.File]::ReadAllText((Join-Path $root 'ProfilePage.xaml.cs'))
foreach ($s in @('MainMiniApp_Click','GetMainWebApp','HasMainWebApp','MainWebApp app','uri.Scheme == "https"','typeof(MiniAppPage)')) {
    if (!$code.Contains($s) -and !$xaml.Contains($s)) { throw "Missing $s" }
}
'PASS: main Mini App profile routing source contracts'
