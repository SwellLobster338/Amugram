# Verify the narrowly scoped mobile network retry remains in the engine overlay.
$ErrorActionPreference = 'Stop'
$relative = 'net/http/http_network_transaction.cc'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot "overlay/$relative"))
$manifest = Get-Content (Join-Path $PSScriptRoot 'manifest.json') -Raw | ConvertFrom-Json
if ((Get-FileHash (Join-Path $PSScriptRoot "overlay/$relative")).Hash -ne $manifest.$relative) { throw 'Hash mismatch' }
foreach ($condition in @('error == ERR_CONNECTION_RESET', 'request_->method == "GET"', '!request_->upload_data_stream', '!GetResponseHeaders()', 'retry_attempts_on_connection_errors_ == 0', 'ShouldResendRequest() ||')) {
    if (!$source.Contains($condition)) { throw "Missing condition: $condition" }
}
Write-Output 'PASS: bodyless GET reset retry is bounded before response headers.'
