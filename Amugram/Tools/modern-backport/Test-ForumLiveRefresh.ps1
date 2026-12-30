$ErrorActionPreference = 'Stop'
$s = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\..\Amugram\Views\ForumTopicsPage.xaml.cs'))
foreach ($pattern in @('IHandle<UpdateNewMessage>', 'IHandle<UpdateMessageContent>', 'QueueTopicRefresh', '_topicUpdates?.Unsubscribe(this)', 'Topics.Move(current, index)', 'Topics.Insert(index, item)', 'generation != Volatile.Read')) {
    if (-not $s.Contains($pattern)) { throw "Missing live topic refresh contract: $pattern" }
}
Write-Output 'PASS: live forum refresh source contracts'
