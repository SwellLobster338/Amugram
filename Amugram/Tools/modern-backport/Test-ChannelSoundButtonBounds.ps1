#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$button = Get-Content (Join-Path $root 'Controls/Chats/ChatBottomButton.cs') -Raw
$chat = Get-Content (Join-Path $root 'Views/ChatView.xaml.cs') -Raw
if (!$button.Contains('Clip = bounds') -or !$button.Contains('bounds.Rect = new Rect(0, 0, args.NewSize.Width, args.NewSize.Height)')) { throw 'Footer clipping must follow its bounds.' }
$start = $chat.IndexOf('private void ShowAction(string content, bool enabled)')
$end = $chat.IndexOf('private void ShowArea()', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Action lifecycle missing.' }
$action = $chat.Substring($start, $end - $start)
if (!$action.Contains('if (ButtonAction.WaveVisibility != Visibility.Visible)') -or !$action.Contains('ButtonAction.Focus(')) { throw 'Wave action must avoid automatic focus adorner.' }
Write-Output 'PASS: wave footer stays within bounds without a flashing focus adorner.'
