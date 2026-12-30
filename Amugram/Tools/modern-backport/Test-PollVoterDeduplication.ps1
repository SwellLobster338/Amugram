$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Views/Popups/PollResultsPopup.xaml.cs')
foreach ($fragment in @('HashSet<(bool IsChat, long Id)>', '_seenVoters.Add((false, user.UserId))',
    '_seenVoters.Add((true, chat.ChatId))', '_offset += voters.Voters.Count')) {
    if (!$source.Contains($fragment)) { throw "Missing voter pagination safeguard $fragment" }
}
Write-Output 'Poll voter deduplication checks passed'
