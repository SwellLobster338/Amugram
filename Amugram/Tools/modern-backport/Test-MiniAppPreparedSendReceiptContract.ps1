$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$page = Get-Content -LiteralPath (Join-Path $project 'Amugram\Views\MiniAppPage.cs') -Raw
$checks = @(
    @{ Name = 'subscribes for both outcomes'; Pattern = 'PreparedSendReceipt : IDisposable, IHandle<UpdateMessageSendSucceeded>, IHandle<UpdateMessageSendFailed>[\s\S]*?_aggregator\.Subscribe\(this\)' },
    @{ Name = 'buffers early updates under a lock'; Pattern = 'lock \(_gate\)[\s\S]*?_early\.TryGetValue\(messageId[\s\S]*?_early\.Clear\(\)[\s\S]*?private void Record' },
    @{ Name = 'filters by chat and old message id'; Pattern = 'chatId != _chatId \|\| oldId == 0[\s\S]*?_messageId == oldId' },
    @{ Name = 'unsubscribes on disposal'; Pattern = 'public void Dispose\(\) => _aggregator\.Unsubscribe\(this\)' },
    @{ Name = 'subscribes before sending'; Pattern = 'using \(var receipt = new PreparedSendReceipt[\s\S]*?SendAsync\(new SendInlineQueryResultMessage' },
    @{ Name = 'waits for pending send confirmation with deadline'; Pattern = 'MessageSendingStatePending[\s\S]*?receipt\.Bind\(delivered\.Id\)[\s\S]*?Task\.Delay\(15000, cancellation\.Token\)[\s\S]*?sent = await confirmationTask' },
    @{ Name = 'cancels receipt wait on navigation'; Pattern = 'private void CancelMiniAppPendingActions\(\)[\s\S]*?_preparedCancellation\?\.Cancel\(\)[\s\S]*?CancelMiniAppPendingActions\(\);[\s\S]*?protected override void OnNavigatedFrom\(NavigationEventArgs e\)[\s\S]*?CancelMiniAppPendingActions\(\);' }
)
foreach ($check in $checks) {
    if ($page -notmatch $check.Pattern) { throw "FAIL: $($check.Name)" }
    Write-Output "PASS: $($check.Name)"
}
