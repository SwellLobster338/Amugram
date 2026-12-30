$ErrorActionPreference = 'Stop'

$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Views/VoIPPage.xaml'
$codePath = Join-Path $PSScriptRoot '../../Amugram/Views/VoIPPage.xaml.cs'
$xaml = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
[xml]$document = $xaml

if ($xaml -notmatch 'x:Name="CallIdentityPanel"[\s\S]*?<Ellipse x:Name="CallAvatar"[\s\S]*?<ImageBrush x:Name="CallAvatarBrush"' -or
    $xaml -notmatch 'x:Name="FromLabel"[^>]*FontSize="26"' -or
    $xaml -notmatch 'x:Name="StateLabel"[^>]*FontSize="16"' -or
    $xaml -notmatch 'x:Name="CallArtwork"[\s\S]*?Source="ms-appx:///Assets/CallBackground/AmugramCallBackground.png"' -or
    $xaml -notmatch 'x:Name="CallAvatar" Width="160" Height="160"' -or
    $xaml -notmatch 'x:Name="CallStatusShell" Grid.Row="0" HorizontalAlignment="Right" VerticalAlignment="Top" Margin="0,6,4,0"[\s\S]*?x:Name="CallStatusCluster" Orientation="Horizontal"[\s\S]*?x:Name="SignalBarsLabel" Visibility="Collapsed" Width="16" Height="12"[\s\S]*?x:Name="DurationPill" Opacity="0"' -or
    $xaml -notmatch 'x:Name="RemoteMutedBadge" Visibility="Collapsed" Width="30" Height="30" CornerRadius="15"[\s\S]*?x:Name="RemoteMutedIcon"' -or
    $xaml -notmatch 'x:Name="PrivateVideoLayer" Visibility="Collapsed"[\s\S]*?Source="ms-appx:///Assets/CallBackground/AmugramCallBackground.png"[\s\S]*?x:Name="RemoteVideoHost"' -or
    $xaml -notmatch 'x:Name="DurationLabel"[\s\S]*?Foreground="White"') {
    throw 'The call screen must use the generated Amugram wave artwork, show a circular avatar and provide a high-contrast call timer.'
}
if ($xaml -notmatch 'x:Name="RemoteMutedBadge" Visibility="Collapsed" Width="30" Height="30" CornerRadius="15"[\s\S]*?x:Name="RemoteMutedIcon"' -or
    $code -notmatch 'RemoteMutedBadge\.Visibility = args != null && args\.Audio == VoipAudioState\.Muted\s*\? Visibility\.Visible\s*:\s*Visibility\.Collapsed;') {
    throw 'The call UI must show the remote microphone-muted state from current media-state updates.'
}
if ($xaml -notmatch 'x:Name="RemoteMutedIcon"[\s\S]*?<Rectangle Width="19" Height="2" Fill="White"[\s\S]*?RotateTransform Angle="-45"' -or
    $xaml -notmatch 'x:Name="CallStatusShell"[^>]*Visibility="Collapsed"' -or
    $code -notmatch 'case VoipReadyState\.WaitInit:[\s\S]*?CallStatusShell\.Visibility = Visibility\.Collapsed;' -or
    $code -notmatch 'case VoipReadyState\.Reconnecting:[\s\S]*?CallStatusShell\.Visibility = Visibility\.Collapsed;' -or
    $code -notmatch 'case VoipReadyState\.Established:[\s\S]*?CallStatusShell\.Visibility = Visibility\.Visible;') {
    throw 'The incoming/connecting screen must have no status reservation, and the remote mute glyph must visibly cross out the microphone.'
}
if ($xaml -notmatch 'x:Name="CallControlsPanel" Height="72"[\s\S]*?<ColumnDefinition Width="56"/>[\s\S]*?<ColumnDefinition Width="56"/>[\s\S]*?<ColumnDefinition Width="56"/>[\s\S]*?<ColumnDefinition Width="Auto"/>' -or
    $xaml -notmatch 'x:Name="Routing"[^>]*Width="48" Height="48"[^>]*Foreground="White"[^>]*Grid.Column="0"' -or
    $xaml -notmatch 'x:Name="Mute"[\s\S]*?Width="48" Height="48"[\s\S]*?Foreground="White"[\s\S]*?Grid.Column="1"' -or
    $xaml -notmatch 'x:Name="Discard"[^>]*Grid.Column="2"[^>]*Width="48" Height="48"' -or
    $xaml -notmatch 'x:Name="PrivateVideoToggleBackground"[^>]*CornerRadius="24" Width="48" Height="48"[\s\S]*?x:Name="PrivateVideoToggle"[\s\S]*?Width="48" Height="48"' -or
    $xaml -notmatch 'x:Name="PrivateCameraSwitchBackground"[^>]*CornerRadius="24" Width="48" Height="48"[\s\S]*?x:Name="PrivateCameraSwitch"[\s\S]*?Width="48" Height="48"' -or
    $xaml -notmatch 'x:Name="PrivateVideoControls"[\s\S]*?Margin="4,0"') {
    throw 'The action strip must size to visible actions and keep circular camera actions inside the same panel.'
}
if ($xaml -notmatch 'x:Name="IncomingCallActionsPanel" Visibility="Collapsed" Width="276" Height="118"' -or
    $xaml -match 'IncomingCallActionsPanel[\s\S]{0,800}<Border Grid.ColumnSpan="2"[^>]*(Background|BorderBrush)="(?!Transparent)[^"]+' -or
    $xaml -notmatch 'x:Name="IncomingAcceptButton" Click="Accept_Click"' -or
    $xaml -notmatch 'x:Name="IncomingDeclineButton" Click="Hangup_Click"' -or
    $xaml -notmatch 'Text="\{CustomResource VoipAnswerCall\}"' -or
    $xaml -notmatch 'Text="\{CustomResource VoipDeclineCall\}"' -or
    $xaml -notmatch 'x:Name="IncomingAcceptButton"[\s\S]*?Width="60" Height="60"' -or
    $xaml -notmatch 'x:Name="IncomingDeclineButton"[\s\S]*?Width="60" Height="60"' -or
    $xaml -match 'Border Width="68" Height="68"[^>]*BorderBrush=') {
    throw 'Incoming calls need centered Amugram-styled accept and decline actions.'
}
if ($code -notmatch 'CallControlsPanel\.Visibility = Visibility\.Collapsed;\s*IncomingCallActionsPanel\.Visibility = Visibility\.Visible;' -or
    $code -notmatch 'IncomingCallActionsPanel\.Visibility = Visibility\.Collapsed;\s*CallControlsPanel\.Visibility = Visibility\.Visible;') {
    throw 'Incoming call actions must replace the active-call strip only while an incoming call is pending.'
}
if ($code -notmatch 'PrivateVideoLayer\.Visibility = anyVideo \? Visibility\.Visible : Visibility\.Collapsed;' -or
    $code -notmatch 'CallArtwork\.Visibility = anyVideo \? Visibility\.Collapsed : Visibility\.Visible;' -or
    $code -notmatch 'CallIdentityPanel\.Visibility = _privateRemoteVideoActive \? Visibility\.Collapsed : Visibility\.Visible;' -or
    $code -notmatch 'DurationPill\.Opacity = 1;' -or
    $code -notmatch 'RemoteMutedBadge\.Visibility = args != null && args\.Audio == VoipAudioState\.Muted') {
    throw 'Video must cover the entire call background and the elapsed timer must appear after connection.'
}
if ($code -notmatch 'Grid\.SetColumn\(Discard, 2\);' -or
    $code -notmatch 'Grid\.SetColumn\(Accept, 3\);' -or
    $code -notmatch 'CallAvatarBrush\.ImageSource = Image\.Source;') {
    throw 'Incoming/active call placement and circular avatar source wiring must remain connected to the call flow.'
}
foreach ($handler in @('Routing_Click', 'Routing_Holding', 'Routing_RightTapped', 'Accept_Click', 'Hangup_Click', 'PrivateVideoToggle_Click')) {
    if ($xaml -notmatch [regex]::Escape($handler)) { throw "The existing call command handler '$handler' is missing." }
}

Write-Output 'VoIP mobile call layout source contract passed.'
