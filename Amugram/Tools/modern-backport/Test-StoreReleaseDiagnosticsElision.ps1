#requires -Version 7.2
$ErrorActionPreference = 'Stop'

$root = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$native = [IO.File]::ReadAllText((Join-Path $root 'Amugram/Amugram.Native.Venetium/MiniHost.cpp'))
$project = [IO.File]::ReadAllText((Join-Path $root 'Amugram/Amugram.Native.Venetium/Amugram.Venetium.vcxproj'))
$targets = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'AmugramVenetiumRuntime.targets'))
$build = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Build-AmugramArmRelease.ps1'))

$diagnosticGuard = '#if defined(_DEBUG) || defined(AMUGRAM_NATIVE_DIAGNOSTICS)'
function Get-CppFunctionBody([string]$Source, [string]$Signature) {
    $match = [regex]::Match($Source, [regex]::Escape($Signature))
    if (!$match.Success) { throw "Could not find C++ function $Signature." }
    $open = $Source.IndexOf('{', $match.Index)
    $depth = 0
    for ($i = $open; $i -lt $Source.Length; $i++) {
        if ($Source[$i] -eq '{') { $depth++ }
        elseif ($Source[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $Source.Substring($open, $i - $open + 1) }
        }
    }
    throw "Unbalanced C++ function $Signature."
}
function Get-DiagnosticRegions([string]$Body) {
    return @([regex]::Matches($Body, '(?s)#if defined\(_DEBUG\) \|\| defined\(AMUGRAM_NATIVE_DIAGNOSTICS\)(?<body>.*?)#endif') |
        ForEach-Object { $_.Groups['body'].Value })
}
function Require([bool]$Condition, [string]$Message) {
    if (!$Condition) { throw $Message }
}

$sampling = Get-CppFunctionBody $native 'void StartMemorySampling(const std::shared_ptr<State>& s)'
$samplingRegions = Get-DiagnosticRegions $sampling
$samplingDiagnostics = $samplingRegions -join "`n"
Require ($samplingDiagnostics.Contains('GetAppMemoryReport()') -and
    $samplingDiagnostics.Contains('ReadSystemMemorySnapshot()') -and
    $samplingDiagnostics.Contains('app_commit private=') -and
    $samplingDiagnostics.Contains('system_memory ok=')) 'Quota report and system-memory diagnostic snapshots must compile only for Debug/Diagnostics.'
Require ($samplingDiagnostics.Contains('quotaHighWater') -and
    $samplingDiagnostics.Contains('quota_high_water usage=')) 'Quota high-water sampling state and its record must be diagnostic-only.'
Require ($samplingDiagnostics.Contains('std::make_shared<std::atomic<unsigned>>(0)') -and
    $sampling.Contains('std::shared_ptr<std::atomic<unsigned>> samples;')) 'The diagnostic sample counter must allocate only in Debug/Diagnostics.'
Require ($sampling.Contains('frequentScan = limit && usage >=') -and
    $sampling.Contains('ShouldStopMiniApp(usage, limit, 0)')) 'Store/Release must retain the live quota and hard-floor guard path.'

$memoryStatus = Get-CppFunctionBody $native 'void SendMemoryStatus('
$memoryStatusRegions = Get-DiagnosticRegions $memoryStatus
$memoryStatusDiagnostics = $memoryStatusRegions -join "`n"
Require ($memoryStatusDiagnostics.Contains('process_regions sample=') -and
    $memoryStatusDiagnostics.Contains('allocation_groups sample=') -and
    $memoryStatusDiagnostics.Contains('allocation_types sample=') -and
    $memoryStatusDiagnostics.Contains('memory_status_sent')) 'Address-map record formatting and sample counters must be diagnostic-only.'
Require ($memoryStatus.Contains('CollectAllocationSummary(*enabled)') -and
    $memoryStatus.Contains('sink(megabytes(largest), megabytes(freeBytes), megabytes(usage), megabytes(limit))')) 'The engine memory-status callback must remain active in Store/Release.'

$pressure = Get-CppFunctionBody $native 'void ReportMemoryPressure(const std::shared_ptr<State>& s)'
$pressureDiagnostics = (Get-DiagnosticRegions $pressure) -join "`n"
Require ($pressureDiagnostics.Contains('usage=%llu limit=%llu level=%d') -and
    $pressureDiagnostics.Contains('GetSystemTime(&utc)')) 'Pressure timestamp formatting must compile only for Debug/Diagnostics.'
Require ($pressure.Contains('host.api().memory_pressure(level)') -and
    $pressure.Contains('EvaluateMiniAppGuard(usage, limit, projectedGrowth')) 'Store/Release must retain pressure forwarding and GuardHardFloor evaluation.'

$trim = Get-CppFunctionBody $native 'void TrimNativeHeaps(const char* stage) noexcept'
$trimDiagnostics = (Get-DiagnosticRegions $trim) -join "`n"
Require ($trimDiagnostics.Contains('heap_trim_%s') -and $trim.Contains('HeapSetInformation(nullptr, HeapOptimizeResources')) 'Heap trimming must remain active while its diagnostic sampling is compiled out.'
$closeTrim = Get-CppFunctionBody $native 'void RequestCloseTrim() noexcept'
$closeTrimDiagnostics = (Get-DiagnosticRegions $closeTrim) -join "`n"
Require ($closeTrimDiagnostics.Contains('close_trim_requested before=') -and
    $closeTrim.Contains('host.api().memory_pressure(3)') -and $closeTrim.Contains('TrimNativeHeaps("close")')) 'Close-pressure and heap release must remain active without diagnostic memory records.'

$launch = Get-CppFunctionBody $native 'static void TraceLaunchUsage(const char* stage)'
Require ((Get-DiagnosticRegions $launch -join "`n").Contains('launch_%s usage=') -and
    $launch.Contains('#else') -and $launch.Contains('(void)stage')) 'Launch usage sampling must be present in Debug/Diagnostics and inert in Release.'
$presentation = Get-CppFunctionBody $native 'void TraceMiniPresentation(int mode)'
Require ((Get-DiagnosticRegions $presentation -join "`n").Contains('WriteFile(file, line') -and
    $presentation.Contains('#else') -and $presentation.Contains('(void)mode')) 'Presentation file writes must be absent in Store/Release.'

$navigate = Get-CppFunctionBody $native 'extern "C" void MiniNavigate('
$navigateDiagnostics = (Get-DiagnosticRegions $navigate) -join "`n"
$navigateRelease = [regex]::Replace($navigate, '(?s)#if defined\(_DEBUG\) \|\| defined\(AMUGRAM_NATIVE_DIAGNOSTICS\).*?#endif', '')
Require ($navigateDiagnostics.Contains('RefreshMiniExceptionModules(module)') -and
    $navigateDiagnostics.Contains('exceptionEngineBase.store') -and
    !$navigateRelease.Contains('RefreshMiniExceptionModules') -and
    !$navigateRelease.Contains('exceptionEngineBase.store')) 'Store/Release navigation must not inspect PE bounds or refresh exception diagnostics.'

Require ($project.Contains('AMUGRAM_STORE_UPLOAD;%(PreprocessorDefinitions)') -and
    $project.Contains("Condition=`"'`$(StoreUpload)'=='true'`"")) 'Native Store builds must define their explicit Store configuration.'
Require ($targets.Contains('Store uploads must not compile opt-in Amugram diagnostics.') -and
    $build.Contains("`$nativeArgs += '/p:AmugramDiagnosticsEnabled=false'")) 'Store build must reject diagnostics and explicitly disable them.'

'PASS: Store/Release elides diagnostic samples and formatting while Debug/Diagnostics retains them and the pressure, memory callback, heap-trim, and GuardHardFloor paths remain.'
