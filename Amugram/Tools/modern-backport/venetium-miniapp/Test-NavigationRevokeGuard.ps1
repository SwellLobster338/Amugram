$ErrorActionPreference = 'Stop'
$sourcePath = Join-Path $PSScriptRoot 'overlay/venetium_w10m/browser/vw_tab.cc'
$source = [IO.File]::ReadAllText($sourcePath)
$start = $source.IndexOf('void VwTab::DidStartNavigation(')
$end = $source.IndexOf('void VwTab::DidRedirectNavigation(', $start)
if ($start -lt 0 -or $end -le $start) { throw 'Navigation handler not found.' }
$handler = $source.Substring($start, $end - $start)
$guard = 'if\s*\(\s*navigation_handle->IsInPrimaryMainFrame\(\)\s*&&\s*!navigation_handle->IsSameDocument\(\)\s*&&\s*webapp_frame_remote_\.is_bound\(\)\s*\)\s*\{'
$match = [regex]::Match($handler, $guard)
if (!$match.Success) { throw 'Revocation must require a new primary main-frame document.' }
$revoke = $handler.IndexOf('webapp_frame_remote_->RevokeDocument(')
$state = $handler.IndexOf('webapp_document_state_.NavigationStarted(')
if ($revoke -le $match.Index -or $state -le $revoke) { throw 'Unexpected revocation ordering.' }
$manifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'manifest.json') -Raw | ConvertFrom-Json
$actual = (Get-FileHash -LiteralPath $sourcePath -Algorithm SHA256).Hash
if ($actual -ne $manifest.'venetium_w10m/browser/vw_tab.cc') { throw 'Overlay manifest hash mismatch.' }
Write-Output 'PASS: subframes and same-document navigations cannot revoke the primary bridge; manifest hash matches.'