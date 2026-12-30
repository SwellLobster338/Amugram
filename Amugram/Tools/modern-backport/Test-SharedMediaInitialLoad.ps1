$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/ViewModels/Chats/ChatSharedMediaViewModel.cs')
foreach ($name in @('Media', 'Files', 'Links', 'Music', 'Voice', 'Polls')) {
    $pattern = [regex]::Escape($name) + '\s*=\s*new MediaCollection\([^;]+;\s*StartMediaLoad\(' + [regex]::Escape($name) + '\);'
    if ($source -notmatch $pattern) { throw "Missing initial load for $name" }
}
foreach ($token in @('media.IsLoading', 'media.Count != 0', 'await media.LoadMoreItemsAsync(50)', 'catch (Exception ex)')) {
    if (!$source.Contains($token)) { throw "Missing initial load guard $token" }
}
Write-Output 'PASS: all shared media tabs explicitly load the first page with duplicate-load guards.'
