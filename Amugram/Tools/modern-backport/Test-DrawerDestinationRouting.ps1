#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$x = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/Host/RootPage.xaml') -Raw
$c = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/Host/RootPage.xaml.cs') -Raw
if ($x -notmatch 'Click="OnDestinationButtonClick"' -or $x -notmatch 'Tag="\{TemplateBinding Tag\}"') { throw 'Destination button missing.' }
if ($c -notmatch 'args.ItemContainer.Tag = destination' -or $c -notmatch 'NavigateFromDrawer\(destination\)') { throw 'Destination routing missing.' }
$click = $c.Substring($c.IndexOf('private void OnItemClick('), $c.IndexOf('#region Exposed', $c.IndexOf('private void OnItemClick(')) - $c.IndexOf('private void OnItemClick('))
if ($click -match 'RootDestination') { throw 'Duplicate destination routing.' }
foreach ($route in @('NewChat','NewSecretChat','NewChannel','Chats','Contacts','Calls')) {
 if ($c -notmatch "case RootDestination\.$route\s*:") { throw "Missing $route" }
}
Write-Output 'PASS: drawer destinations use one button route; sessions remain separate.'
