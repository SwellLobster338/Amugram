$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppQrScanner.cs') -Raw
if ($source -notmatch 'MiniAppQrScanner\(string promptText, Action<string> onCode\)' -or $source -notmatch 'internal void CloseScanner\(\)') { throw 'Scanner instance API missing.' }
if ($source -notmatch 'result\.Text != _lastCode' -or $source -notmatch '_onCode\?\.Invoke\(result\.Text\)') { throw 'Duplicate scan suppression missing.' }
if ($source -notmatch 'finally[\s\S]*?StopPreviewAsync\(\)' -or $source -notmatch 'CloseScanner\(\)[\s\S]*?_stop\.Cancel\(\)') { throw 'Camera cancellation or cleanup missing.' }
$page = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppPage.cs') -Raw
foreach ($token in @('web_app_close_scan_qr_popup', 'new MiniAppQrScanner(', 'qr_text_received', 'scan_qr_popup_closed', '_qrClosedByApp', 'CloseMiniAppQrScanner()')) {
    if (!$page.Contains($token)) { throw "QR bridge contract missing: $token" }
}
if ($page -notmatch 'void CancelMiniAppPendingActions\(\)[\s\S]{0,250}CloseMiniAppQrScanner\(\)') { throw 'Navigation must close the scanner.' }
'QR scanner lifecycle contracts passed.'
