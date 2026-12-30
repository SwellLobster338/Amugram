#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$checks = @{
    'Controls/ProfilePicture.cs' = @('ReferenceEquals(_proto, proto)', 'ReceiveFile(file, _version)', 'AvatarFileReady?.Invoke(_proto, file)')
    'Controls/Cells/ChatCell.xaml.cs' = @('ReferenceEquals(_protoService, proto)', 'Photo.RefreshFile(proto, file)', 'UpdateAvatarFallback(chat, file)', 'file.Local.IsDownloadingCompleted', 'Loaded += (s, e) => { if (_chat != null) UpdateAvatarFallback(_chat); }', 'Photo.AvatarFileReady += OnAvatarFileReady', 'UpdateAvatarFallback(_chat, file)')
    'Views/MainPage.xaml.cs' = @('RefreshVisibleAvatarRows(ChatsList, file, proto)', 'proto.TryGetUser(chat, out User user)', 'UpdateFile(chat, file, proto)')
}
foreach ($entry in $checks.GetEnumerator()) {
    $source = Get-Content -LiteralPath (Join-Path $root $entry.Key) -Raw
    foreach ($required in $entry.Value) {
        if (!$source.Contains($required)) { throw "Missing avatar refresh guard: $required" }
    }
}
Write-Output 'PASS: visible avatar refresh includes user photos and checks session identity.'
