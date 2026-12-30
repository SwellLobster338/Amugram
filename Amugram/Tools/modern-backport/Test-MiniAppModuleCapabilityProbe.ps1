$ErrorActionPreference = 'Stop'
$page = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppPage.cs') -Raw

foreach ($token in @(
    'ms=window.HTMLScriptElement',
    "'noModule'in mt?'yes':'no'",
    "typeof ms.supports==='function'",
    "ms.supports('module')?'yes':'no'",
    "msp='na'",
    'fields.Length != 26',
    'module_no_module=',
    'module_support_api='
)) {
    if (-not $page.Contains($token)) {
        throw "Missing safe Mini App module capability probe: $token"
    }
}

 $probeStart = $page.IndexOf('private async void TraceDocumentState')
$probeEnd = $page.IndexOf('private async void ProbeInlineModuleExecution', $probeStart)
if ($probeStart -lt 0 -or $probeEnd -lt 0) { throw 'Mini App document diagnostic boundary is missing.' }
$probe = $page.Substring($probeStart, $probeEnd - $probeStart)
foreach ($forbidden in @('createElement(''script'').text=', 'appendChild(', 'fetch(', 'XMLHttpRequest(')) {
    if ($probe.Contains($forbidden)) {
        throw "Capability observation must not execute a page-provided module or request network data: $forbidden"
    }
}

Write-Output 'PASS: Mini App module support is observed through standard capability signals without injecting code or making network requests.'
