$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/ViewModels/ProfileViewModel.cs')
foreach ($required in @(
    'await OpenLinkedChatAsync(chat, super.SupergroupId)',
    'new GetSupergroupFullInfo(supergroupId)',
    '_linkedChatOpeningGeneration == generation',
    'generation != _chatGeneration || _chat?.Id != chat.Id',
    'fullInfo == null || fullInfo.LinkedChatId == 0',
    'NavigationService.NavigateToChat(fullInfo.LinkedChatId)',
    'if (_linkedChatOpeningGeneration == generation)'
)) {
    if (!$source.Contains($required)) { throw "Missing linked chat contract: $required" }
}
Write-Output 'PASS: linked chat navigation requires a current profile, valid destination and single request.'
