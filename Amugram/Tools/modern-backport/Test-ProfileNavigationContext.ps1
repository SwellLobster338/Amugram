$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')
$profile = Get-Content -Raw (Join-Path $root 'ViewModels/ProfileViewModel.cs')
$media = Get-Content -Raw (Join-Path $root 'ViewModels/Chats/ChatSharedMediaViewModel.cs')
if ($profile -notmatch 'base\.OnNavigatedToAsync\(chatId, mode, state\)') {
    throw 'Profile children must receive the normalized chat ID.'
}
if ($media -notmatch 'parameter is long id' -or $media -notmatch 'long\.TryParse\(route\.Substring' -or $media -notmatch 'state != null && state\.TryGet') {
    throw 'Shared media must handle both navigation formats and null state.'
}
Write-Output 'Profile navigation context source checks passed.'
