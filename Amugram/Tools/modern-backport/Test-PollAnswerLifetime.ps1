$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$source = Get-Content -Raw (Join-Path $root 'ViewModels/DialogViewModel.Delegate.cs')
$messages = Get-Content -Raw (Join-Path $root 'ViewModels/DialogViewModel.Messages.cs')
foreach ($fragment in @('_pendingPollAnswers.Add(key)', '_pendingPollAnswers.Remove(key)',
    'response is Ok && Chat?.Id == message.ChatId', 'SetPollAnswerAsync(message, ids)')) {
    if (!$source.Contains($fragment)) { throw "Missing poll answer safeguard $fragment" }
}
if (!$messages.Contains('SetPollAnswerAsync(message, new int[0])')) { throw 'Unvote must share the pending answer guard' }
Write-Output 'PASS: poll answers and unvotes share request lifetime handling'
