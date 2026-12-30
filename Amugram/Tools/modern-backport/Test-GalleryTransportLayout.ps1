$ErrorActionPreference = 'Stop'
$s = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Themes/Generic.xaml') -Raw
$null = [xml]$s
if ($s -notmatch 'x:Name="MediaTransportControls_Timeline_Border" Grid.Column="0" Grid.ColumnSpan="3" Grid.Row="1"') { throw 'Timeline must span the full width' }
if ($s -notmatch '(?s)x:Name="MediaTransportControls_Command_Border"\s*Grid.Column="1" HorizontalAlignment="Center"\s*Grid.Row="2"') { throw 'Commands must occupy a separate row' }
$i = $s.IndexOf('<VisualStateGroup x:Name="MediaTransportControlMode">')
$j = $s.IndexOf('</VisualStateGroup>', $i)
if ($i -lt 0 -or $j -lt 0 -or $s.Substring($i,$j-$i) -match 'Storyboard') { throw 'Compact mode must not move controls over the timeline' }
foreach ($panel in @('HeaderPanelGrid', 'ControlPanelGrid')) {
    if ($s -notmatch ('x:Name="' + $panel + '" RequestedTheme="Dark"')) { throw "$panel must use dark-theme controls for contrast" }
}
'PASS: gallery transport uses separate responsive rows in compact and normal modes.'
