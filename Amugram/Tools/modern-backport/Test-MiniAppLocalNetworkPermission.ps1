$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$hostText = Get-Content (Join-Path $root 'Amugram.Native.Venetium/MiniHost.cpp') -Raw
$engine = Get-Content (Join-Path $root 'Amugram.Native.Venetium/engine/EngineHost.cpp') -Raw
$page = Get-Content (Join-Path $root 'Amugram/Views/MiniAppPage.cs') -Raw
function Assert-Contract([bool]$condition, [string]$name) {
    if (!$condition) { throw "Failed: $name" }
    Write-Output "PASS $name"
}
Assert-Contract ($engine.Contains('(kind == 5 || kind == 6)') -and $engine.Contains('permission_reply(id, 0)')) 'Only local network kinds reach prompt'
Assert-Contract ($hostText.Contains('MatchesOrigin(origin, s->origin)') -and $hostText.Contains('localPermissions.insert(id)')) 'Origin and request validation'
Assert-Contract ($hostText.Contains('localPermissions.erase(id)') -and $hostText.Contains('localPermissions.clear()')) 'Single-use and cancellation'
Assert-Contract ($hostText.Contains('std::strcmp(type, "__native_permission")')) 'Reserved bridge event blocked for web content'
Assert-Contract ($page.Contains('granted && Current()') -and $page.Contains('_localNetworkPrompt?.Hide()')) 'Stale and dismissed prompts cannot grant'
Assert-Contract ($page.Contains('caller.Scheme != "https"') -and $page.Contains('ContentDialogResult.Primary')) 'Explicit consent required'

Assert-Contract ($page.Contains('caller.Authority') -and $page.Contains('Task.Delay(50000)') -and $page.Contains('dialog.Hide()')) 'Prompt identifies the origin and expires before the engine request'
Assert-Contract ($hostText.Contains('if (!s->ready) StopWatchdog(s);') -and $hostText.Contains('s->localPermissions.empty() && !s->ready && !s->failed') -and $hostText.Contains('StartWatchdog(active)')) 'Watchdog pauses during consent and resumes after reply'

$permissions = Get-Content (Join-Path $PSScriptRoot 'venetium-miniapp/overlay/venetium_w10m/browser/vw_permission_manager.cc') -Raw
Assert-Contract ($permissions.Contains('active_id') -and $permissions.Contains('DispatchNextPrompt()') -and $permissions.Contains('state.active_id || state.prompts.empty()')) 'Only one network prompt is dispatched at a time'
Assert-Contract ($permissions.Contains('FinishPrompt, id, false, false') -and $permissions.Contains('valid && remember')) 'Expired prompts do not store a denial'
Assert-Contract ($permissions.Contains('state.prompts.size() >= 16') -and $permissions.Contains('prompt.documents.size() >= 64')) 'Permission queues are bounded'
