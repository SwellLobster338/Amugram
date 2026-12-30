$ErrorActionPreference = 'Stop'
$scanner = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppQrScanner.cs') -Raw
$page = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppPage.cs') -Raw
$en = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Strings/en/Resources.resw') -Raw
$ru = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Strings/ru/Resources.resw') -Raw
if (!$scanner.Contains('Title = Amugram.Strings.Resources.AuthAnotherClientScan;')) { throw 'Mini App QR scanner title is not localized.' }
foreach ($resources in @($en, $ru)) {
    if (!$resources.Contains('<data name="AuthAnotherClientScan"')) { throw 'Localized QR scanner title resource is missing.' }
}
if ($scanner.Contains('Title = "Scan QR code";')) { throw 'Hardcoded English scanner title remains.' }
foreach ($token in @('ScanAsync(string promptText = null)', 'internal MiniAppQrScanner(string promptText, Action<string> onCode)', '_prompt.Text = promptText;', 'TextWrapping = TextWrapping.Wrap')) {
    if (!$scanner.Contains($token)) { throw "Mini App QR popup prompt rendering is missing: $token" }
}
foreach ($token in @('requestedText.Length <= 64', 'new MiniAppQrScanner(promptText, value =>')) {
    if (!$page.Contains($token)) { throw "Mini App showScanQrPopup text contract is missing: $token" }
}
Write-Output 'PASS: Mini App QR scanner title is localized and the bounded showScanQrPopup prompt is rendered as text.'
