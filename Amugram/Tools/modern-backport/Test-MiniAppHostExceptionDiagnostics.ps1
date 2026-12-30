$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$native = Join-Path $root 'Amugram.Native.Venetium'
$diagnostics = [IO.File]::ReadAllText((Join-Path $native 'MiniExceptionDiagnostics.h'))
$hostSource = [IO.File]::ReadAllText((Join-Path $native 'MiniHost.cpp'))
$engineHost = [IO.File]::ReadAllText((Join-Path $native 'engine/EngineHost.cpp'))

function Assert-DiagnosticPattern([string]$source, [string]$pattern, [string]$description) {
    if ($source -notmatch $pattern) { throw "Missing diagnostic contract: $description" }
}

Assert-DiagnosticPattern $diagnostics 'add\s*\(\s*1\s*,\s*callback\s*\)' 'first-priority VEH registration'
Assert-DiagnosticPattern $diagnostics 'EXCEPTION_CONTINUE_SEARCH' 'do not consume exceptions'
Assert-DiagnosticPattern $diagnostics 'ContextRecord' 'exception context'
foreach ($register in @('Pc', 'Lr', 'Sp')) {
    Assert-DiagnosticPattern $diagnostics ("(?:->|\.)\s*" + $register + '\b') "ARM $register"
}
foreach ($code in @('C0000005', '80000003', 'C000001D', 'C00000FD', 'C0000409', 'E06D7363')) {
    Assert-DiagnosticPattern $diagnostics ("0x" + $code + '(?![0-9a-f])') "exception code $code"
}
Assert-DiagnosticPattern $diagnostics '(?:ReadProcessMemory|__try)' 'guarded stack reads'
if ($diagnostics -match '__try') {
    Assert-DiagnosticPattern $diagnostics '__except' 'SEH protection for stack reads'
}
Assert-DiagnosticPattern $diagnostics '\b(?:16|24|32)(?:u|ul|ull)?\b' 'bounded stack capture'
Assert-DiagnosticPattern $diagnostics 'WriteFile\s*\(' 'native file writes'
Assert-DiagnosticPattern $diagnostics 'FlushFileBuffers\s*\(' 'flush diagnostic records'
Assert-DiagnosticPattern $diagnostics 'CreateFile(?:2|W)\s*\(' 'open local diagnostic file'
Assert-DiagnosticPattern $diagnostics 'InstallMiniExceptionDiagnostics\s*\(' 'install entry point'
Assert-DiagnosticPattern $diagnostics 'RefreshMiniExceptionModules\s*\(' 'module refresh entry point'
Assert-DiagnosticPattern $hostSource '#include\s*[<"]MiniExceptionDiagnostics\.h[>"]' 'host includes diagnostics'
Assert-DiagnosticPattern $hostSource 'InstallMiniExceptionDiagnostics\s*\(' 'host installs diagnostics'
Assert-DiagnosticPattern ($hostSource + $engineHost) 'RefreshMiniExceptionModules\s*\(' 'refresh modules after engine load'
Write-Output 'PASS: Mini App host exception diagnostic source contracts. Runtime verification is required.'
