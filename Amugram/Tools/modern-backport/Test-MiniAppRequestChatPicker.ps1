$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $PSScriptRoot))
$popup = Get-Content -LiteralPath (Join-Path $root 'Amugram\Amugram\Views\Popups\SharePopup.xaml.cs') -Raw
$viewModel = Get-Content -LiteralPath (Join-Path $root 'Amugram\Amugram\ViewModels\ShareViewModel.cs') -Raw
$search = Get-Content -LiteralPath (Join-Path $root 'Amugram\Amugram\Collections\SearchChatsCollection.cs') -Raw

$checks = @(
    @{ Name = 'uses all chat types with single selection'; Value = $popup; Pattern = 'PickAsync\(new long\[0\], SearchChatsType\.All, ListViewSelectionMode\.Single' },
    @{ Name = 'requires the prepared request-chat button type'; Value = $popup; Pattern = 'KeyboardButtonTypeRequestChat request' },
    @{ Name = 'filters channel versus group'; Value = $popup; Pattern = 'request\.ChatIsChannel' },
    @{ Name = 'filters forum only when constrained'; Value = $popup; Pattern = 'request\.RestrictChatIsForum && supergroup\.IsForum != request\.ChatIsForum' },
    @{ Name = 'filters active username only when constrained'; Value = $popup; Pattern = 'request\.RestrictChatHasUsername && hasUsername != request\.ChatHasUsername' },
    @{ Name = 'filters chats not created by the current user when requested'; Value = $popup; Pattern = 'request\.ChatIsCreated[\s\S]*?ChatMemberStatusCreator' },
    @{ Name = 'revalidates the selected chat with TDLib onlyCheck'; Value = $popup; Pattern = 'new ShareChatWithBot\([\s\S]{0,150}selected\.Id, true\)' },
    @{ Name = 'returns only a validated chat and never shares it'; Value = $popup; Pattern = 'return checkedResult is Ok \? selected : null'; },
    @{ Name = 'applies filter to initial recent chats'; Value = $viewModel; Pattern = 'ChatPredicate != null && !ChatPredicate\(chat\)' },
    @{ Name = 'passes predicate into incremental recent/local/server search'; Value = $popup; Pattern = 'chatPredicate: ViewModel\.ChatPredicate' },
    @{ Name = 'applies predicate to every chat search result path'; Value = $search; Pattern = '_chatPredicate != null && !_chatPredicate\(chat\)' },
    @{ Name = 'suppresses unfiltered top chat suggestions for constrained picker'; Value = $popup; Pattern = 'ViewModel\.ChatPredicate == null' }
)

foreach ($check in $checks) {
    if ($check.Value -notmatch $check.Pattern) { throw "FAIL: $($check.Name)" }
    Write-Output "PASS: $($check.Name)"
}
