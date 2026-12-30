$ErrorActionPreference = 'Stop'
$page = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppPage.cs') -Raw
foreach ($token in @('web_app_request_safe_area', 'safe_area_changed', 'web_app_request_content_safe_area', 'content_safe_area_changed', '{\"top\":0,\"right\":0,\"bottom\":0,\"left\":0}')) {
    if (!$page.Contains($token)) { throw "Missing safe-area bridge contract: $token" }
}
if (!$page.Contains('Grid.SetRow(_settingsBar, 0)') -or !$page.Contains('Grid.SetRow(_web, 1)') -or !$page.Contains('Grid.SetRow(_buttonBar, 2)')) {
    throw 'Safe-area zero values require non-overlapping settings, WebView and button rows.'
}
$safeStart = $page.IndexOf('if (type == "web_app_request_safe_area")')
$safeEnd = $page.IndexOf('if (type == "web_app_check_location")', $safeStart)
if ($safeStart -lt 0 -or $safeEnd -lt 0) { throw 'Safe-area event handler boundary is missing.' }
$safeBody = $page.Substring($safeStart, $safeEnd - $safeStart)
if ($safeBody -match 'top[^\r\n]*[1-9]|right[^\r\n]*[1-9]|bottom[^\r\n]*[1-9]|left[^\r\n]*[1-9]') {
    throw 'Safe-area insets must stay zero until measurable host overlap/cutout geometry exists.'
}
Write-Output 'PASS: Mini App safe-area reply names, zero-inset geometry and non-overlapping host layout.'
