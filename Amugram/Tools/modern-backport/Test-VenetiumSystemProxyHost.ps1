$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$hostText = Get-Content (Join-Path $root 'Amugram.Native.Venetium/engine/EngineHost.cpp') -Raw
$proxy = Get-Content (Join-Path $root 'Amugram.Native.Venetium/engine/SystemProxy.h') -Raw
function Assert-Contract([bool]$condition, [string]$name) {
    if (!$condition) { throw "Failed: $name" }
    Write-Output "PASS $name"
}
Assert-Contract ($hostText.Contains('venetium_w10m_set_system_proxy_callback') -and $hostText.Contains('venetium_w10m_system_proxy_reply') -and $hostText.IndexOf('setProxy(&EngineHost::OnSystemProxy)') -lt $hostText.IndexOf('bool EngineHost::Start(')) 'Proxy callback registered before start'
Assert-Contract ($hostText.Contains('MB_ERR_INVALID_CHARS') -and $hostText.Contains('strnlen_s(url, 8193)')) 'Bounded strict UTF-8 input'
Assert-Contract ($proxy.Contains('GetProxyConfigurationAsync(uri)') -and $proxy.Contains('config.ProxyUris()')) 'Per-URL Windows resolution'
Assert-Contract ($proxy.Contains('if (config.CanConnectDirectly()) append("DIRECT")')) 'Direct only when Windows permits'
Assert-Contract ($proxy.Contains('pending.size() < 16') -and $proxy.Contains('std::chrono::seconds(8)') -and $proxy.Contains('operation.Cancel()')) 'Bounded requests and timeout cancellation'
Assert-Contract ($proxy.Contains('request->done.exchange(true)') -and $proxy.Contains('enabled = false') -and $hostText.Contains('system_proxy::Stop()')) 'Single completion and shutdown cancellation'
Assert-Contract ($proxy.Contains('uri.UserName()') -and $proxy.Contains('uri.Password()') -and $proxy.Contains('result.empty() ? nullptr')) 'Reject credentials and fail closed'

Assert-Contract ($proxy.Contains('std::mutex resources') -and $proxy.Contains('lock(request->resources)') -and $proxy.Contains('if (!published)')) 'Synchronized resource publication and cancellation'
Assert-Contract ($proxy.Contains('scheme == L"ws"') -and $proxy.Contains('L"http" + url.substr(colon)') -and $proxy.Contains('scheme == L"wss"') -and $proxy.Contains('L"https" + url.substr(colon)')) 'WebSocket proxy scheme mapping'