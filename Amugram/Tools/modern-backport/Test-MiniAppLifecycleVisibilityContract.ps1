$ErrorActionPreference = 'Stop'
$page = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppPage.cs') -Raw

foreach ($token in @(
    'AttachWindowVisibility();',
    'window.VisibilityChanged += WindowVisibilityChanged;',
    'window.VisibilityChanged -= WindowVisibilityChanged;',
    'e.Visible == _miniAppWindowVisible',
    '_miniAppWindowVisible = e.Visible;',
    'SendEvent(e.Visible ? "activated" : "deactivated", "null");',
    'Window.Current.VisibilityChanged -= WindowVisibilityChanged;',
    '_visibilityHandlerAttached = false;'
)) {
    if (-not $page.Contains($token)) {
        throw "Missing Mini App visibility lifecycle contract: $token"
    }
}

$navigatedFrom = $page.IndexOf('protected override void OnNavigatedFrom')
$detach = $page.IndexOf('Window.Current.VisibilityChanged -= WindowVisibilityChanged;', $navigatedFrom)
$clearOrigin = $page.IndexOf('_origin = null;', $navigatedFrom)
if ($navigatedFrom -lt 0 -or $detach -lt $navigatedFrom -or $clearOrigin -lt $detach) {
    throw 'Visibility handler must detach before the Mini App origin is cleared.'
}

Write-Output 'PASS: Mini App visibility lifecycle transitions and navigation cleanup.'
