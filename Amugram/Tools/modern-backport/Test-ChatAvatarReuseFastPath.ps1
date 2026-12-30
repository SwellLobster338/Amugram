$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Controls/Cells/ChatCell.xaml.cs')
$start = $source.IndexOf('public void UpdateChatPhoto(Chat chat)')
$end = $source.IndexOf('private void UpdateAvatarFallback(Chat chat)', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Avatar update method missing' }
$method = $source.Substring($start, $end - $start)
$cached = $method.IndexOf('if (ReferenceEquals(_photoProtoService, protoService)')
$fallback = $method.IndexOf('UpdateAvatarFallback(chat);')
$setChat = $method.IndexOf('Photo.SetChat(protoService, chat, 48);')
if ($cached -lt 0 -or $fallback -le $cached -or $setChat -le $fallback) {
    throw 'Unchanged avatars must return before placeholder and image updates'
}
Write-Output 'Chat avatar reuse fast path passed'
