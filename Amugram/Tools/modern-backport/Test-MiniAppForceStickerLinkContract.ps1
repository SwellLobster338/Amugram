$ErrorActionPreference = 'Stop'
$page = Get-Content -Raw (Join-Path $PSScriptRoot '..\..\Amugram\Views\MiniAppPage.cs')
$start = $page.IndexOf('private async System.Threading.Tasks.Task OpenTelegramLinkAsync(')
$end = $page.IndexOf('private async System.Threading.Tasks.Task ShowPopupAsync(', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Telegram link handler not found' }
$handler = $page.Substring($start, $end - $start)
function Assert-Contract([string] $pattern, [string] $description) {
    if ($handler -notmatch $pattern) { throw "Missing contract: $description" }
}
Assert-Contract 'link\["force_request"\]\.ValueType == JsonValueType\.Boolean' 'validate force flag'
Assert-Contract '(?s)dialog\.ShowAsync\(\).*?Current\(\).*?if \(forceRequest\).*?GetInternalLinkType\(target\.AbsoluteUri\)' 'confirm before resolving forced link'
Assert-Contract '(?s)InternalLinkTypeStickerSet sticker.*?SearchStickerSet\(sticker\.StickerSetName, true\).*?if \(!Current\(\)\) return;.*?StickerSetPopup\.GetForCurrentView\(\)\.ShowAsync\(set\.Id\)' 'refresh sticker set and show popup while current'
Assert-Contract 'ReferenceEquals\(origin, _origin\) && ReferenceEquals\(service, _service\)' 'navigation and account guard'
Write-Output 'Mini App forced sticker link source contract passed.'
