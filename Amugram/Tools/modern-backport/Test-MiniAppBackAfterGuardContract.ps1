$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppPage.cs') -Raw

$reset = [regex]::Match($source, '(?s)private void ResetCloseConfirmation\(\).*?\n        \}')
if (!$reset.Success -or !$reset.Value.Contains('_backEnabled = false;') -or
    !$reset.Value.Contains('_needCloseConfirmation = false;')) {
    throw 'Replacing or failing a document must clear its Back and close-confirmation state.'
}
$body = [regex]::Match($source, '(?s)public void OnBackRequested\([^)]*\).*?\n        \}')
if (!$body.Success -or !$body.Value.Contains('_backEnabled && HasLiveMiniAppTransport()') -or
    !$body.Value.Contains('SendEvent("back_button_pressed", "null")') -or
    !$body.Value.Contains('if (!_needCloseConfirmation)') -or
    !$body.Value.Contains('CloseAsync(true)')) {
    throw 'Back must use a live bridge, then preserve close confirmation and ordinary Back.'
}
$early = [regex]::Match($source, '(?s)private void BootBackRequested\([^)]*\).*?\n        \}')
if (!$early.Success -or !$early.Value.Contains('OnBackRequested(args);') -or
    !$early.Value.Contains('miniapp.back.dispatch') -or
    !$source.Contains('BootStrapper.BackRequested += BootBackRequested;') -or
    !$source.Contains('BootStrapper.BackRequested -= BootBackRequested;') -or
    $source.Contains('SystemNavigationManager.GetForCurrentView().BackRequested += BackRequested;')) {
    throw 'Mini App must intercept Back before frame fallback and detach on close.'
}
$bootstrap = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Navigation/BootStrapper.cs') -Raw
$raise = $bootstrap.IndexOf('BackRequested?.Invoke(null, args);')
$frame = $bootstrap.IndexOf('frame.RaiseBackRequested(args);', $raise)
if ($raise -lt 0 -or $frame -le $raise) {
    throw 'BootStrapper must invoke page Back subscribers before frame fallback.'
}
$transport = [regex]::Match($source, '(?s)private bool HasLiveMiniAppTransport\(\).*?\n        \}')
if (!$transport.Success -or !$transport.Value.Contains('#if VENETIUM_MINIAPP') -or
    !$transport.Value.Contains('_nativeView != null') -or
    !$transport.Value.Contains('_web.Visibility == Visibility.Visible')) {
    throw 'Back transport must work in both native and legacy builds.'
}
$failure = [regex]::Match($source, '(?s)private void NativeStartupFailed\(\).*?\n        \}')
if (!$failure.Success -or !$failure.Value.Contains('ResetCloseConfirmation();') -or
    !$failure.Value.Contains('view.Close();') -or
    !$failure.Value.Contains('TraceBridge("lifecycle", null, "guard_shown")')) {
    throw 'Native failure must clear stale Back state and record teardown.'
}
$open = [regex]::Match($source, '(?s)private void OpenMiniAppRenderer\(Uri uri\).*?\n        \}')
if (!$open.Success -or $open.Value -notmatch 'catch \(Exception ex\)\s*\{\s*ResetCloseConfirmation\(\);') {
    throw 'Native create/attach failures must also clear stale Back state.'
}
Write-Output 'PASS: Back after a native guard cannot be swallowed by a closed document.'
