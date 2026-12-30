$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
[xml]$page = Get-Content -Raw (Join-Path $root 'Views/ChatsPage.xaml')
$containerStyle = $page.SelectSingleNode('//*[local-name()="ListView.ItemContainerStyle"]/*[local-name()="Style"]')
if (!$containerStyle) { throw 'Chat list container style missing' }
$padding = $containerStyle.SelectSingleNode('./*[local-name()="Setter" and @Property="Padding"]')
$minHeight = $containerStyle.SelectSingleNode('./*[local-name()="Setter" and @Property="MinHeight"]')
if (!$padding -or $padding.GetAttribute('Value') -ne '0' -or !$minHeight -or $minHeight.GetAttribute('Value') -ne '0') {
    throw 'Chat container must not add padding or a minimum height around ChatCell'
}
foreach ($property in @('IsHoldingEnabled', 'AllowDrop', 'ChoosingItemContainer', 'DragItemsStarting', 'DragItemsCompleted')) {
    if (!$page.DocumentElement.HasAttribute($property)) { throw "Chat list interaction surface missing $property" }
}
$item = Get-Content -Raw (Join-Path $root 'Controls/Chats/ChatListViewItem.cs')
if ($item -notmatch 'AddHandler\(PointerPressedEvent' -or $item -notmatch 'TryRedirectForManipulation') {
    throw 'Message swipe and touch handling must remain available'
}
Write-Output 'Chat list container surface passed'
