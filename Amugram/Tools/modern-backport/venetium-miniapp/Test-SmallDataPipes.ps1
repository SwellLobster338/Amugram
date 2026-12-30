$ErrorActionPreference = 'Stop'
$relative = 'services/network/public/cpp/loading_params.cc'
$source = Join-Path (Join-Path $PSScriptRoot 'overlay') $relative
$manifest = Get-Content (Join-Path $PSScriptRoot 'manifest.json') -Raw | ConvertFrom-Json
$expected = $manifest.PSObject.Properties[$relative].Value
if ((Get-FileHash $source -Algorithm SHA256).Hash -ne $expected) {
    throw 'Network loading overlay hash mismatch.'
}
$code = Get-Content $source -Raw
foreach ($token in 'BUILDFLAG(IS_WIN) && defined(ARCH_CPU_ARMEL)',
    'HasSwitch("vw-small-data-pipes")', 'constexpr uint32_t kMiniAppDataPipeSize = 64 * 1024',
    'static_assert(kMiniAppDataPipeSize >= net::kMaxBytesToSniff)',
    'constexpr uint32_t kDefaultDataPipeAllocationSize = 512 * 1024',
    'return kDefaultDataPipeAllocationSize;') {
    if (!$code.Contains($token)) { throw "Missing data pipe contract: $token" }
}
$guard = $code.IndexOf('HasSwitch("vw-small-data-pipes")')
$upstream = $code.IndexOf('#if BUILDFLAG(IS_CHROMEOS) || defined(ARCH_CPU_32_BITS)')
if ($guard -lt 0 -or $upstream -le $guard) { throw 'Opt-in must precede the upstream fallback.' }
Write-Output 'PASS: Windows ARM32 data pipe reduction is opt-in and preserves MIME sniffing.'
