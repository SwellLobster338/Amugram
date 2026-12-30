$ErrorActionPreference = 'Stop'
$overlay = Join-Path $PSScriptRoot 'overlay'
$cc = [IO.File]::ReadAllText((Join-Path $overlay 'venetium_w10m/browser/vw_tab.cc'))
$h = [IO.File]::ReadAllText((Join-Path $overlay 'venetium_w10m/browser/vw_tab.h'))
foreach ($guard in @('info.net_error == net::ERR_CONNECTION_RESET','!resource_origin.IsSameOriginWith(document_origin)','current->token == *initial_document_token_','!initial_retry_attempted_','!initial_page_event_seen_','!entry->GetHasPostData()','GetPendingEntry()','base::Seconds(2)','weak_factory_.GetWeakPtr()','GetLastInteractionTimeTicks() != initial_interaction_','current->token != *initial_document_token_','entry->GetUniqueID() != retry_entry_id_','/*check_for_repost=*/true','initial_retry_timer_.Stop()','initial_page_event_seen_ = true')) {
    if (!$cc.Contains($guard)) { throw "Missing retry guard $guard" }
}
foreach ($guard in @('bool initial_retry_attempted_ = false','base::OneShotTimer initial_retry_timer_','base::WeakPtrFactory<VwTab> weak_factory_')) {
    if (!$h.Contains($guard)) { throw "Missing lifetime guard $guard" }
}
foreach ($guard in @('!navigation_handle->GetURL().IsAboutBlank()','NoteRetrySkip(1)','NoteRetrySkip(2)','NoteRetrySkip(3)','NoteRetrySkip(5)','NoteRetrySkip(6)','NoteRetrySkip(7)','NoteRetrySkip(8)','retry_skip_noted_')) {
    if (!$cc.Contains($guard) -and !$h.Contains($guard)) { throw "Missing bootstrap/skip guard $guard" }
}
foreach ($stage in @('initial retry scheduled','initial retry cancelled','initial retry reset')) {
    if (!$cc.Contains('Note("webapp: ' + $stage + '")')) { throw "Missing retry stage $stage" }
}
if ($cc.Contains('void VwTab::DOMContentLoaded') -or $cc.Contains('!contents_->IsLoading()')) {
    throw 'A completed document must still be eligible for an explicit script reset retry'
}
foreach ($guard in @('contents_->GetLastInteractionTimeTicks() == initial_interaction_','contents_->GetLastInteractionTimeTicks() != initial_interaction_','initial_page_event_seen_ = true;','if (initial_retry_timer_.IsRunning())')) {
    if (!$cc.Contains($guard)) { throw "Missing interaction or event guard $guard" }
}
if ([regex]::Matches($cc, 'initial_retry_attempted_ = true;').Count -ne 1) { throw 'Retry must be one-shot' }
if ([regex]::Matches($cc, 'controller.Reload\(content::ReloadType::NORMAL, /\*check_for_repost=\*/true\)').Count -ne 1) { throw 'Unexpected retry policy' }
$manifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'manifest.json') -Raw | ConvertFrom-Json
foreach ($file in @('venetium_w10m/browser/vw_tab.cc','venetium_w10m/browser/vw_tab.h')) {
    if ((Get-FileHash -LiteralPath (Join-Path $overlay $file) -Algorithm SHA256).Hash -ne $manifest.$file) { throw "Hash mismatch: $file" }
}
Write-Output 'PASS: one-shot initial reset retry, navigation and interaction guards.'
