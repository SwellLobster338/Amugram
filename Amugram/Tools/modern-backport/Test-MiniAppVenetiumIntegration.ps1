param()
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$engine = Join-Path $PSScriptRoot 'venetium-miniapp'
$manifest = Get-Content -LiteralPath (Join-Path $engine 'manifest.json') -Raw | ConvertFrom-Json
foreach ($entry in $manifest.PSObject.Properties) {
    $file = Join-Path (Join-Path $engine 'overlay') $entry.Name
    if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $entry.Value) {
        throw "Engine overlay hash mismatch: $($entry.Name)"
    }
}
$checks = @{
    'Amugram\Views\MiniAppPage.cs' = @('VENETIUM_MINIAPP','NativeStartupFailed','NativeWebEvent','SendTheme(); SendViewport(true)')
    'Amugram.Native.Venetium\MiniHost.cpp' = @('StopWatchdog','MarkReady','MiniSetApplicationSuspended(bool suspended)','app_state(suspended ? 1 : 0)','MiniAppPressureLevel(usage, limit)','memory_pressure(level)','webapp_authorize_origin','webapp_send_event')
    'Tools\modern-backport\venetium-miniapp\overlay\venetium_w10m\browser\vw_webapp_host.cc' = @('RenderFrameHost::FromID','AcceptWebAppPostEvent')
    'Tools\modern-backport\venetium-miniapp\overlay\venetium_w10m\browser\webapp_document_state.cc' = @('IsCanonicalHttps','NavigationStarted','PrepareCommit','Accepts')
    'Tools\modern-backport\venetium-miniapp\overlay\venetium_w10m\renderer\vw_webapp_frame_observer.cc' = @('DidCreateScriptContext','world_id != 0','CurrentOrigin','Telegram','PostEvent','QueueInitialState','RetryInitialStates','pending_initial_states_.erase(event_type)')
    'Tools\modern-backport\AmugramVenetiumRuntime.targets' = @('VENETIUM_MINIAPP','Amugram.Native.Venetium','venetium_engine.dll')
}
foreach ($entry in $checks.GetEnumerator()) {
    $text = Get-Content -LiteralPath (Join-Path $root $entry.Key) -Raw
    foreach ($contract in $entry.Value) {
        if (!$text.Contains($contract)) { throw "Missing $contract in $($entry.Key)" }
    }
}
$main = Get-Content -LiteralPath (Join-Path $engine 'overlay\venetium_w10m\app\vw_main.cc') -Raw
$tab = Get-Content -LiteralPath (Join-Path $engine 'overlay\venetium_w10m\browser\vw_tab.cc') -Raw
$renderer = Get-Content -LiteralPath (Join-Path $engine 'overlay\venetium_w10m\renderer\vw_webapp_frame_observer.cc') -Raw
if (!$renderer.Contains('bridge_data_.Reset(isolate, bridge_data)') -or
    !$renderer.Contains('bridge_data_.Get(isolate_)->SetAlignedPointerInInternalField(') -or
    !$renderer.Contains('self->context_.Get(info.GetIsolate()) != info.GetIsolate()->GetCurrentContext()') -or
    $renderer.Contains('v8::External::New(isolate, this, v8::kExternalPointerTypeTagDefault)')) {
    throw 'The bridge must invalidate retained callbacks when the authorized document is released.'
}
if (!$tab.Contains('info.net_error == net::ERR_BLOCKED_BY_LOCAL_NETWORK_ACCESS_CHECKS') -or
    !$tab.Contains('IsOfficialTelegramSdk(info.original_url)') -or
    !$tab.Contains('AllowBundledSdk(current->token.ToString())') -or
    !$renderer.Contains('token != active_token_') -or
    !$renderer.Contains('!bundled_sdk_allowed_ || bundled_sdk_running_') -or
    !(Test-Path -LiteralPath (Join-Path $engine 'THIRD_PARTY_NOTICES.txt'))) {
    throw 'The packaged SDK must require a browser-authorized local-network failure and a matching document.'
}
$watchInclude = $main.IndexOf('#include "venetium_w10m/browser/vw_hang_watch.h"')
$chromeBranch = $main.IndexOf('#if defined(VW_CHROME_INTERFACE)')
if ($watchInclude -lt 0 -or $chromeBranch -lt 0 -or $watchInclude -gt $chromeBranch) {
    throw 'The Mini Apps target must include the shared hang-watch declarations without enabling the Chrome interface.'
}
$windowManager = Get-Content -LiteralPath (Join-Path $engine 'overlay\venetium_w10m\browser\vw_window_manager.cc') -Raw
$windowManagerHeader = Get-Content -LiteralPath (Join-Path $engine 'overlay\venetium_w10m\browser\vw_window_manager.h') -Raw
if ($windowManager -notmatch '(?s)#if defined\(VW_CHROME_INTERFACE\)\s+#include "ui/views/corewm/tooltip_aura.h"\s+#include "ui/views/corewm/tooltip_controller.h"\s+#include "ui/wm/public/tooltip_client.h"\s+#endif' -or
    $windowManager -notmatch '(?s)#if defined\(VW_CHROME_INTERFACE\)\s+tooltips_ = std::make_unique<views::corewm::TooltipController>.*?#endif' -or
    $windowManager -notmatch '(?s)#if defined\(VW_CHROME_INTERFACE\)\s+root_->RemovePreTargetHandler\(tooltips_\.get\(\)\);.*?#endif' -or
    $windowManagerHeader -notmatch '(?s)#if defined\(VW_CHROME_INTERFACE\)\s+std::unique_ptr<views::corewm::TooltipController> tooltips_;\s+#endif') {
    throw 'Chrome-only tooltip UI must be gated out of the minimal Mini Apps engine target.'
}
Write-Output "PASS: $(@($manifest.PSObject.Properties).Count) overlay hashes and Mini App integration source contracts. Runtime remains unverified."
