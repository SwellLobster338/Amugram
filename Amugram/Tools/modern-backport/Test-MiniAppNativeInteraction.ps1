$ErrorActionPreference = 'Stop'
$page = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppPage.cs')
foreach ($token in @('Root.AddHandler(UIElement.PointerPressedEvent, _nativePointerHandler, true)',
    '=> RegisterMiniAppInteraction()', 'root.RemoveHandler(UIElement.PointerPressedEvent, _nativePointerHandler)',
    'DetachNativePointerHandler(view.Root)', 'DetachNativePointerHandler(_nativeView.Root)')) {
    if (!$page.Contains($token)) { throw "Native interaction lifecycle missing: $token" }
}
'Native Mini App pointer interaction contracts passed.'
