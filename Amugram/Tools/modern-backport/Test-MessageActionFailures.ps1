$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/ViewModels/DialogViewModel.Messages.cs') -Raw
foreach ($pattern in @(
    'SendAsync\(new GetMessageLink',
    'if \(Chat\?\.Id != chat.Id\) return;',
    'else if \(response is Error error\)',
    '_stoppingPolls\.Add\(key\)',
    'SendAsync\(new StopPoll',
    'finally\s*\{\s*_stoppingPolls\.Remove\(key\)'
)) {
    if ($source -notmatch $pattern) { throw "Missing message action guard: $pattern" }
}
Write-Output 'PASS: link and poll actions handle request failures and repeated confirmation'
