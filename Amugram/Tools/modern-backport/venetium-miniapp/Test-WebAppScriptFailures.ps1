$ErrorActionPreference = 'Stop'
$overlay = Join-Path $PSScriptRoot 'overlay'
$relative = 'venetium_w10m/browser/vw_tab.cc'
$s = [IO.File]::ReadAllText((Join-Path $overlay $relative))
foreach ($label in @('dns','offline','timeout','connection','tls','certificate','proxy','blocked','aborted','network_other','http_4xx','http_5xx','http_other')) {
    if (!$s.Contains('return "' + $label + '"')) { throw "Missing $label" }
}
foreach ($guard in @('net::ERR_NAME_NOT_RESOLVED','net::ERR_CERT_COMMON_NAME_INVALID','net::ERR_BLOCKED_BY_CSP','diagnostic_script_mask_','IsOfficialTelegramSdk(info.original_url)','url.SchemeIs("https")','url.has_username()','url.has_password()','url.has_port()','url.path() != "/js/telegram-web-app.js"')) {
    if (!$s.Contains($guard)) { throw "Missing guard $guard" }
}
$note = [regex]::Matches($s, 'NoteF\("webapp: script failure=[^;]+;')
if ($note.Count -ne 1 -or $note[0].Value -notmatch '^NoteF\("webapp: script failure=%s sdk=%d", ScriptFailureName\(failure\), sdk\);$') { throw 'Unexpected script diagnostic payload' }
$manifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'manifest.json') -Raw | ConvertFrom-Json
foreach ($file in @($relative, 'venetium_w10m/browser/vw_tab.h')) {
    if ((Get-FileHash -LiteralPath (Join-Path $overlay $file) -Algorithm SHA256).Hash -ne $manifest.$file) { throw "Hash mismatch: $file" }
}
Write-Output 'PASS: fixed network categories, strict SDK flag and hashes.'