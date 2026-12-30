$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$style = Get-Content (Join-Path $root 'Themes/Generic.xaml') -Raw
$view = Get-Content (Join-Path $root 'Views/ChatView.xaml.cs') -Raw
$button = Get-Content (Join-Path $root 'Controls/Chats/ChatBottomButton.cs') -Raw
if ($style -notmatch 'Visibility="\{TemplateBinding WaveVisibility\}"') { throw 'Wave visibility binding missing.' }
if ($view -notmatch 'ButtonAction\.WaveVisibility = content == Strings\.Resources\.ChannelUnmute') { throw 'Wave must be limited to channel unmute.' }
if ($button -notmatch 'new PropertyMetadata\(Visibility\.Collapsed\)') { throw 'Wave must default to hidden.' }
'Channel unmute wave contracts passed.'