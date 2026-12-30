$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$engine = [IO.File]::ReadAllText((Join-Path $root 'Amugram.Native.Venetium\engine\EngineHost.cpp'))
$hostText = [IO.File]::ReadAllText((Join-Path $root 'Amugram.Native.Venetium\MiniHost.cpp'))
$header = [IO.File]::ReadAllText((Join-Path $root 'Amugram.Native.Venetium\MiniPresentationTrace.h'))
$categories = @('dns','offline','timeout','connection','tls','certificate','proxy','blocked','aborted','network_other','http_4xx','http_5xx','http_other')
for ($i=0; $i -lt $categories.Count; $i++) {
    for ($sdk=0; $sdk -le 1; $sdk++) {
        $entry = '{"webapp: script failure=' + $categories[$i] + ' sdk=' + $sdk + '", ' + $i + ', ' + $sdk + '}'
        if (!$engine.Contains($entry)) { throw "Missing exact script mapping $i/$sdk" }
        $output = '"webapp_script_' + $categories[$i] + '_sdk' + $sdk + '\r\n"'
        if (!$hostText.Contains($output)) { throw "Missing fixed script output $i/$sdk" }
    }
}
foreach ($s in @('std::strcmp(line, entry.text) == 0', 'TraceMiniScriptDiagnostic(entry.category, entry.sdk)')) {
    if (!$engine.Contains($s)) { throw "Missing exact-match boundary: $s" }
}
foreach ($s in @('category >= sizeof(lines)', 'scriptDiagnosticMask.fetch_or(bit)', 'scriptDiagnosticMask.store(0)')) {
    if (!$hostText.Contains($s)) { throw "Missing bounded trace guard: $s" }
}
if (!$header.Contains('void TraceMiniScriptDiagnostic(unsigned category, bool sdk);')) { throw 'Missing fixed API' }
Write-Output 'Mini App script diagnostic contract passed'
