$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$source = [IO.File]::ReadAllText((Join-Path $root 'Amugram.Native.Venetium/MiniExitDiagnostics.h'))

function Assert-ExitDiagnostic([string]$pattern, [string]$description) {
    if ($source -notmatch $pattern) { throw "Missing exit diagnostic contract: $description" }
}

Assert-ExitDiagnostic 'equals\("ExitProcess"\)' 'named ExitProcess import'
Assert-ExitDiagnostic 'equals\("TerminateProcess"\)' 'named TerminateProcess import'
Assert-ExitDiagnostic 'IMAGE_DIRECTORY_ENTRY_IMPORT' 'static imports only'
Assert-ExitDiagnostic 'VirtualProtectFromApp\([^;]+PAGE_READWRITE' 'temporary writable import page'
Assert-ExitDiagnostic 'InterlockedCompareExchangePointer' 'conditional atomic replacement'
Assert-ExitDiagnostic 'VirtualProtectFromApp\([^;]+protection' 'restore original protection'
Assert-ExitDiagnostic 'RtlCaptureStackBackTrace\(0,\s*32' 'bounded stack capture'
Assert-ExitDiagnostic 'VirtualQuery\(' 'identify image allocation base'
Assert-ExitDiagnostic 'GetModuleFileNameW\(' 'module names'
Assert-ExitDiagnostic 'WriteFile\(' 'native write'
Assert-ExitDiagnostic 'FlushFileBuffers\(' 'flush before forwarding'
if ($source.IndexOf('WriteFile(') -lt 0 -or
    $source.IndexOf('WriteFile(') -gt $source.IndexOf('RtlCaptureStackBackTrace(')) {
    throw 'Exit entry must be written before stack capture.'
}
Assert-ExitDiagnostic 'Record\(''E'',\s*code,\s*''S''\)[\s\S]*?originals\[M\]\[WinExit\]' 'forward original ExitProcess'
Assert-ExitDiagnostic 'GetProcessId\(process\)[\s\S]*?GetCurrentProcessId\(\)' 'distinguish termination target'
Assert-ExitDiagnostic 'SetLastError\(lastError\)[\s\S]*?originals\[M\]\[WinTerminate\]' 'preserve and forward original TerminateProcess'
foreach ($name in @('exit', '_exit', 'abort', 'NtTerminateProcess', 'RtlExitUserProcess')) {
    Assert-ExitDiagnostic ([regex]::Escape('equals("' + $name + '")')) "named $name import"
}
Assert-ExitDiagnostic 'ReadWord\(stackAnchor' 'bounded stack anchor words'
Assert-ExitDiagnostic 'CaptureMiniDiagnosticSp\(\)' 'ARM32 stack pointer capture'
Assert-ExitDiagnostic 'FindUcrtImage\(' 'resolved CRT image identification'
Assert-ExitDiagnostic '__try[\s\S]*?__except' 'guarded stack reads'
if ($source -match 'code\s*(!=|==)\s*1') { throw 'Exit code filtering hides other termination paths.' }
Assert-ExitDiagnostic 'unsigned matched; unsigned patched; unsigned failed; DWORD lastError' 'report installation result'
$hostSource = [IO.File]::ReadAllText((Join-Path $root 'Amugram.Native.Venetium/engine/EngineHost.cpp'))
if ($hostSource -notmatch 'mini_exit_diagnostics::Install\(\s*crtModule,\s*mini_exit_diagnostics::logFile,\s*6\)') {
    throw 'Missing CRT import diagnostics.'
}
if ($hostSource -notmatch "Record\('D',\s*0,\s*'S'\)") {
    throw 'Missing non-terminating diagnostic probe.'
}
foreach ($module in @('libEGL.dll', 'libGLESv2.dll')) {
    if (-not $hostSource.Contains($module)) { throw "Missing ANGLE import coverage: $module" }
}
if ($hostSource -notmatch 'mini_exit_diagnostics::Install\(angleModules\[i\]') {
    throw 'Missing ANGLE IAT installation.'
}
Assert-ExitDiagnostic 'originals\[M\]\[NtTerminate\]' 'forward original NtTerminateProcess'
foreach ($module in @('Telegram.Td.dll', 'Amugram.dll')) {
    if (-not $hostSource.Contains($module)) { throw "Missing application module coverage: $module" }
}
if ($hostSource -notmatch 'mini_exit_diagnostics::Install\(applicationModules\[i\][\s\S]*?i \+ 4\)') {
    throw 'Missing application module IAT installation.'
}
if ($hostSource -notmatch 'mini_exit_diagnostics::Install\(static_cast<HMODULE>\(hostInfo.AllocationBase\)') {
    throw 'Missing native host IAT installation.'
}
Write-Output 'PASS: Mini App exit diagnostic source contracts.'
