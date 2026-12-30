$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$source = Get-Content -LiteralPath (Join-Path $root 'Amugram/Views/MainPage.xaml.cs') -Raw
$checks = @(
    @{ Name = 'only compact Mini App navigation suspends'; Pattern = 'pageType == typeof\(MiniAppPage\)[\s\S]*?MasterDetail.CurrentState == MasterDetailState.Minimal[\s\S]*?MiniAppPage.NeedsMemoryRelief\(\)' },
    @{ Name = 'releases materialized lists'; Pattern = 'foreach \(var page in MaterializedChatLists\(\)\)[\s\S]*?page.ItemsSource = null;' },
    @{ Name = 'guards active list reconnect'; Pattern = 'private void ReconnectChatList\(\)\s*\{\s*if \(_miniAppChatListsSuspended\) return;' },
    @{ Name = 'guards folder sources'; Pattern = '!_miniAppChatListsSuspended && !ReferenceEquals\(_homeChatsList.ItemsSource' },
    @{ Name = 'guards newly created folder sources'; Pattern = 'ItemsSource = _miniAppChatListsSuspended \? null :' },
    @{ Name = 'restores current folder models and scroll offset'; Pattern = 'page.ItemsSource = chats.GetFolderItems[\s\S]*?ChangeView\(null, offset, null, true\)' },
    @{ Name = 'handles navigation and layout changes'; Pattern = 'UpdateMiniAppChatLists\(e.SourcePageType\)[\s\S]*?UpdateMiniAppChatLists\(MasterDetail\?\.NavigationService\?\.CurrentPageType\)' }
)
foreach ($check in $checks) {
    if ($source -notmatch $check.Pattern) { throw "FAIL: $($check.Name)" }
    Write-Output "PASS: $($check.Name)"
}
