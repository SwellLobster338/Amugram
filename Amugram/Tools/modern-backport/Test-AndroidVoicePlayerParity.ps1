$ErrorActionPreference = 'Stop'

$root = Resolve-Path (Join-Path $PSScriptRoot '..\..\Amugram')
$slider = Get-Content -LiteralPath (Join-Path $root 'Controls\PlaybackSlider.cs') -Raw
$wave = Get-Content -LiteralPath (Join-Path $root 'Controls\ProgressVoice.cs') -Raw
$voice = Get-Content -LiteralPath (Join-Path $root 'Controls\Messages\Content\VoiceNoteContent.xaml.cs') -Raw
$xamlPath = Join-Path $root 'Controls\Messages\Content\VoiceNoteContent.xaml'
$xamlText = Get-Content -LiteralPath $xamlPath -Raw
try { [xml]$xaml = $xamlText } catch { throw "VoiceNoteContent XAML is invalid: $_" }

function Assert-Match([string] $Name, [string] $Text, [string] $Pattern) {
    if ($Text -notmatch $Pattern) { throw "FAIL: $Name" }
    Write-Output "PASS: $Name"
}

Assert-Match 'Waveform decodes TDLib packed 5-bit samples' $wave 'bit\s*=\s*index\s*\*\s*5'
Assert-Match 'Waveform bars adapt to actual width with a bounded path count' $wave 'maxBars\s*=\s*Math\.Max\(1,\s*Math\.Min\(512,\s*\(int\)Math\.Floor\(\(width'
Assert-Match 'Waveform distinguishes played and remaining sections' $wave '_played\.Data\s*=\s*waveform;\s*_unplayed\.Data\s*=\s*waveform'
Assert-Match 'Played waveform is clipped to playback progress' $wave '_played\.Clip\s*=\s*new RectangleGeometry'
Assert-Match 'Playback slider clamps pointer progress to its range' $slider 'Math\.Max\(0,\s*Math\.Min\(1,\s*point\.Position\.X\s*/\s*ActualWidth\)\)'
Assert-Match 'Playback slider reports a completed user seek' $slider 'SeekCompleted\?\.Invoke\(this,\s*EventArgs\.Empty\)'
Assert-Match 'Voice note applies drag seeking to the existing playback service' $voice 'SetPosition\(TimeSpan\.FromMilliseconds\('
Assert-Match 'Recycled voice controls detach and reattach playback events with their loaded state' $voice '(?s)private void OnLoaded\(.*?_isLoaded\s*=\s*true.*?AttachPlaybackEvents'
Assert-Match 'Waveform keeps the mobile touch-sized play control' $xamlText '<Border Width="48" Height="48" CornerRadius="24"'
Assert-Match 'Waveform is allowed to use the available row width' $xamlText 'ProgressVoice x:Name="Progress" HorizontalAlignment="Stretch"'
$ns = New-Object Xml.XmlNamespaceManager($xaml.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$unheardIndicator = $xaml.SelectSingleNode("//*[@x:Name='UnheardIndicator']", $ns)
if ($null -eq $unheardIndicator -or $unheardIndicator.LocalName -ne 'Ellipse' -or $unheardIndicator.GetAttribute('Width') -ne '6' -or $unheardIndicator.GetAttribute('Height') -ne '6' -or $unheardIndicator.GetAttribute('Visibility') -ne 'Collapsed') {
    throw 'The voice row must contain a distinct, initially hidden unread dot beside the duration.'
}
Assert-Match 'Only incoming direct voice notes marked unlistened by TDLib qualify as unread' $voice 'private static bool IsIncomingUnlistened\(MessageViewModel message, VoiceNote voiceNote\)[\s\S]{0,360}!message\.IsOutgoing\s*&&\s*!messageVoiceNote\.IsListened'
Assert-Match 'Voice row visibly reflects unread/listened state through the dedicated indicator' $voice 'private void UpdateUnheardIndicator\(MessageViewModel message, VoiceNote voiceNote\)[\s\S]{0,220}UnheardIndicator\.Visibility\s*=\s*IsIncomingUnlistened\(message, voiceNote\)[\s\S]{0,90}Visibility\.Visible[\s\S]{0,90}Visibility\.Collapsed'
Assert-Match 'Initial unread state colors the waveform as unplayed and listened state resets it' $voice 'Progress\.Value\s*=\s*IsIncomingUnlistened\(message, voiceNote\)\s*\?\s*Progress\.Maximum\s*:\s*0\s*;'
Assert-Match 'Playback updates refresh the unread indicator without replacing playback progress' $voice 'private void UpdatePosition\(\)[\s\S]{0,800}UpdateUnheardIndicator\(message, GetContent\(message\.Content\)\)'
Assert-Match 'Opening content refreshes the TDLib listened state in the visible row' $voice 'public void UpdateMessageContentOpened\(MessageViewModel message\)[\s\S]{0,120}UpdateDuration\(\)'
$dialogHandler = Get-Content -LiteralPath (Join-Path $root 'ViewModels\DialogViewModel.Handle.cs') -Raw
Assert-Match 'TDLib content-open update clears the incoming voice-note listened marker' $dialogHandler 'case MessageVoiceNote voiceNote:\s*voiceNote\.IsListened\s*=\s*true;'

Write-Output 'Android voice-player parity source checks passed. These checks do not prove audio playback or touch behavior on Lumia.'
