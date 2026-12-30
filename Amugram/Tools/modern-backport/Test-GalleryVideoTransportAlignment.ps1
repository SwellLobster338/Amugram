#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
[xml]$doc = Get-Content -Raw (Join-Path $root 'Amugram/Themes/Generic.xaml')
$ns = [System.Xml.XmlNamespaceManager]::new($doc.NameTable)
$ns.AddNamespace('p','http://schemas.microsoft.com/winfx/2006/xaml/presentation')
$ns.AddNamespace('x','http://schemas.microsoft.com/winfx/2006/xaml')
$style = $doc.SelectSingleNode("//p:Style[@TargetType='gallery:GalleryTransportControls']", $ns)
if (!$style) { throw 'Gallery style missing' }
function Require([bool]$condition, [string]$message) { if (!$condition) { throw $message } }
$v = $style.SelectSingleNode(".//*[@x:Name='VolumeMuteButton']", $ns)
$p = $style.SelectSingleNode(".//*[@x:Name='PlayPauseButton']", $ns)
$a = $style.SelectSingleNode(".//p:ContentPresenter[@Content='{TemplateBinding VideoActions}']", $ns)
Require ($null -ne $v -and $v.GetAttribute('Grid.Column') -eq '0' -and $v.GetAttribute('Foreground') -eq 'White') 'Volume must be white on the left'
Require ($null -ne $p -and $p.GetAttribute('Grid.Column') -eq '3' -and $p.GetAttribute('Width') -eq '40') 'Play must be the middle transport command'
Require ($null -ne $a -and $a.ParentNode.GetAttribute('Grid.Column') -eq '2' -and $a.ParentNode.GetAttribute('Grid.Row') -eq '2') 'Video actions must share the control row on the right'
Require ($v.GetAttribute('Grid.Row') -eq '2' -and $p.ParentNode.ParentNode.GetAttribute('Grid.Row') -eq '2') 'Transport commands must share a row'
$group = $style.SelectSingleNode(".//*[@x:Name='MediaTransportControls_Command_Border']", $ns)
Require ($group.GetAttribute('Grid.Column') -eq '1' -and $group.GetAttribute('HorizontalAlignment') -eq 'Center') 'Transport group must be centered'
$timeline = $style.SelectSingleNode(".//*[@x:Name='MediaTransportControls_Timeline_Border']", $ns)
Require ($null -ne $timeline -and $timeline.ParentNode.GetAttribute('Background') -eq 'Transparent') 'Timeline must not cover the video with a solid strip'
$commandBackdrop = $timeline.ParentNode.SelectSingleNode("./p:Border[@Grid.Row='2' and @Grid.ColumnSpan='3' and @IsHitTestVisible='False']", $ns)
Require ($null -ne $commandBackdrop -and $commandBackdrop.GetAttribute('Background') -ne 'Transparent') 'Playback controls need a separate readable backdrop'
Write-Output 'PASS: video transport layout contract.'
