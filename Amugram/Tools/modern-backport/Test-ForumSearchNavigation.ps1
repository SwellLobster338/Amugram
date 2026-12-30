$ErrorActionPreference = 'Stop'
$s = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\..\Amugram\Views\ForumTopicsPage.xaml.cs'))
foreach ($pattern in @('previousChatId != id', '_resettingSearch', '_activeQuery = string.Empty', 'returningToSameForum', 'RefreshVisibleTopicStateAsync', '_topicReturnOffset', 'VerticalOffset', 'ChangeView(null, offset.Value, null, true)')) {
    if (-not $s.Contains($pattern)) { throw "Missing forum navigation contract: $pattern" }
}
Write-Output 'PASS: forum navigation and search reset contracts'
