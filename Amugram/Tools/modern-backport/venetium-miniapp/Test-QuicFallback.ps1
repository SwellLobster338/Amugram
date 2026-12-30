$ErrorActionPreference = 'Stop'
$header = Get-Content -Raw (Join-Path $PSScriptRoot 'overlay/venetium_w10m/browser/vw_browser_client.h')
$source = Get-Content -Raw (Join-Path $PSScriptRoot 'overlay/venetium_w10m/browser/vw_browser_client.cc')
if ($header -notmatch 'OnNetworkServiceCreated\(\s*network::mojom::NetworkService\* network_service\) override') { throw 'Missing override' }
$callback = [regex]::Match($source, 'void VwContentBrowserClient::OnNetworkServiceCreated\([^}]+\}')
if (!$callback.Success -or $callback.Value -notmatch 'network_service->DisableQuic\(\);') { throw 'Missing QUIC fallback' }
if ($callback.Value -match 'GetNetworkService\(') { throw 'Reentrant network service access' }
$manifest = Get-Content -Raw (Join-Path $PSScriptRoot 'manifest.json') | ConvertFrom-Json
foreach ($file in @('vw_browser_client.h','vw_browser_client.cc')) {
    $key = "venetium_w10m/browser/$file"
    $hash = (Get-FileHash (Join-Path $PSScriptRoot "overlay/$key")).Hash
    if ($hash -ne $manifest.$key) { throw "Hash mismatch: $key" }
}
Write-Output 'PASS: non-reentrant QUIC disable and browser client overlay hashes.'
