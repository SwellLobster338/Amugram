param()
$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/ViewModels/DialogViewModel.cs'))
$constructorStart = $source.IndexOf('public DialogViewModel(')
$constructorEnd = $source.IndexOf('~DialogViewModel()', $constructorStart)
if ($constructorStart -lt 0 -or $constructorEnd -le $constructorStart) { throw 'Dialog constructor not found.' }
$constructor = $source.Substring($constructorStart, $constructorEnd - $constructorStart)
foreach ($factory in @('StickerDrawerViewModel.GetForCurrentView', 'AnimationDrawerViewModel.GetForCurrentView')) {
    if ($constructor.Contains($factory)) { throw "Drawer still resolves during chat construction: $factory" }
}
$start = $source.IndexOf('private void OpenStickersExecute()')
$end = $source.IndexOf('#endregion', $start)
if ($start -lt 0 -or $end -le $start) { throw 'Sticker opening path not found.' }
$open = $source.Substring($start, $end - $start)
foreach ($required in @('if (_stickers == null)', 'StickerDrawerViewModel.GetForCurrentView(ProtoService.SessionId)',
    '_stickers.Dispatcher = base.Dispatcher', 'if (_animations == null)',
    'AnimationDrawerViewModel.GetForCurrentView(ProtoService.SessionId)', '_animations.Dispatcher = base.Dispatcher',
    '_stickers.SyncStickers(_chat)', '_animations.Update()')) {
    if (!$open.Contains($required)) { throw "Deferred drawer contract missing: $required" }
}
if (!$source.Contains('if (_stickers != null) _stickers.Dispatcher = value') -or
    !$source.Contains('if (_animations != null) _animations.Dispatcher = value')) {
    throw 'Dispatcher propagation must not create unopened drawers.'
}
'PASS: chat construction defers sticker and animation drawers until opening the panel.'
