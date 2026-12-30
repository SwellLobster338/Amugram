$ErrorActionPreference = 'Stop'
$overlay = Join-Path $PSScriptRoot 'overlay'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$tab = [IO.File]::ReadAllText((Join-Path $overlay 'venetium_w10m/browser/vw_tab.cc'))
$header = [IO.File]::ReadAllText((Join-Path $overlay 'venetium_w10m/browser/vw_tab.h'))
$engine = [IO.File]::ReadAllText((Join-Path $root 'Amugram.Native.Venetium/engine/EngineHost.cpp'))
$hostSource = [IO.File]::ReadAllText((Join-Path $root 'Amugram.Native.Venetium/MiniHost.cpp'))
foreach ($guard in @('info.net_error < 0','info.net_error >= -999','net::IsOkOrDefinedError(info.net_error)','diagnostic_net_error_count_ < 8','diagnostic_net_errors_[i] == key','NoteF("webapp: script net=%d origin=%s", info.net_error, relations[relation])')) {
    if (!$tab.Contains($guard)) { throw "Missing overlay guard $guard" }
}
foreach ($guard in @('diagnostic_net_errors_[8]','diagnostic_net_error_count_')) {
    if (!$header.Contains($guard)) { throw "Missing bounded state $guard" }
}
foreach ($guard in @('IsKnownNetError(magnitude)','digits < 3',"*cursor < '1'","*cursor > '9'",'std::strcmp(cursor, " origin=same")','std::strcmp(cursor, " origin=cross")','std::strcmp(cursor, " origin=unknown")')) {
    if (!$engine.Contains($guard)) { throw "Missing parser guard $guard" }
}
foreach ($guard in @('error >= 0 || error < -999 || relation >= 3','netDiagnosticCount >= 8','netDiagnosticKeys[i] == key','"webapp_script_net_%d_%s')) {
    if (!$hostSource.Contains($guard)) { throw "Missing trace guard $guard" }
}
$bits = [regex]::Match($engine, 'static constexpr uint32_t known\[32\] = \{([^}]+)\}')
if (!$bits.Success) { throw 'Missing known-error whitelist' }
$words = @([regex]::Matches($bits.Groups[1].Value, '0x([0-9A-F]{8})u') | ForEach-Object { [Convert]::ToUInt32($_.Groups[1].Value, 16) })
if ($words.Count -ne 32) { throw 'Invalid whitelist size' }
foreach ($n in @(2, 105, 106, 109, 906)) {
    if (($words[($n -shr 5)] -band ([uint32]1 -shl ($n % 32))) -eq 0) { throw "Missing known error -$n" }
}
foreach ($n in @(0, 999)) {
    if (($words[($n -shr 5)] -band ([uint32]1 -shl ($n % 32))) -ne 0) { throw "Unexpected error -$n" }
}
$manifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'manifest.json') -Raw | ConvertFrom-Json
foreach ($file in @('venetium_w10m/browser/vw_tab.cc','venetium_w10m/browser/vw_tab.h')) {
    if ((Get-FileHash -LiteralPath (Join-Path $overlay $file) -Algorithm SHA256).Hash -ne $manifest.$file) { throw "Hash mismatch: $file" }
}
Write-Output 'PASS: defined network codes, strict parsing, bounded traces and overlay hashes.'
