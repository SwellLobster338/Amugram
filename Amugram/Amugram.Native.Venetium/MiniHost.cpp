#include "pch.h"
#include "MiniHost.h"
#include "MiniMemoryGuard.h"
#include "MiniSystemMemorySnapshot.h"
#include "MiniExceptionDiagnostics.h"
#include "MiniAllocationSummary.h"
#include "MiniPresentationTrace.h"
#include "MiniExitDiagnostics.h"
#include "engine/EngineHost.h"
#include "client/EngineView.h"
#include "client/Log.h"
#include <memory>
#include <vector>
#include <cstring>
#include <cstdio>
#include <exception>
#include <cstdlib>
#include <atomic>
#include <chrono>
#include <mutex>
#include <unordered_set>
#include <winrt/Windows.ApplicationModel.h>
#include <winrt/Windows.Storage.h>
#include <winrt/Windows.Graphics.Display.h>
#include <winrt/Windows.System.h>
#include <winrt/Windows.System.Threading.h>

using namespace venetium_w10m;
using namespace winrt;
namespace {
// Persist only fixed reason codes. They cannot carry a Mini App URL or payload.
enum class MiniOutcomeReason : unsigned {
    Closed, GuardReserve, LegacyGuardEighth, GuardGrowth, WatchdogNoTab,
    WatchdogOrigin, WatchdogLoading, WatchdogTls, EngineStopped,
    TabCreate, EngineStart, GuardHardFloor, GuardRecoveryTimeout
};
enum class MiniDetailEvent : unsigned {
    Create, EngineLoad, EngineLoadFailed, Navigate, EngineStart, EngineStartFailed,
    TabCreate, TabCreateFailed, TabNavigate, FirstFrame, Ready, DocumentConfirmed,
    PermissionRequest, PermissionReply, Pressure, Guard, Failure, Close,
    EngineDiagnostic, ScriptDiagnostic, ConnectionDiagnostic, RuntimeDiagnostic,
    ScriptNetError, ScriptReset, RetrySkip, Snapshot, DocumentSnapshot,
    ScriptDetail, SubframeFailure, EngineLifecycle, NavigateFailed,
    EngineStopped, PermissionDiagnostic, SdkNetError, CreateFailed,
    EngineMemory, RateLimited, ViewStop, SubframeDetail, GuardRecovery
};
struct State {
    std::unordered_set<int32_t> localPermissions;
    std::shared_ptr<client::EngineView> view;
    MiniEvent callback{};
    MiniFailure failure{};
    bool failed{};
    bool memoryPressureFailure{};
    std::atomic_bool outcomeWritten{false};
    uint64_t previousMemoryUsage{};
    std::chrono::steady_clock::time_point previousMemorySample{};
    bool guardRecoveryActive{};
    bool guardObserved{};
    std::chrono::steady_clock::time_point emergencySampleStarted{};
    std::chrono::steady_clock::time_point guardRecoveryStarted{};
    std::shared_ptr<std::atomic<uint64_t>> lastUrgentPressureTick =
        std::make_shared<std::atomic<uint64_t>>(0);
    bool ready{};
    bool documentConfirmed{};
    std::vector<std::pair<std::string,std::string>> initialState;
    bool sawTabState{}, sawMatchingOrigin{}, sawLoaded{}, sawFrame{};
    winrt::Windows::UI::Xaml::DispatcherTimer watchdog{nullptr};
    winrt::event_token watchdogToken{};
    winrt::Windows::UI::Xaml::DispatcherTimer memoryTimer{nullptr};
    winrt::event_token memoryTimerToken{};
    bool memoryTimerSubscribed{};
    winrt::Windows::System::Threading::ThreadPoolTimer statusTimer{nullptr};
    std::shared_ptr<std::atomic_bool> statusEnabled;
int lastPressureLevel{};
    std::chrono::steady_clock::time_point lastPressureAt{};
    int lastLoggedMemoryBucket{-1};
    std::vector<std::pair<std::string,std::string>> pending;
    void* context{};
    // The root owns all popup descendants.
    int32_t tab{}, selectedTab{};
    std::unordered_set<int32_t> childTabs, authorizedChildren, loadedChildren;
    bool starting{};
    double scale{1.0};
    std::string url, origin;
};
std::shared_ptr<State> active;
// Tab destruction is asynchronous. Follow up once the closed root is reported,
// provided another Mini App has not already opened.
int32_t pendingCloseTrimTab{};
#if defined(AMUGRAM_NATIVE_DIAGNOSTICS)
Windows::System::Threading::ThreadPoolTimer closeMemoryTimer{nullptr};
std::mutex closeMemoryTimerMutex;
std::atomic<unsigned> closeMemoryGeneration{0};
void StartPostCloseMemorySnapshots() noexcept;
#endif
// PanelHost retains the first panel for the engine lifetime. Reuse that
// panel when a new Mini App page opens, after Stop detaches it from the old root.
Windows::UI::Xaml::Controls::SwapChainPanel sharedPanel{nullptr};
bool engineStopped{};
std::wstring presentationTracePath;
std::wstring lifecycleTracePath;
std::wstring memoryTracePath;
std::wstring detailTracePath;
// Keep only the exception code and an engine-relative instruction offset.
// The filter can run after normal allocation or locking has become unsafe.
HANDLE exceptionTraceFile = INVALID_HANDLE_VALUE;
std::atomic<LPTOP_LEVEL_EXCEPTION_FILTER> previousExceptionFilter{nullptr};
std::terminate_handler previousTerminateHandler = nullptr;
std::atomic<uintptr_t> exceptionEngineBase{0};
std::atomic<uintptr_t> exceptionEngineSize{0};
volatile LONG exceptionTraceWritten = 0;
volatile LONG exceptionFilterEntered = 0;
void WriteMiniExceptionTrace(uint32_t code, uintptr_t address) noexcept {
    if (exceptionTraceFile != INVALID_HANDLE_VALUE &&
        InterlockedExchange(&exceptionTraceWritten, 1) == 0) {
        const auto base = exceptionEngineBase.load();
        const auto size = exceptionEngineSize.load();
        const uintptr_t offset = base && address >= base && address - base < size
            ? address - base : UINTPTR_MAX;
        const uint32_t values[] = {code, static_cast<uint32_t>(offset)};
        char line[] = "unhandled code=00000000 engine_rva=00000000\r\n";
        constexpr char hex[] = "0123456789ABCDEF";
        for (unsigned v = 0; v < 2; ++v) {
            const unsigned start = v == 0 ? 15 : 35;
            for (unsigned n = 0; n < 8; ++n)
                line[start + n] = hex[(values[v] >> (28 - n * 4)) & 15];
        }
        DWORD written = 0;
        WriteFile(exceptionTraceFile, line, sizeof(line) - 1, &written, nullptr);
        FlushFileBuffers(exceptionTraceFile);
    }
}
LONG WINAPI TraceMiniUnhandledException(EXCEPTION_POINTERS* info) noexcept {
    if (InterlockedExchange(&exceptionFilterEntered, 1) != 0)
        return EXCEPTION_CONTINUE_SEARCH;
    if (info && info->ExceptionRecord)
        WriteMiniExceptionTrace(info->ExceptionRecord->ExceptionCode,
            reinterpret_cast<uintptr_t>(info->ExceptionRecord->ExceptionAddress));
    const auto previous = previousExceptionFilter.load();
    const LONG result = previous ? previous(info) : EXCEPTION_CONTINUE_SEARCH;
    InterlockedExchange(&exceptionFilterEntered, 0);
    return result;
}
void TraceMiniCrtExit() noexcept {
    if (exceptionTraceFile == INVALID_HANDLE_VALUE) return;
    constexpr char line[] = "crt_exit\r\n";
    DWORD written = 0;
    WriteFile(exceptionTraceFile, line, sizeof(line) - 1, &written, nullptr);
    FlushFileBuffers(exceptionTraceFile);
}
void RefreshMiniExceptionFilter() noexcept {
    if (exceptionTraceFile == INVALID_HANDLE_VALUE) return;
    const auto previous = SetUnhandledExceptionFilter(TraceMiniUnhandledException);
    if (previous != TraceMiniUnhandledException) previousExceptionFilter = previous;
}
[[noreturn]] void TraceMiniTerminate() noexcept {
    // A distinct marker identifies C++ termination without inspecting exception data.
    WriteMiniExceptionTrace(0xE0000001u, 0);
    if (previousTerminateHandler) previousTerminateHandler();
    std::abort();
}
void InstallMiniExceptionTrace(std::wstring const& folder) {
    if (exceptionTraceFile != INVALID_HANDLE_VALUE) return;
    CREATEFILE2_EXTENDED_PARAMETERS options{};
    options.dwSize = sizeof(options);
    options.dwFileAttributes = FILE_ATTRIBUTE_NORMAL;
    auto file = CreateFile2((folder + L"\\MiniAppUnhandled.txt").c_str(),
        FILE_APPEND_DATA | FILE_READ_ATTRIBUTES, FILE_SHARE_READ | FILE_SHARE_WRITE,
        OPEN_ALWAYS, &options);
    if (file == INVALID_HANDLE_VALUE) return;
    exceptionTraceFile = file;
    RefreshMiniExceptionFilter();
    std::atexit(TraceMiniCrtExit);
    previousTerminateHandler = std::set_terminate(TraceMiniTerminate);
}
std::mutex lifecycleTraceMutex;
std::atomic<unsigned> detailSession{0};
std::atomic<unsigned> detailRecords{0};
std::atomic<unsigned> detailDropped{0};
// Protected by lifecycleTraceMutex. The extra slots key network errors by
// exact numeric error and relation, so distinct failures stay visible.
uint64_t detailRateWindowStart[3224]{};
unsigned detailRateWindowCount[3224]{};
std::atomic<uint64_t> detailStartTick{0};
std::atomic<uint64_t> engineDiagnosticMask{0};
std::atomic<unsigned> engineLifecycleMask{0};
std::atomic<unsigned> scriptResetMask{0};
std::atomic<unsigned> scriptDiagnosticMask{0};
std::atomic<unsigned> connectionDiagnosticMask{0};
std::atomic<unsigned> runtimeDiagnosticMask{0};
std::atomic<unsigned> retrySkipMask{0};
std::atomic<int> documentSnapshot{-1};
std::mutex netDiagnosticMutex;
int netDiagnosticKeys[8]{};
unsigned netDiagnosticCount{};
std::atomic<int> lastEngineSnapshot{-1};
// All callers hold lifecycleTraceMutex. Keep the bounded logs open so a
// diagnostic burst does not repeatedly open and close files on the UI thread.
struct MiniTraceFile {
    HANDLE handle = INVALID_HANDLE_VALUE;
    std::wstring path;
    uint64_t size = 0;
};
MiniTraceFile traceFiles[4];
void AppendMiniTrace(unsigned slot, const std::wstring& path, const char* line, uint64_t limit) {
    if (slot >= 4 || path.empty() || !line) return;
    auto& sink = traceFiles[slot];
    if (sink.handle != INVALID_HANDLE_VALUE && sink.path != path) {
        CloseHandle(sink.handle);
        sink.handle = INVALID_HANDLE_VALUE;
    }
    if (sink.handle == INVALID_HANDLE_VALUE) {
        CREATEFILE2_EXTENDED_PARAMETERS options{};
        options.dwSize = sizeof(options);
        options.dwFileAttributes = FILE_ATTRIBUTE_NORMAL;
        sink.handle = CreateFile2(path.c_str(), GENERIC_WRITE | FILE_READ_ATTRIBUTES,
            FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE, OPEN_ALWAYS, &options);
        if (sink.handle == INVALID_HANDLE_VALUE) return;
        sink.path = path;
        LARGE_INTEGER zero{}, end{};
        if (!SetFilePointerEx(sink.handle, zero, &end, FILE_END)) {
            CloseHandle(sink.handle);
            sink.handle = INVALID_HANDLE_VALUE;
            return;
        }
        sink.size = static_cast<uint64_t>(end.QuadPart);
    }
    if (sink.size >= limit) {
        LARGE_INTEGER zero{};
        if (!SetFilePointerEx(sink.handle, zero, nullptr, FILE_BEGIN) ||
            !SetEndOfFile(sink.handle)) {
            CloseHandle(sink.handle);
            sink.handle = INVALID_HANDLE_VALUE;
            return;
        }
        sink.size = 0;
    }
    DWORD written = 0;
    if (!WriteFile(sink.handle, line, static_cast<DWORD>(std::strlen(line)), &written, nullptr)) {
        CloseHandle(sink.handle);
        sink.handle = INVALID_HANDLE_VALUE;
        return;
    }
    sink.size += written;
}
// Fixed stage names only. Never persist URLs, origins or page data.
void TraceLifecycle(const char* line, bool memory = false) {
    std::lock_guard<std::mutex> lock(lifecycleTraceMutex);
    AppendMiniTrace(memory ? 1 : 0, memory ? memoryTracePath : lifecycleTracePath,
                    line, memory ? 262144 : 4096);
}
void TraceCycleMemory(const char* line) {
    std::lock_guard<std::mutex> lock(lifecycleTraceMutex);
    const auto separator = memoryTracePath.find_last_of(L"\\/");
    if (separator == std::wstring::npos || !line) return;
    const auto path = memoryTracePath.substr(0, separator + 1) + L"MiniAppCycles.txt";
    AppendMiniTrace(2, path, line, 65536);
}
// Every label comes from this table. The engine can supply only validated
// numeric category codes; its text, origins and page data never enter this log.
void TraceMiniAppDetail(MiniDetailEvent event, unsigned code = 0, unsigned aux = 0,
                        unsigned error = 0, uint64_t duration = 0, bool critical = false) {
    static const char* const names[] = {
        "create", "engine_load", "engine_load_failed", "navigate", "engine_start",
        "engine_start_failed", "tab_create", "tab_create_failed", "tab_navigate",
        "first_frame", "ready", "document_confirmed", "permission_request",
        "permission_reply", "pressure", "guard", "failure", "close", "engine_diag",
        "script_diag", "connection_diag", "runtime_diag", "script_net_error",
        "script_reset", "retry_skip", "snapshot", "document_snapshot",
        "script_detail", "subframe_failure", "engine_lifecycle", "navigate_failed",
        "engine_stopped", "permission_diag", "sdk_net_error", "create_failed",
        "engine_memory",
        "rate_limited", "view_stop", "subframe_detail", "guard_recovery"
    };
    const auto index = static_cast<unsigned>(event);
    if (index >= sizeof(names) / sizeof(names[0])) return;
    std::lock_guard<std::mutex> lock(lifecycleTraceMutex);
    if (detailTracePath.empty()) return;
    const auto now = GetTickCount64();
    // Keep repeats visible throughout long sessions: four per second per
    // exact category, with a marker on the first suppressed repeat each
    // second. Lifecycle, guard and close events are never rate limited.
    unsigned repeatIndex = 3224, repeatLimit = 4;
    switch (event) {
    case MiniDetailEvent::EngineDiagnostic:
        if (code < 31) repeatIndex = code;
        break;
    case MiniDetailEvent::ScriptDiagnostic:
        if (code < 13 && aux < 2) repeatIndex = 32 + code * 2 + aux;
        break;
    case MiniDetailEvent::ConnectionDiagnostic:
        if (code < 7 && aux < 3) repeatIndex = 64 + code * 3 + aux;
        break;
    case MiniDetailEvent::RuntimeDiagnostic:
        if (code < 3 && aux < 6) repeatIndex = 88 + code * 6 + aux;
        break;
    case MiniDetailEvent::ScriptDetail:
        if (code < 80) repeatIndex = 112 + code;
        break;
    case MiniDetailEvent::SubframeFailure:
        if (code < 2) repeatIndex = 192 + code;
        break;
    case MiniDetailEvent::PermissionDiagnostic:
        if (code < 12) repeatIndex = 196 + code;
        break;
    case MiniDetailEvent::ScriptNetError:
        if (code > 0 && code <= 999 && aux < 3)
            repeatIndex = 224 + code * 3 + aux;
        break;
    case MiniDetailEvent::EngineMemory:
        if (code < 13) repeatIndex = 210 + code;
        break;
    default: break;
    }
    if (!critical && repeatIndex < 3224) {
        auto& windowStart = detailRateWindowStart[repeatIndex];
        auto& windowCount = detailRateWindowCount[repeatIndex];
        if (now - windowStart >= 1000) {
            windowStart = now;
            windowCount = 0;
        }
        const auto repeats = windowCount++;
        if (repeats >= repeatLimit) {
            detailDropped.fetch_add(1);
            if (repeats != repeatLimit) return;
            event = MiniDetailEvent::RateLimited;
            code = index;
            aux = repeatIndex;
            error = 0;
            duration = 0;
        }
    }
    const auto record = detailRecords.fetch_add(1);
    SYSTEMTIME utc{};
    GetSystemTime(&utc);
    const auto start = detailStartTick.load();
    uint64_t usage = 0, limit = 0;
    try {
        usage = Windows::System::MemoryManager::AppMemoryUsage();
        limit = Windows::System::MemoryManager::AppMemoryUsageLimit();
    } catch (...) {}
    char line[320]{};
    const int size = std::snprintf(line, sizeof(line),
        "%04u-%02u-%02uT%02u:%02u:%02u.%03uZ cycle=%u seq=%u elapsed_ms=%llu "
        "event=%s code=%u aux=%u hresult=0x%08X duration_ms=%llu "
        "usage=%llu limit=%llu dropped=%u\r\n",
        utc.wYear, utc.wMonth, utc.wDay, utc.wHour, utc.wMinute, utc.wSecond,
        utc.wMilliseconds, detailSession.load(), record + 1,
        static_cast<unsigned long long>(now >= start ? now - start : 0),
        names[static_cast<unsigned>(event)], code, aux, error,
        static_cast<unsigned long long>(duration),
        static_cast<unsigned long long>(usage), static_cast<unsigned long long>(limit),
        detailDropped.load());
    if (size <= 0 || static_cast<size_t>(size) >= sizeof(line)) return;
    AppendMiniTrace(3, detailTracePath, line, 262144);
}
// A single bounded record survives the verbose lifecycle log wrapping at 4 KiB.
// Masks refer to the fixed categories in MiniPresentationTrace.h and below.
void TraceMiniAppOutcome(const std::shared_ptr<State>& s, MiniOutcomeReason reason) {
    if (!s || s->outcomeWritten.exchange(true)) return;
    uint64_t usage = 0, limit = 0;
    try {
        usage = Windows::System::MemoryManager::AppMemoryUsage();
        limit = Windows::System::MemoryManager::AppMemoryUsageLimit();
    } catch (...) {}
    unsigned netCount = 0;
    {
        std::lock_guard<std::mutex> lock(netDiagnosticMutex);
        netCount = netDiagnosticCount;
    }
    char line[320]{};
    std::snprintf(line, sizeof(line),
        "outcome v=1 reason=%u usage=%llu limit=%llu "
        "engine=%016llX lifecycle=%02X script=%08X connection=%08X runtime=%08X reset=%02X retry=%02X "
        "snapshot=%d document=%d net=%u\r\n",
        static_cast<unsigned>(reason), static_cast<unsigned long long>(usage),
        static_cast<unsigned long long>(limit), static_cast<unsigned long long>(engineDiagnosticMask.load()), engineLifecycleMask.load(),
        scriptDiagnosticMask.load(), connectionDiagnosticMask.load(),
        runtimeDiagnosticMask.load(), scriptResetMask.load(), retrySkipMask.load(),
        lastEngineSnapshot.load(), documentSnapshot.load(), netCount);
    TraceCycleMemory(line);
}
// Compare HTTPS origins, including default-port normalization.
std::wstring HttpsOrigin(std::wstring const& url) {
    if (url.size() < 9) return {};
    std::wstring prefix = url.substr(0, 8);
    for (auto& ch : prefix) if (ch >= L'A' && ch <= L'Z') ch += L'a' - L'A';
    if (prefix != L"https://") return {};
    auto end = url.find_first_of(L"/?#", 8);
    auto authority = url.substr(8, end == std::wstring::npos ? end : end - 8);
    if (authority.empty() || authority.find(L'@') != std::wstring::npos) return {};
    for (auto& ch : authority) {
        if (ch <= L' ' || ch == L'\\') return {};
        if (ch >= L'A' && ch <= L'Z') ch += L'a' - L'A';
    }
    if (authority.size() > 4 && authority.compare(authority.size() - 4, 4, L":443") == 0)
        authority.resize(authority.size() - 4);
    return authority.empty() ? std::wstring{} : prefix + authority;
}
bool MatchesOrigin(std::wstring const& url, std::string const& expected) {
    auto actual = HttpsOrigin(url);
    auto origin = HttpsOrigin(engine::Widen(expected.c_str()));
    return !actual.empty() && actual == origin;
}
#if !defined(_DEBUG) && !defined(AMUGRAM_NATIVE_DIAGNOSTICS)
// Diagnostic calls often build strings or query the clock before reaching the
// bounded writers. Compile those call sites away in ordinary Release builds.
// The memory-pressure and guard paths remain active below.
#define TraceLifecycle(...) ((void)0)
#define TraceCycleMemory(...) ((void)0)
#define TraceMiniAppDetail(...) ((void)0)
#define TraceMiniAppOutcome(...) ((void)0)
#define InstallMiniExceptionTrace(...) ((void)0)
#define RefreshMiniExceptionFilter(...) ((void)0)
#endif
thread_local int failureStage{};
thread_local HRESULT failureResult{E_FAIL};
void StopWatchdog(const std::shared_ptr<State>& s) {
    if (!s || !s->watchdog) return;
    s->watchdog.Stop();
    s->watchdog.Tick(s->watchdogToken);
    s->watchdog = nullptr;
}
void Fail(const std::shared_ptr<State>& s, MiniOutcomeReason reason);
// The OS quota is available without walking the address space on the UI
// thread. Forward sustained pressure while a Mini App is active. The engine
// holds the phone level for five seconds and arbitrates collection itself.
void ReportMemoryPressure(const std::shared_ptr<State>& s) {
    auto& host = engine::EngineHost::Get();
    if (!s || !host.started() || !host.api().memory_pressure) return;
    try {
        const auto usage = Windows::System::MemoryManager::AppMemoryUsage();
        const auto limit = Windows::System::MemoryManager::AppMemoryUsageLimit();
        if (!limit) return;
        // On a small phone quota, a page can allocate tens of MiB per second.
        // Start trimming early enough for the engine to respond before the
        // guard. Critical pressure also releases compositor resources.
        const int level = venetium_w10m::diagnostics::MiniAppPressureLevel(usage, limit);
        // Record only changes of an 8 MiB bucket. No URLs or page data.
#if defined(_DEBUG) || defined(AMUGRAM_NATIVE_DIAGNOSTICS)
        const int bucket = static_cast<int>(usage / (8ULL * 1024 * 1024));
        if (bucket != s->lastLoggedMemoryBucket) {
            s->lastLoggedMemoryBucket = bucket;
            TraceMiniAppDetail(MiniDetailEvent::Pressure, static_cast<unsigned>(level),
                               static_cast<unsigned>(bucket));
            SYSTEMTIME utc{};
            GetSystemTime(&utc);
            char line[160]{};
            sprintf_s(line, sizeof(line),
                "%04u-%02u-%02uT%02u:%02u:%02uZ usage=%llu limit=%llu level=%d\r\n",
                utc.wYear, utc.wMonth, utc.wDay, utc.wHour, utc.wMinute, utc.wSecond,
                static_cast<unsigned long long>(usage), static_cast<unsigned long long>(limit), level);
            TraceLifecycle(line, true);
        }
#endif
        const auto now = std::chrono::steady_clock::now();
        // Critical notification also releases graphics resources immediately.
        // Avoid doing so every tick while the page is actively rendering.
        const auto interval = level == 2 ? std::chrono::seconds(10) : std::chrono::seconds(4);
        if (level && (level != s->lastPressureLevel || now - s->lastPressureAt >= interval)) {
            s->lastPressureLevel = level;
            s->lastPressureAt = now;
            TraceLifecycle(level == 2 ? "pressure_sent_critical\r\n" : "pressure_sent_moderate\r\n", true);
            host.api().memory_pressure(level);
            if (level == 2) TraceLifecycle("pressure_critical_queued\r\n", true);
        } else if (!level) {
            s->lastPressureLevel = 0;
        }
        // The 24 MiB reserve requests collection and stays under observation.
        // Only a confirmed 4 MiB floor or the 2 MiB immediate floor stops the app. A growth forecast
        // requests recovery and cannot terminate the page.
        // Sampling cannot prevent an abrupt allocation jump.
        double projectedGrowth = 0;
        if (s->previousMemorySample.time_since_epoch().count() && usage > s->previousMemoryUsage) {
            const double seconds = std::chrono::duration<double>(now - s->previousMemorySample).count();
            if (seconds > 0) projectedGrowth = (usage - s->previousMemoryUsage) / seconds;
        }
        s->previousMemorySample = now;
        s->previousMemoryUsage = usage;
        using namespace venetium_w10m::diagnostics;
        const double elapsed = s->guardRecoveryActive
            ? std::chrono::duration<double>(now - s->guardRecoveryStarted).count() : 0.0;
        const bool emergency = IsMiniAppEmergencySample(usage, limit);
        const bool confirmed = emergency && s->emergencySampleStarted.time_since_epoch().count() &&
            now - s->emergencySampleStarted >= std::chrono::milliseconds(100);
        if (!emergency) s->emergencySampleStarted = {};
        else if (!s->emergencySampleStarted.time_since_epoch().count()) {
            s->emergencySampleStarted = now;
            TraceLifecycle("memory_guard_emergency_sample\r\n", true);
            host.api().memory_pressure(3);
        }
        const auto action = EvaluateMiniAppGuard(usage, limit, projectedGrowth,
                                                 s->guardRecoveryActive, elapsed, confirmed);
        if (action == MiniAppGuardAction::Recovered) {
            s->guardRecoveryActive = false;
#if defined(_DEBUG) || defined(AMUGRAM_NATIVE_DIAGNOSTICS)
            const auto headroom = MiniAppHeadroom(usage, limit);
            TraceMiniAppDetail(MiniDetailEvent::GuardRecovery, 1,
                               static_cast<unsigned>(headroom >> 20), 0,
                               static_cast<uint64_t>(elapsed * 1000), true);
            TraceLifecycle("memory_guard_recovered\r\n", true);
#endif
            return;
        }
        if (action == MiniAppGuardAction::StartRecovery) {
            s->guardRecoveryActive = true;
            s->guardRecoveryStarted = now;
            const uint64_t tick = GetTickCount64();
            uint64_t previous = s->lastUrgentPressureTick->load();
            // A growth forecast can be wrong during a short allocation burst.
            // Reserve critical collection for actual low headroom.
            const bool requestUrgent = MiniAppNeedsUrgentCollection(usage, limit) &&
                (!previous || tick - previous >= 3000) &&
                s->lastUrgentPressureTick->compare_exchange_strong(previous, tick);
#if defined(_DEBUG) || defined(AMUGRAM_NATIVE_DIAGNOSTICS)
            const auto headroom = MiniAppHeadroom(usage, limit);
            TraceMiniAppDetail(MiniDetailEvent::GuardRecovery, 0,
                               requestUrgent ? 1u : 0u);
            char recoveryLine[256]{};
            sprintf_s(recoveryLine, sizeof(recoveryLine),
                "memory_guard_recovery_started usage=%llu limit=%llu headroom=%llu growth_bps=%.0f reserve=%llu floor=%llu\r\n",
                static_cast<unsigned long long>(usage), static_cast<unsigned long long>(limit),
                static_cast<unsigned long long>(headroom), projectedGrowth,
                static_cast<unsigned long long>(kMiniAppGuardReserveBytes),
                static_cast<unsigned long long>(kMiniAppGuardEmergencyFloorBytes));
            TraceLifecycle(recoveryLine, true);
            if (requestUrgent) {
                TraceLifecycle("pressure_sent_urgent\r\n", true);
                host.api().memory_pressure(3);
            }
#else
            if (requestUrgent) host.api().memory_pressure(3);
#endif
            return;
        }
        if (action == MiniAppGuardAction::StopEmergency ||
            action == MiniAppGuardAction::StopGrowth) {
            // Observe the host threshold without closing a live Mini App.
            // The OS remains responsible for enforcing its own quota.
            if (s->guardObserved) return;
            s->guardObserved = true;
#if defined(_DEBUG) || defined(AMUGRAM_NATIVE_DIAGNOSTICS)
            const auto reason = action == MiniAppGuardAction::StopEmergency ? MiniOutcomeReason::GuardHardFloor :
                MiniOutcomeReason::GuardGrowth;
            const auto headroom = MiniAppHeadroom(usage, limit);
            TraceMiniAppDetail(MiniDetailEvent::GuardRecovery,
                               action == MiniAppGuardAction::StopEmergency ? 3u : 2u,
                               static_cast<unsigned>(headroom >> 20), 0,
                               static_cast<uint64_t>(elapsed * 1000), true);
            char line[256]{};
            sprintf_s(line, sizeof(line),
                "memory_quota_guard usage=%llu limit=%llu headroom=%llu growth_bps=%.0f reason=%u reserve_mib=24 floor_mib=4 horizon_ms=250 recovery_ms=%.0f action=observe\r\n",
                static_cast<unsigned long long>(usage), static_cast<unsigned long long>(limit),
                static_cast<unsigned long long>(headroom), projectedGrowth,
                static_cast<unsigned>(reason), elapsed * 1000);
            TraceLifecycle(line, true);
            TraceMiniAppDetail(MiniDetailEvent::Guard, static_cast<unsigned>(reason),
                               static_cast<unsigned>(headroom >> 20), 0, 0, true);
#endif
            // Keep rendering and forwarding events while observing the quota.
        }
    } catch (...) { /* A missing OS quota must not interrupt the Mini App. */ }
}
// Device Portal reports zero CPU usage on some Mobile builds. Measure process
// CPU time locally, at most once per ten seconds. 100% is one occupied core.
#if defined(_DEBUG) || defined(AMUGRAM_NATIVE_DIAGNOSTICS)
void SampleProcessCpu() noexcept {
    static std::mutex mutex;
    static uint64_t previousTick = 0, previousCpu = 0;
    char line[128]{};
    {
        std::lock_guard<std::mutex> lock(mutex);
        const auto tick = GetTickCount64();
        if (previousTick && tick - previousTick < 10000) return;
        FILETIME created{}, exited{}, kernel{}, user{};
        if (!GetProcessTimes(GetCurrentProcess(), &created, &exited, &kernel, &user)) return;
        const auto value = [](FILETIME t) -> uint64_t {
            return (static_cast<uint64_t>(t.dwHighDateTime) << 32) | t.dwLowDateTime;
        };
        const auto cpu = value(kernel) + value(user);
        if (previousTick && tick > previousTick && cpu >= previousCpu) {
            const double percent = static_cast<double>(cpu - previousCpu) /
                (static_cast<double>(tick - previousTick) * 100.0);
            std::snprintf(line, sizeof(line), "process_cpu core_percent=%.1f interval_ms=%llu\r\n",
                percent, static_cast<unsigned long long>(tick - previousTick));
        }
        previousTick = tick;
        previousCpu = cpu;
    }
    if (line[0]) TraceLifecycle(line, false);
}
#else
#define SampleProcessCpu() ((void)0)
#endif
// Venetium uses both the phone quota and 32-bit address-space fragmentation
// to decide when to trim caches. Walk regions off the XAML thread.
void SendMemoryStatus(const std::shared_ptr<std::atomic_bool>& enabled,
                      decltype(&venetium_w10m_memory_status) sink,
                      const std::shared_ptr<std::atomic<unsigned>>& samples) {
    if (!enabled->load() || !sink) return;
    try {
        const auto usage = Windows::System::MemoryManager::AppMemoryUsage();
        const auto limit = Windows::System::MemoryManager::AppMemoryUsageLimit();
        const auto summary = venetium_w10m::diagnostics::CollectAllocationSummary(*enabled);
        const auto freeBytes = summary.freeBytes;
        const auto largest = summary.largestFree;
        const auto privateBytes = summary.privateBytes;
        const auto mappedBytes = summary.mappedBytes;
        const auto imageBytes = summary.imageBytes;
        const auto largestPrivate = summary.largestPrivateRegion;
        const auto megabytes = [](uint64_t bytes) -> int32_t {
            const auto mb = bytes >> 20;
            return mb > INT32_MAX ? INT32_MAX : static_cast<int32_t>(mb);
        };
        if (enabled->load()) {
#if defined(_DEBUG) || defined(AMUGRAM_NATIVE_DIAGNOSTICS)
            const auto sample = samples->fetch_add(1);
            if (sample < 8) {
                char record[256]{};
                std::snprintf(record, sizeof(record), "process_regions sample=%u free=%llu largest_free=%llu private=%llu mapped=%llu image=%llu largest_private=%llu\r\n",
                    sample, static_cast<unsigned long long>(freeBytes), static_cast<unsigned long long>(largest),
                    static_cast<unsigned long long>(privateBytes),
                    static_cast<unsigned long long>(mappedBytes), static_cast<unsigned long long>(imageBytes),
                    static_cast<unsigned long long>(largestPrivate));
                TraceLifecycle(record, true);
                if (sample < 4) {
                    char groups[320]{};
                    std::snprintf(groups, sizeof(groups),
                        "allocation_groups sample=%u complete=%d stop=%u queries=%u error=%u count=%llu buckets=%llu,%llu,%llu,%llu largest=%llu:%llu:%u,%llu:%llu:%u,%llu:%llu:%u,%llu:%llu:%u\r\n",
                        sample, summary.complete ? 1 : 0, static_cast<unsigned>(summary.stop), summary.queryCount, summary.queryError,
                        static_cast<unsigned long long>(summary.privateGroups),
                        static_cast<unsigned long long>(summary.committedBySize[0]), static_cast<unsigned long long>(summary.committedBySize[1]),
                        static_cast<unsigned long long>(summary.committedBySize[2]), static_cast<unsigned long long>(summary.committedBySize[3]),
                        static_cast<unsigned long long>(summary.largest[0].committed), static_cast<unsigned long long>(summary.largest[0].reserved), summary.largest[0].flags,
                        static_cast<unsigned long long>(summary.largest[1].committed), static_cast<unsigned long long>(summary.largest[1].reserved), summary.largest[1].flags,
                        static_cast<unsigned long long>(summary.largest[2].committed), static_cast<unsigned long long>(summary.largest[2].reserved), summary.largest[2].flags,
                        static_cast<unsigned long long>(summary.largest[3].committed), static_cast<unsigned long long>(summary.largest[3].reserved), summary.largest[3].flags);
                    TraceLifecycle(groups, true);
                    char types[400]{};
                    std::snprintf(types, sizeof(types),
                        "allocation_types sample=%u committed=%llu,%llu,%llu reserved=%llu,%llu,%llu mapped=%llu:%llu,%llu:%llu,%llu:%llu,%llu:%llu\r\n",
                        sample, static_cast<unsigned long long>(summary.committedByType[0]),
                        static_cast<unsigned long long>(summary.committedByType[1]),
                        static_cast<unsigned long long>(summary.committedByType[2]),
                        static_cast<unsigned long long>(summary.reservedByType[0]),
                        static_cast<unsigned long long>(summary.reservedByType[1]),
                        static_cast<unsigned long long>(summary.reservedByType[2]),
                        static_cast<unsigned long long>(summary.largestMapped[0].committed), static_cast<unsigned long long>(summary.largestMapped[0].reserved),
                        static_cast<unsigned long long>(summary.largestMapped[1].committed), static_cast<unsigned long long>(summary.largestMapped[1].reserved),
                        static_cast<unsigned long long>(summary.largestMapped[2].committed), static_cast<unsigned long long>(summary.largestMapped[2].reserved),
                        static_cast<unsigned long long>(summary.largestMapped[3].committed), static_cast<unsigned long long>(summary.largestMapped[3].reserved));
                    TraceLifecycle(types, true);
                }
            }
#endif
            if (!summary.complete) return;
            sink(megabytes(largest), megabytes(freeBytes), megabytes(usage), megabytes(limit));
#if defined(_DEBUG) || defined(AMUGRAM_NATIVE_DIAGNOSTICS)
            static std::atomic_bool noted{false};
            if (!noted.exchange(true)) TraceLifecycle("memory_status_sent\r\n", true);
#endif
        }
    } catch (...) { /* Diagnostics must not interrupt navigation. */ }
}
// Release unoccupied Windows heap pages. This affects neither live allocations
// nor the Chromium profile. Only run at startup and on urgent pressure edges.
void TrimNativeHeaps(const char* stage) noexcept {
    try {
        const auto limit = Windows::System::MemoryManager::AppMemoryUsageLimit();
        if (!limit || limit > 512ULL * 1024 * 1024) return;
#if defined(_DEBUG) || defined(AMUGRAM_NATIVE_DIAGNOSTICS)
        const auto before = Windows::System::MemoryManager::AppMemoryUsage();
#endif
        HEAP_OPTIMIZE_RESOURCES_INFORMATION options{HEAP_OPTIMIZE_RESOURCES_CURRENT_VERSION, 0};
        const BOOL ok = HeapSetInformation(nullptr, HeapOptimizeResources, &options, sizeof(options));
#if !defined(_DEBUG) && !defined(AMUGRAM_NATIVE_DIAGNOSTICS)
        (void)ok;
#endif
#if defined(_DEBUG) || defined(AMUGRAM_NATIVE_DIAGNOSTICS)
        const auto after = Windows::System::MemoryManager::AppMemoryUsage();
        char line[128]{};
        std::snprintf(line, sizeof(line), "heap_trim_%s ok=%d before=%llu after=%llu\r\n",
            stage, ok != FALSE, static_cast<unsigned long long>(before),
            static_cast<unsigned long long>(after));
        TraceLifecycle(line, true);
#endif
    } catch (...) { /* A trim failure is not a navigation failure. */ }
}

void RequestCloseTrim() noexcept {
    try {
        auto& host = engine::EngineHost::Get();
        if (active || !host.started()) return;
#if defined(_DEBUG) || defined(AMUGRAM_NATIVE_DIAGNOSTICS)
        const auto before = Windows::System::MemoryManager::AppMemoryUsage();
#endif
        if (host.api().memory_pressure) host.api().memory_pressure(3);
        TrimNativeHeaps("close");
#if defined(_DEBUG) || defined(AMUGRAM_NATIVE_DIAGNOSTICS)
        const auto after = Windows::System::MemoryManager::AppMemoryUsage();
        char line[144]{};
        std::snprintf(line, sizeof(line), "close_trim_requested before=%llu after=%llu\r\n",
            static_cast<unsigned long long>(before), static_cast<unsigned long long>(after));
        TraceLifecycle(line, true);
#endif
#if defined(AMUGRAM_NATIVE_DIAGNOSTICS)
        StartPostCloseMemorySnapshots();
#endif
    } catch (...) { /* Releasing idle resources must not interrupt navigation. */ }
}

#if defined(AMUGRAM_NATIVE_DIAGNOSTICS)
// AppMemoryUsage and commit are different accounting views. Capture both at
// close boundaries without assigning process-wide bytes to the engine.
void TraceCloseCommit(const char* stage, unsigned seconds = 0) noexcept {
    try {
        const auto report = Windows::System::MemoryManager::GetAppMemoryReport();
        const auto usage = Windows::System::MemoryManager::AppMemoryUsage();
        const auto limit = Windows::System::MemoryManager::AppMemoryUsageLimit();
        char line[256]{};
        std::snprintf(line, sizeof(line),
            "close_commit stage=%s seconds=%u app=%llu limit=%llu private=%llu total=%llu peak_private=%llu\r\n",
            stage, seconds, static_cast<unsigned long long>(usage),
            static_cast<unsigned long long>(limit),
            static_cast<unsigned long long>(report.PrivateCommitUsage()),
            static_cast<unsigned long long>(report.TotalCommitUsage()),
            static_cast<unsigned long long>(report.PeakPrivateCommitUsage()));
        TraceLifecycle(line, true);
    } catch (...) { /* Diagnostics cannot affect navigation. */ }
}
// Diagnostic-only snapshots at 1, 5 and 15 seconds after close. Querying the
// address map is bounded and returns aggregate page categories only. It never
// records addresses or assumes that MEM_PRIVATE belongs to a particular heap.
void StartPostCloseMemorySnapshots() noexcept {
    try {
        auto& host = engine::EngineHost::Get();
        if (active || !host.started()) return;
        std::lock_guard<std::mutex> guard(closeMemoryTimerMutex);
        if (closeMemoryTimer) closeMemoryTimer.Cancel();
        const auto generation = closeMemoryGeneration.fetch_add(1) + 1;
        auto sample = std::make_shared<std::atomic<unsigned>>(0);
        closeMemoryTimer = Windows::System::Threading::ThreadPoolTimer::CreatePeriodicTimer(
            [sample, generation](auto const&) {
                try {
                    if (generation != closeMemoryGeneration.load()) return;
                    const unsigned elapsed = sample->fetch_add(1) + 1;
                    if (elapsed != 1 && elapsed != 5 && elapsed != 15) {
                        if (elapsed >= 15) {
                            std::lock_guard<std::mutex> lock(closeMemoryTimerMutex);
                            if (closeMemoryTimer) closeMemoryTimer.Cancel();
                            closeMemoryTimer = nullptr;
                        }
                        return;
                    }
                    std::atomic_bool enabled{true};
                    TraceCloseCommit("post_close", elapsed);
                    const auto summary = venetium_w10m::diagnostics::CollectAllocationSummary(enabled);
                    const auto usage = Windows::System::MemoryManager::AppMemoryUsage();
                    const auto limit = Windows::System::MemoryManager::AppMemoryUsageLimit();
                    char line[384]{};
                    std::snprintf(line, sizeof(line),
                        "post_close_memory seconds=%u complete=%u stop=%u queries=%u error=%u app=%llu limit=%llu free=%llu largest_free=%llu private=%llu mapped=%llu image=%llu private_groups=%llu types=%llu,%llu,%llu\r\n",
                        elapsed, summary.complete ? 1u : 0u, static_cast<unsigned>(summary.stop),
                        summary.queryCount, summary.queryError,
                        static_cast<unsigned long long>(usage), static_cast<unsigned long long>(limit),
                        static_cast<unsigned long long>(summary.freeBytes),
                        static_cast<unsigned long long>(summary.largestFree),
                        static_cast<unsigned long long>(summary.privateBytes),
                        static_cast<unsigned long long>(summary.mappedBytes),
                        static_cast<unsigned long long>(summary.imageBytes),
                        static_cast<unsigned long long>(summary.privateGroups),
                        static_cast<unsigned long long>(summary.committedByType[0]),
                        static_cast<unsigned long long>(summary.committedByType[1]),
                        static_cast<unsigned long long>(summary.committedByType[2]));
                    TraceLifecycle(line, true);
                    if (elapsed >= 15) {
                        std::lock_guard<std::mutex> lock(closeMemoryTimerMutex);
                        if (generation == closeMemoryGeneration.load() && closeMemoryTimer)
                            closeMemoryTimer.Cancel();
                        if (generation == closeMemoryGeneration.load()) closeMemoryTimer = nullptr;
                    }
                } catch (...) {}
            }, std::chrono::seconds(1));
    } catch (...) { /* Diagnostics cannot affect Mini App close. */ }
}
#endif

// Capture the allocation layout at the pressure edge, when the early
// startup samples no longer describe the page. No addresses or contents
// are recorded. Run only on the sampling worker.
void StartMemorySampling(const std::shared_ptr<State>& s) {
    if (!s || s->memoryTimer || !engine::EngineHost::Get().api().memory_pressure) return;
    const auto status = engine::EngineHost::Get().api().memory_status;
    if (status) {
        try {
            auto enabled = std::make_shared<std::atomic_bool>(true);
#if defined(_DEBUG) || defined(AMUGRAM_NATIVE_DIAGNOSTICS)
            auto samples = std::make_shared<std::atomic<unsigned>>(0);
#else
            std::shared_ptr<std::atomic<unsigned>> samples;
#endif
            auto lastScan = std::make_shared<std::atomic<uint64_t>>(0);
            const auto samplingStarted = GetTickCount64();
#if defined(_DEBUG) || defined(AMUGRAM_NATIVE_DIAGNOSTICS)
            auto quotaHighWater = std::make_shared<std::atomic<uint64_t>>(0);
#endif
            auto lastHeapTrim = std::make_shared<std::atomic<uint64_t>>(0);
            auto lastUrgent = s->lastUrgentPressureTick;
            auto scanning = std::make_shared<std::atomic_bool>(false);
            auto pressureSnapshot = std::make_shared<std::atomic_bool>(false);
            auto highSnapshot = std::make_shared<std::atomic_bool>(false);
            auto peakSnapshot = std::make_shared<std::atomic_bool>(false);
            const auto pressure = engine::EngineHost::Get().api().memory_pressure;
            const auto dispatcher = Windows::UI::Core::CoreWindow::GetForCurrentThread().Dispatcher();
            std::weak_ptr<State> owner = s;
            auto queued = std::make_shared<std::atomic_bool>(false);
            s->statusEnabled = enabled;
            s->statusTimer = Windows::System::Threading::ThreadPoolTimer::CreatePeriodicTimer(
                [enabled, status, samples, lastScan, samplingStarted,
#if defined(_DEBUG) || defined(AMUGRAM_NATIVE_DIAGNOSTICS)
                 quotaHighWater,
#endif
                 lastHeapTrim, lastUrgent, scanning, pressureSnapshot, highSnapshot, peakSnapshot, pressure, dispatcher, owner, queued](auto const&) {
                    if (!enabled->load()) return;
                    SampleProcessCpu();
                    bool frequentScan = false;
                    bool allowScan = false;
                    // The XAML dispatcher can be busy parsing a page. Watch the
                    // quota here as well so the renderer can collect before
                    // the UI's hard guard has to close it.
                    try {
                        const auto usage = Windows::System::MemoryManager::AppMemoryUsage();
                        const auto limit = Windows::System::MemoryManager::AppMemoryUsageLimit();
#if defined(_DEBUG) || defined(AMUGRAM_NATIVE_DIAGNOSTICS)
                        // Record rising quota in bounded 4 MiB steps. A process
                        // killed between UI ticks otherwise leaves no final sample.
                        constexpr uint64_t step = 4ULL * 1024 * 1024;
                        if (limit && limit <= 512ULL * 1024 * 1024 && usage >= limit * 3 / 4) {
                            const auto bucket = usage / step * step;
                            auto previous = quotaHighWater->load();
                            if (bucket > previous && quotaHighWater->compare_exchange_strong(previous, bucket)) {
                                char line[160]{};
                                sprintf_s(line, sizeof(line), "quota_high_water usage=%llu limit=%llu tick_ms=%llu\r\n",
                                    static_cast<unsigned long long>(usage), static_cast<unsigned long long>(limit),
                                    static_cast<unsigned long long>(GetTickCount64()));
                                TraceLifecycle(line, true);
                                try {
                                    const auto report = Windows::System::MemoryManager::GetAppMemoryReport();
                                    const auto privateCommit = report.PrivateCommitUsage();
                                    const auto totalCommit = report.TotalCommitUsage();
                                    char commitLine[224]{};
                                    sprintf_s(commitLine, sizeof(commitLine),
                                        "app_commit private=%llu shared=%llu total=%llu peak_private=%llu limit=%llu\r\n",
                                        static_cast<unsigned long long>(privateCommit),
                                        static_cast<unsigned long long>(totalCommit >= privateCommit ? totalCommit - privateCommit : 0),
                                        static_cast<unsigned long long>(totalCommit),
                                        static_cast<unsigned long long>(report.PeakPrivateCommitUsage()),
                                        static_cast<unsigned long long>(report.TotalCommitLimit()));
                                    TraceLifecycle(commitLine, true);
                                } catch (winrt::hresult_error const&) {}
                                const auto system = venetium_w10m::diagnostics::ReadSystemMemorySnapshot();
                                char systemLine[224]{};
                                sprintf_s(systemLine, sizeof(systemLine),
                                    "system_memory ok=%u error=%lu load=%lu virtual_available=%llu virtual_total=%llu physical_available=%llu physical_total=%llu usage=%llu\r\n",
                                    system.ok ? 1u : 0u, system.error, system.load,
                                    static_cast<unsigned long long>(system.availableVirtual),
                                    static_cast<unsigned long long>(system.totalVirtual),
                                    static_cast<unsigned long long>(system.availablePhysical),
                                    static_cast<unsigned long long>(system.totalPhysical),
                                    static_cast<unsigned long long>(usage));
                                TraceLifecycle(systemLine, true);
                            }
                        }
#endif
                        frequentScan = limit && usage >= limit - (limit / 10 * 3);
                        // Address-space walks and engine mapping summaries allocate
                        // and compete with page startup. Defer them until the page
                        // has settled and skip them under low-quota pressure.
                        allowScan = GetTickCount64() - samplingStarted >= 30000 &&
                            (!limit || limit > 512ULL * 1024 * 1024 || usage < limit * 2 / 3);
                        const auto tick = GetTickCount64();
                        const bool urgent = venetium_w10m::diagnostics::MiniAppNeedsUrgentCollection(usage, limit);
                        if (urgent && enabled->load()) {
                            const uint64_t now = GetTickCount64();
                            uint64_t previousTrim = lastHeapTrim->load();
                            if ((!previousTrim || now - previousTrim >= 20000) &&
                                lastHeapTrim->compare_exchange_strong(previousTrim, now)) {
                                TrimNativeHeaps("pressure");
                            }
                            uint64_t previous = lastUrgent->load();
                            if ((!previous || now - previous >= 3000) &&
                                lastUrgent->compare_exchange_strong(previous, now)) {
                                TraceLifecycle("pressure_sent_urgent\r\n", true);
                                pressure(3);
                            }
                        }
                        // A busy renderer can delay the normal XAML timer. Queue
                        // The engine uses the last quota snapshot when deciding
                        // how aggressively to trim. Send it before the first
                        // critical-pressure event, even on a short-lived page.
                        if (limit && limit <= 512ULL * 1024 * 1024 &&
                            usage >= limit * 2 / 3 && !pressureSnapshot->exchange(true)) {
                            TraceLifecycle("allocation_snapshot_pressure\r\n", true);
                            SendMemoryStatus(enabled, status, samples);
                        }
                        // Capture one allocation layout under load for comparison with the settled layout.
                        if (limit && limit <= 512ULL * 1024 * 1024 &&
                            usage >= limit * 85 / 100 && !highSnapshot->exchange(true)) {
                            TraceLifecycle("allocation_snapshot_high\r\n", true);
                            SendMemoryStatus(enabled, status, samples);
                        }
                        if (limit && limit <= 512ULL * 1024 * 1024 &&
                            usage >= limit * 95 / 100 && !peakSnapshot->exchange(true)) {
                            TraceLifecycle("allocation_snapshot_peak\r\n", true);
                            SendMemoryStatus(enabled, status, samples);
                        }
                        // at most one priority check, never touch XAML here.
                        if (venetium_w10m::diagnostics::ShouldStopMiniApp(usage, limit, 0)) {
                            if (!queued->exchange(true)) {
                                try {
                                    dispatcher.RunAsync(Windows::UI::Core::CoreDispatcherPriority::High,
                                        [owner, enabled, queued] {
                                            queued->store(false);
                                            if (!enabled->load()) return;
                                            auto current = owner.lock();
                                            if (!current || current != active || current->memoryPressureFailure) return;
                                            try {
                                                const auto now = Windows::System::MemoryManager::AppMemoryUsage();
                                                const auto quota = Windows::System::MemoryManager::AppMemoryUsageLimit();
                                                if (venetium_w10m::diagnostics::ShouldStopMiniApp(now, quota, 0))
                                                    ReportMemoryPressure(current);
                                            } catch (...) {}
                                        });
                                } catch (...) { queued->store(false); }
                            }
                            return; // Avoid the region walk while above the guard.
                        }
                    } catch (...) {}
                    // A full VirtualQuery walk can require thousands of calls
                    // on ARM32. Keep quota checks at 100 ms, but limit walks to
                    // one per 20 s once the page has settled.
                    if (!allowScan) return;
                    const auto now = GetTickCount64();
                    auto previousScan = lastScan->load();
                    const uint64_t interval = frequentScan ? 15000 : 20000;
                    if ((!previousScan || now - previousScan >= interval) &&
                        !scanning->exchange(true)) {
                        previousScan = lastScan->load();
                        const auto scanTime = GetTickCount64();
                        if (!previousScan || scanTime - previousScan >= interval) {
                            lastScan->store(scanTime);
                            SendMemoryStatus(enabled, status, samples);
                        }
                        scanning->store(false);
                    }
                },
                std::chrono::milliseconds(100));
        } catch (...) {
            if (s->statusEnabled) s->statusEnabled->store(false);
            s->statusEnabled.reset();
        }
    }
    try {
        s->memoryTimer = Windows::UI::Xaml::DispatcherTimer();
        s->memoryTimer.Interval(std::chrono::milliseconds(500));
        std::weak_ptr<State> weak = s;
        s->memoryTimerToken = s->memoryTimer.Tick([weak](auto const&, auto const&) {
            if (auto current = weak.lock(); current && current == active)
                ReportMemoryPressure(current);
        });
        s->memoryTimerSubscribed = true;
        s->memoryTimer.Start();
    } catch (...) {
        // A failure after registration must not leave a timer or handler alive.
        if (s->memoryTimer) {
            try { s->memoryTimer.Stop(); } catch (...) {}
            if (s->memoryTimerSubscribed) {
                try { s->memoryTimer.Tick(s->memoryTimerToken); } catch (...) {}
            }
            s->memoryTimerSubscribed = false;
            s->memoryTimer = nullptr;
        }
    }
}
void StopMemorySampling(const std::shared_ptr<State>& s) {
    if (!s) return;
    if (s->statusEnabled) s->statusEnabled->store(false);
    if (s->statusTimer) {
        try { s->statusTimer.Cancel(); } catch (...) {}
        s->statusTimer = nullptr;
    }
    s->statusEnabled.reset();
    if (!s->memoryTimer) return;
    try { s->memoryTimer.Stop(); } catch (...) {}
    if (s->memoryTimerSubscribed) {
        try { s->memoryTimer.Tick(s->memoryTimerToken); } catch (...) {}
    }
    s->memoryTimerSubscribed = false;
    s->memoryTimer = nullptr;
}
void Fail(const std::shared_ptr<State>& s, MiniOutcomeReason reason) {
    if (!s || s != active || s->failed) return;
    TraceLifecycle("native_failure\r\n", true);
    s->failed = true;
    TraceMiniAppDetail(MiniDetailEvent::Failure, static_cast<unsigned>(reason), 0, 0, 0, true);
    TraceMiniAppOutcome(s, reason);
    StopWatchdog(s);
    StopMemorySampling(s);
    TraceMiniAppDetail(MiniDetailEvent::ViewStop, 0, 0, 0, 0, true);
    try {
        s->view->Stop();
        TraceMiniAppDetail(MiniDetailEvent::ViewStop, 1, 0, 0, 0, true);
    } catch (...) {
        TraceMiniAppDetail(MiniDetailEvent::ViewStop, 2, 0, 0, 0, true);
        TraceLifecycle("view_stop_failed\r\n", true);
    }
    if (s->failure) {
        TraceLifecycle(s->memoryPressureFailure
            ? "native_failure_callback memory_pressure=1\r\n"
            : "native_failure_callback memory_pressure=0\r\n", true);
        try { s->failure(s->context); }
        catch (...) { TraceLifecycle("failure_callback_failed\r\n", true); }
    }
}
void StartWatchdog(const std::shared_ptr<State>& s) {
    StopWatchdog(s);
    s->watchdog = Windows::UI::Xaml::DispatcherTimer();
    s->watchdog.Interval(std::chrono::seconds(30));
    std::weak_ptr<State> weak = s;
    s->watchdogToken = s->watchdog.Tick([weak](Windows::Foundation::IInspectable const&, Windows::Foundation::IInspectable const&) {
        auto current = weak.lock();
        if (current && !current->ready) {
            const auto reason = !current->sawTabState ? MiniOutcomeReason::WatchdogNoTab :
                !current->sawMatchingOrigin ? MiniOutcomeReason::WatchdogOrigin :
                !current->sawLoaded ? MiniOutcomeReason::WatchdogLoading : MiniOutcomeReason::WatchdogTls;
            TraceLifecycle(!current->sawTabState ? "timeout_no_tab_state\r\n" :
                !current->sawMatchingOrigin ? "timeout_origin_mismatch\r\n" :
                !current->sawLoaded ? "timeout_loading\r\n" : "timeout_tls_state\r\n");
            if (current->sawFrame) TraceLifecycle("frame_seen\r\n");
            Fail(current, reason);
        }
    });
    s->watchdog.Start();
}
bool OwnsTab(const State& s, int32_t tab) {
    return tab > 0 && (tab == s.tab || s.childTabs.count(tab) != 0);
}
// Children may use the bridge only on the original secure origin.
// The engine independently validates document tokens.
int32_t BridgeTab(const State& s) {
    if (s.selectedTab == s.tab) return s.tab;
    return s.authorizedChildren.count(s.selectedTab) ? s.selectedTab : 0;
}
void SetRootTab(State& s, int32_t tab) {
    s.tab = s.selectedTab = tab;
    s.childTabs.clear();
    s.authorizedChildren.clear();
    s.loadedChildren.clear();
}
void MarkReady(const std::shared_ptr<State>& s, const char* reason) {
    if (!s || s->failed || s->ready || !s->tab) return;
    s->ready = true;
    // Reason comes only from the fixed call sites below.
    const unsigned readyKind = std::strcmp(reason, "ready_secure_loading\r\n") == 0 ? 1u :
        std::strcmp(reason, "ready_loaded\r\n") == 0 ? 2u : 3u;
    TraceMiniAppDetail(MiniDetailEvent::Ready, readyKind);
    TraceLifecycle(reason);
    StopWatchdog(s);
    auto module = LoadPackagedLibrary(L"venetium_engine.dll", 0);
    if (module) {
        auto send = reinterpret_cast<decltype(&venetium_w10m_webapp_send_event)>(GetProcAddress(module, "venetium_w10m_webapp_send_event"));
        if (send) for (auto const& event : s->pending) send(s->tab, event.first.c_str(), event.second.c_str());
        FreeLibrary(module);
    }
    s->pending.clear();
}
bool IsInitialState(const std::string& type) {
    return type == "viewport_changed" || type == "theme_changed" ||
        type == "activated" || type == "deactivated";
}
void RememberInitialState(const std::shared_ptr<State>& s, const std::string& type, const std::string& json) {
    if (!s || !IsInitialState(type)) return;
    auto key = type == "deactivated" ? std::string("activated") : type;
    for (auto& event : s->initialState) {
        auto existing = event.first == "deactivated" ? std::string("activated") : event.first;
        if (existing == key) { event = {type, json}; return; }
    }
    s->initialState.emplace_back(type, json);
}
void SendStoredState(const std::shared_ptr<State>& s, int32_t tab) {
    if (!s || s->failed || !tab) return;
    auto module = LoadPackagedLibrary(L"venetium_engine.dll", 0);
    if (module) {
        auto send = reinterpret_cast<decltype(&venetium_w10m_webapp_send_event)>(GetProcAddress(module, "venetium_w10m_webapp_send_event"));
        if (send) for (auto const& event : s->initialState) send(tab, event.first.c_str(), event.second.c_str());
        FreeLibrary(module);
    }
}
void ConfirmDocument(const std::shared_ptr<State>& s) {
    if (!s || s->failed || !s->tab || s->documentConfirmed) return;
    s->documentConfirmed = true;
    // Replay only idempotent state after the authorized document commits.
    // Retain the latest values for a same-origin popup or a return to root.
    SendStoredState(s, s->tab);
    TraceMiniAppDetail(MiniDetailEvent::DocumentConfirmed);
    TraceLifecycle("document_confirmed\r\n");
}
void TraceBridgeBoundaryFailure(bool dispatch) noexcept {
    static std::atomic_bool seen[2]{};
    if (seen[dispatch ? 1 : 0].exchange(true)) return;
    try { TraceLifecycle(dispatch ? "bridge_dispatch_failed\r\n" : "bridge_post_failed\r\n"); }
    catch (...) {}
}
void OnWeb(int32_t tab, const char* origin, const char*, const char* type, const char* json) {
  try {
    if (type && std::strcmp(type, "__native_permission") == 0) return;
    // Drop redundant vibration requests before allocating strings and posting
    // to the XAML dispatcher. Other bridge events must retain their ordering.
    if (type && std::strcmp(type, "web_app_trigger_haptic_feedback") == 0) {
        static std::atomic<int64_t> lastHapticMs{0};
        const auto now = std::chrono::duration_cast<std::chrono::milliseconds>(
            std::chrono::steady_clock::now().time_since_epoch()).count();
        auto previous = lastHapticMs.load();
        if (previous && now - previous < 250) return;
        if (!lastHapticMs.compare_exchange_strong(previous, now)) return;
    }
    auto o = engine::Widen(origin), t = engine::Widen(type), j = engine::Widen(json);

    // Use the dispatcher captured once by EngineHost::Load. Do not read a
    // WinRT dispatcher concurrently with reassignment during MiniCreate.
    engine::EngineHost::Get().PostToUi([tab,o,t,j] {
      try {
        auto s = active;
        if (!s || s->failed || !tab || s->selectedTab != tab ||
            !OwnsTab(*s, tab) || !MatchesOrigin(o, s->origin)) return;
        // The engine has already checked the committed document token.
        // Its first bridge event can precede the UI's tab-state notification.
        if (tab != s->tab && s->authorizedChildren.insert(tab).second)
            SendStoredState(s, tab);
        MarkReady(s, "ready_bridge\r\n");
        ConfirmDocument(s);
        if (s->callback) s->callback(s->context, o.c_str(), t.c_str(), j.c_str());
      } catch (...) { TraceBridgeBoundaryFailure(true); }
    });
  } catch (...) { TraceBridgeBoundaryFailure(false); }
}
}
static void TraceLaunchUsage(const char* stage) {
#if defined(_DEBUG) || defined(AMUGRAM_NATIVE_DIAGNOSTICS)
    try {
        char line[96]{};
        std::snprintf(line, sizeof(line), "launch_%s usage=%llu\r\n", stage,
            static_cast<unsigned long long>(Windows::System::MemoryManager::AppMemoryUsage()));
        TraceLifecycle(line, true);
    } catch (...) {}
#else
    (void)stage;
#endif
}
static void* MiniCreateImpl(void** root, MiniEvent cb, MiniFailure failure, void* context) {
    failureStage = 1;
    if (!root || active || engineStopped) { failureResult = HRESULT_FROM_WIN32(ERROR_BUSY); return nullptr; }
    InitializeMiniPresentationTrace();
    TraceMiniAppDetail(MiniDetailEvent::Create);
    TraceLifecycle("native_create\r\n", true);
#if defined(_DEBUG) || defined(AMUGRAM_NATIVE_DIAGNOSTICS)
    try {
        char line[128]{};
        sprintf_s(line, sizeof(line), "open_memory usage=%llu limit=%llu\r\n",
            static_cast<unsigned long long>(Windows::System::MemoryManager::AppMemoryUsage()),
            static_cast<unsigned long long>(Windows::System::MemoryManager::AppMemoryUsageLimit()));
        TraceLifecycle(line, true);
        TraceCycleMemory(line);
    } catch (...) {}
#endif
    failureStage = 2;
    auto dispatcher = Windows::UI::Core::CoreWindow::GetForCurrentThread().Dispatcher();
    auto& host = engine::EngineHost::Get();
    TrimNativeHeaps("startup");
    TraceLaunchUsage("before_load");
    failureStage = 3;
    const bool warmLoad = host.loaded();
    const auto loadStarted = GetTickCount64();
    if (!host.Load(dispatcher)) {
        failureResult = HRESULT_FROM_WIN32(host.load_error());
        TraceMiniAppDetail(MiniDetailEvent::EngineLoadFailed, 3, warmLoad ? 1u : 0u,
                           static_cast<unsigned>(failureResult), GetTickCount64() - loadStarted, true);
        return nullptr;
    }
    TraceMiniAppDetail(MiniDetailEvent::EngineLoad, 3, warmLoad ? 1u : 0u, 0,
                       GetTickCount64() - loadStarted);
    RefreshMiniExceptionFilter();
    TraceLaunchUsage("after_load");
    auto s = std::make_shared<State>();
    s->callback = cb; s->failure = failure; s->context = context;
    double scale = 1.0;
    try { scale = Windows::Graphics::Display::DisplayInformation::GetForCurrentView().RawPixelsPerViewPixel(); } catch (winrt::hresult_error const&) {}
    // Use the display's native scale for text, canvas and input coordinates.
    // Cache budgets, rather than reduced resolution, limit memory usage.
    s->scale = scale;
    failureStage = 4;
    if (!sharedPanel) sharedPanel = Windows::UI::Xaml::Controls::SwapChainPanel();
    s->view = std::make_shared<client::EngineView>(scale, sharedPanel);
    s->view->OnFirstFrame([weak = std::weak_ptr<State>(s)] {
        if (auto current = weak.lock()) {
            if (!current->sawFrame) TraceMiniAppDetail(MiniDetailEvent::FirstFrame);
            current->sawFrame = true;
        }
    });
    if (host.api().set_panel) host.api().set_panel(winrt::get_abi(sharedPanel));
    auto element = s->view->Root();
    *root = winrt::detach_abi(element);
    active = s;
    auto module = LoadPackagedLibrary(L"venetium_engine.dll", 0);
    if (!module) { failureResult = HRESULT_FROM_WIN32(GetLastError()); active.reset(); static_cast<IUnknown*>(*root)->Release(); *root = nullptr; return nullptr; }
    failureStage = 5;
    auto setter = reinterpret_cast<decltype(&venetium_w10m_set_webapp_event_callback)>(GetProcAddress(module, "venetium_w10m_set_webapp_event_callback"));
    if (!setter) { failureResult = HRESULT_FROM_WIN32(ERROR_PROC_NOT_FOUND); FreeLibrary(module); active.reset(); static_cast<IUnknown*>(*root)->Release(); *root = nullptr; return nullptr; }
    setter(&OnWeb);
    FreeLibrary(module);
    engine::Events events;
    events.permission = [](int32_t id, int32_t kind, std::wstring origin) {
        auto s = active;
        if (!s || s->failed || !s->callback || !MatchesOrigin(origin, s->origin) ||
            (kind != 5 && kind != 6) || !s->localPermissions.insert(id).second) {
            auto& host = engine::EngineHost::Get();
            if (host.api().permission_reply) host.api().permission_reply(id, 0);
            return;
        }
        TraceMiniAppDetail(MiniDetailEvent::PermissionRequest, static_cast<unsigned>(kind));
        if (!s->ready) StopWatchdog(s);
        auto data = std::to_wstring(id) + L":" + std::to_wstring(kind);
        if (s->callback) s->callback(s->context, origin.c_str(), L"__native_permission", data.c_str());
    };
    events.tabOpened = [](int32_t tab, int32_t opener, bool selected) {
        auto s = active;
        if (!s || s->failed || !tab || tab == s->tab) return;
        // Queued notifications from a previous launch cannot attach to this root.
        if (!OwnsTab(*s, opener)) return;
        s->childTabs.insert(tab);
        if (selected) s->selectedTab = tab;
    };
    events.tabClosed = [](int32_t tab) {
        if (tab && tab == pendingCloseTrimTab) {
            pendingCloseTrimTab = 0;
#if defined(AMUGRAM_NATIVE_DIAGNOSTICS)
            TraceCloseCommit("root_tab_closed");
#endif
            RequestCloseTrim();
        }
        auto s = active;
        if (!s || s->failed || !tab) return;
        if (tab == s->tab) {
            SetRootTab(*s, 0);
            Fail(s, MiniOutcomeReason::TabCreate);
            return;
        }
        s->childTabs.erase(tab);
        s->authorizedChildren.erase(tab);
        s->loadedChildren.erase(tab);
        if (s->selectedTab == tab) s->selectedTab = 0;
    };
    events.tabSelected = [](int32_t tab) {
        auto s = active;
        if (!s || s->failed || !OwnsTab(*s, tab) || s->selectedTab == tab) return;
        s->selectedTab = tab;
        SendStoredState(s, BridgeTab(*s));
    };
    events.tabState = [](int32_t tab, std::wstring url, std::wstring, float, bool loading, bool, bool, bool secure) {
        auto current = active;
        if (!current || current->failed || !OwnsTab(*current, tab) || current->origin.empty()) return;
        if (tab != current->tab) {
            if (secure && MatchesOrigin(url, current->origin)) {
                const bool first = current->authorizedChildren.insert(tab).second;
                const bool loaded = !loading && current->loadedChildren.insert(tab).second;
                if (current->selectedTab == tab && (first || loaded))
                    SendStoredState(current, tab);
            } else {
                current->authorizedChildren.erase(tab);
                current->loadedChildren.erase(tab);
            }
            return;
        }
        current->sawTabState = true;
        if (!MatchesOrigin(url, current->origin)) return;
        current->sawMatchingOrigin = true;
        if (!loading) current->sawLoaded = true;
        // IsLoading includes subresources and may remain true indefinitely.
        // The engine reports secure only for an HTTPS visible entry with a
        // valid certificate and no executed insecure content. Keep the exact
        // origin check above. A global first frame alone is not sufficient.
        if (secure) {
            MarkReady(current, loading ? "ready_secure_loading\r\n" : "ready_loaded\r\n");
            if (!loading) ConfirmDocument(current);
        }
    };
    events.engineStopped = [](int32_t code) {
        engineStopped = true;
        TraceMiniAppDetail(MiniDetailEvent::EngineStopped, static_cast<unsigned>(code), 0, 0, 0, true);
        auto current = active;
        Fail(current, MiniOutcomeReason::EngineStopped);
    };
    host.SetEvents(std::move(events));
    failureStage = 0;
    failureResult = S_OK;
    return s.get();
}
void TraceMiniEngineMemory(const char* line) {
    // EngineHost has already converted these into bounded numeric records.
    // Record only a fixed category here; the numeric sample stays in the
    // separate memory log and no engine-supplied text reaches MiniAppTrace.
    static const char* const categories[] = {
        "engine_mapped_snapshot ", "engine_dump_groups ", "engine_memory_snapshot ",
        "engine_gpu_memory ", "engine_cc_memory ", "engine_v8_memory ",
        "allocator_memory ", "engine_native_memory ", "engine_cpp_memory ",
        "engine_sw_image_memory ", "engine_image_memory ", "engine_code_memory ",
        "engine_memory ", "engine_cpu ", "engine_hang "
    };
    if (line) for (unsigned index = 0; index < sizeof(categories) / sizeof(categories[0]); ++index) {
        if (std::strncmp(line, categories[index], std::strlen(categories[index])) == 0) {
            TraceMiniAppDetail(MiniDetailEvent::EngineMemory, index);
            break;
        }
    }
    TraceLifecycle(line, true);
}
void TraceMiniEngineDiagnostic(MiniEngineDiagnostic code) {
    static const char* const lines[] = {
        "webapp_context_proxy0_wasm0\r\n", "webapp_context_proxy0_wasm1\r\n",
        "webapp_context_proxy1_wasm0\r\n", "webapp_context_proxy1_wasm1\r\n",
        "webapp_first_post\r\n", "webapp_receiver_missing\r\n",
        "webapp_invalid_json\r\n", "webapp_dispatch_failed\r\n",
        "webapp_dispatch_ok\r\n", "webapp_stale_document\r\n",
        "webapp_console_wasm\r\n",
        "webapp_console_syntax\r\n",
        "webapp_console_reference\r\n",
        "webapp_console_type\r\n",
        "webapp_console_security\r\n",
        "webapp_console_load\r\n",
        "webapp_console_other\r\n",
        "webapp_resource_main_network\r\n",
        "webapp_resource_main_http\r\n",
        "webapp_resource_script_network\r\n",
        "webapp_resource_script_http\r\n",
        "webapp_resource_style_network\r\n",
        "webapp_resource_style_http\r\n",
        "webapp_resource_fetch_network\r\n",
        "webapp_resource_fetch_http\r\n",
        "webapp_resource_other_network\r\n",
        "webapp_resource_other_http\r\n",
        "webapp_games_sdk_failed\r\n",
        "webapp_initial_retry_reset\r\n",
        "webapp_initial_retry_scheduled\r\n",
        "webapp_initial_retry_cancelled\r\n",
        "webapp_resource_image_network\r\n",
        "webapp_resource_image_http\r\n",
        "webapp_resource_image_subframe\r\n",
    };
    auto index = static_cast<unsigned>(code);
    if (index >= sizeof(lines) / sizeof(lines[0])) return;
    TraceMiniAppDetail(MiniDetailEvent::EngineDiagnostic, index);
    auto bit = uint64_t{1} << index;
    if (engineDiagnosticMask.fetch_or(bit) & bit) return;
    TraceLifecycle(lines[index]);
}
void TraceMiniEngineLifecycle(unsigned stage, unsigned flags) {
    if (stage > 4 || flags > 7 || ((stage != 2 && stage != 3) && flags) ||
        (stage == 2 && flags > 1)) return;
    engineLifecycleMask.fetch_or(1u << stage);
    TraceMiniAppDetail(MiniDetailEvent::EngineLifecycle, stage, flags);
}
void TraceMiniPermissionDiagnostic(unsigned category) {
    if (category >= 12) return;
    TraceMiniAppDetail(MiniDetailEvent::PermissionDiagnostic, category);
}
void TraceMiniSdkNetError(unsigned error) {
    if (!error || error > 999) return;
    TraceMiniAppDetail(MiniDetailEvent::SdkNetError, error);
}
void TraceMiniScriptDiagnostic(unsigned category, bool sdk) {
    static const char* const lines[][2] = {
        {"webapp_script_dns_sdk0\r\n", "webapp_script_dns_sdk1\r\n"},
        {"webapp_script_offline_sdk0\r\n", "webapp_script_offline_sdk1\r\n"},
        {"webapp_script_timeout_sdk0\r\n", "webapp_script_timeout_sdk1\r\n"},
        {"webapp_script_connection_sdk0\r\n", "webapp_script_connection_sdk1\r\n"},
        {"webapp_script_tls_sdk0\r\n", "webapp_script_tls_sdk1\r\n"},
        {"webapp_script_certificate_sdk0\r\n", "webapp_script_certificate_sdk1\r\n"},
        {"webapp_script_proxy_sdk0\r\n", "webapp_script_proxy_sdk1\r\n"},
        {"webapp_script_blocked_sdk0\r\n", "webapp_script_blocked_sdk1\r\n"},
        {"webapp_script_aborted_sdk0\r\n", "webapp_script_aborted_sdk1\r\n"},
        {"webapp_script_network_other_sdk0\r\n", "webapp_script_network_other_sdk1\r\n"},
        {"webapp_script_http_4xx_sdk0\r\n", "webapp_script_http_4xx_sdk1\r\n"},
        {"webapp_script_http_5xx_sdk0\r\n", "webapp_script_http_5xx_sdk1\r\n"},
        {"webapp_script_http_other_sdk0\r\n", "webapp_script_http_other_sdk1\r\n"},
    };
    if (category >= sizeof(lines) / sizeof(lines[0])) return;
    TraceMiniAppDetail(MiniDetailEvent::ScriptDiagnostic, category, sdk ? 1u : 0u);
    auto bit = 1u << (category * 2 + (sdk ? 1 : 0));
    if (scriptDiagnosticMask.fetch_or(bit) & bit) return;
    TraceLifecycle(lines[category][sdk ? 1 : 0]);
}
void TraceMiniEngineSnapshot(unsigned flags) {
    if (flags > 255) return;
    if (lastEngineSnapshot.exchange(static_cast<int>(flags)) == static_cast<int>(flags)) return;
    // Bits 0..7 are body, script, canvas, wasm, webgl, webgl2, telegram, gameproxy.
    constexpr char hex[] = "0123456789ABCDEF";
    char line[] = "webapp_snapshot_00\r\n";
    line[16] = hex[(flags >> 4) & 15];
    line[17] = hex[flags & 15];
    TraceMiniAppDetail(MiniDetailEvent::Snapshot, flags);
    TraceLifecycle(line);
}
void TraceMiniConnectionDiagnostic(unsigned category, unsigned relation) {
    static const char* const lines[][3] = {
        {"webapp_connection_closed_same\r\n", "webapp_connection_closed_cross\r\n", "webapp_connection_closed_unknown\r\n"},
        {"webapp_connection_reset_same\r\n", "webapp_connection_reset_cross\r\n", "webapp_connection_reset_unknown\r\n"},
        {"webapp_connection_refused_same\r\n", "webapp_connection_refused_cross\r\n", "webapp_connection_refused_unknown\r\n"},
        {"webapp_connection_aborted_same\r\n", "webapp_connection_aborted_cross\r\n", "webapp_connection_aborted_unknown\r\n"},
        {"webapp_connection_failed_same\r\n", "webapp_connection_failed_cross\r\n", "webapp_connection_failed_unknown\r\n"},
        {"webapp_connection_address_invalid_same\r\n", "webapp_connection_address_invalid_cross\r\n", "webapp_connection_address_invalid_unknown\r\n"},
        {"webapp_connection_address_unreachable_same\r\n", "webapp_connection_address_unreachable_cross\r\n", "webapp_connection_address_unreachable_unknown\r\n"},
    };
    if (category >= sizeof(lines) / sizeof(lines[0]) || relation >= 3) return;
    TraceMiniAppDetail(MiniDetailEvent::ConnectionDiagnostic, category, relation);
    const auto bit = 1u << (category * 3 + relation);
    if (connectionDiagnosticMask.fetch_or(bit) & bit) return;
    TraceLifecycle(lines[category][relation]);
}
void TraceMiniScriptNetError(int error, unsigned relation) {
    if (error >= 0 || error < -999 || relation >= 3) return;
    TraceMiniAppDetail(MiniDetailEvent::ScriptNetError, static_cast<unsigned>(-error), relation);
    const int key = -error * 3 + static_cast<int>(relation);
    {
        std::lock_guard<std::mutex> lock(netDiagnosticMutex);
        for (unsigned i = 0; i < netDiagnosticCount; ++i)
            if (netDiagnosticKeys[i] == key) return;
        if (netDiagnosticCount >= 8) return;
        netDiagnosticKeys[netDiagnosticCount++] = key;
    }
    static const char* const relations[] = {"same", "cross", "unknown"};
    char line[64]{};
    std::snprintf(line, sizeof(line), "webapp_script_net_%d_%s\r\n", error, relations[relation]);
    TraceLifecycle(line);
}
void TraceMiniRuntimeDiagnostic(unsigned kind, unsigned category) {
    static const char* const lines[][6] = {
        {"webapp_runtime_error_wasm\r\n", "webapp_runtime_error_syntax\r\n", "webapp_runtime_error_reference\r\n", "webapp_runtime_error_type\r\n", "webapp_runtime_error_security\r\n", "webapp_runtime_error_other\r\n"},
        {"webapp_runtime_rejection_wasm\r\n", "webapp_runtime_rejection_syntax\r\n", "webapp_runtime_rejection_reference\r\n", "webapp_runtime_rejection_type\r\n", "webapp_runtime_rejection_security\r\n", "webapp_runtime_rejection_other\r\n"},
        {"webapp_runtime_script_wasm\r\n", "webapp_runtime_script_syntax\r\n", "webapp_runtime_script_reference\r\n", "webapp_runtime_script_type\r\n", "webapp_runtime_script_security\r\n", "webapp_runtime_script_other\r\n"},
    };
    if (kind >= 3 || category >= 6 || (kind == 2 && category != 5)) return;
    TraceMiniAppDetail(MiniDetailEvent::RuntimeDiagnostic, kind, category);
    const auto bit = 1u << (kind * 6 + category);
    if (runtimeDiagnosticMask.fetch_or(bit) & bit) return;
    TraceLifecycle(lines[kind][category]);
}
void TraceMiniMediaPresence(unsigned flags) {
    if (flags > 7) return;
    char line[] = "webapp_media_0\r\n";
    line[13] = static_cast<char>('0' + flags);
    TraceLifecycle(line);
}

void TraceMiniDocumentSnapshot(unsigned flags) {
    if (flags > 63 || documentSnapshot.exchange(static_cast<int>(flags)) == static_cast<int>(flags)) return;
    char line[48]{};
    std::snprintf(line, sizeof(line), "webapp_document_state_%u_scripts_%X\r\n", flags & 3, flags >> 2);
    TraceMiniAppDetail(MiniDetailEvent::DocumentSnapshot, flags);
    TraceLifecycle(line);
}
void TraceMiniSubframeFailure(bool network) {
    const unsigned code = network ? 1u : 0u;
    TraceMiniAppDetail(MiniDetailEvent::SubframeFailure, code);
    TraceLifecycle(network ? "webapp_subframe_network\r\n" : "webapp_subframe_http\r\n");
}
void TraceMiniSubframeDetail(unsigned stage, int net, unsigned http, unsigned origin) {
    if (stage > 1 || net < -1000 || net > 0 ||
        (http && (http < 100 || http > 599)) || origin > 2) return;
    // The detailed code is stage*3+origin; aux is -net*1000+http.
    // This preserves the complete sanitized tuple with the event timestamp.
    TraceMiniAppDetail(MiniDetailEvent::SubframeDetail, stage * 3 + origin,
                       static_cast<unsigned>(-net) * 1000 + http);
    char line[112]{};
    std::snprintf(line, sizeof(line), "engine_subframe_detail stage=%u net=%d http=%u origin=%u\r\n",
                  stage, net, http, origin);
    TraceMiniEngineMemory(line);
}
void TraceMiniScriptDetail(unsigned detail) {
    if (detail >= 80) return;
    TraceMiniAppDetail(MiniDetailEvent::ScriptDetail, detail);
    char line[48]{};
    std::snprintf(line, sizeof(line), "webapp_script_detail_%02X\r\n", detail);
    TraceLifecycle(line);
}
void TraceMiniScriptReset(unsigned category) {
    static const char* const lines[] = {
        "webapp_script_reset_telegram_games\r\n", "webapp_script_reset_telegram_web\r\n",
        "webapp_script_reset_same\r\n", "webapp_script_reset_cross\r\n",
        "webapp_script_reset_unknown\r\n"
    };
    if (category >= sizeof(lines) / sizeof(lines[0])) return;
    TraceMiniAppDetail(MiniDetailEvent::ScriptReset, category);
    const auto bit = 1u << category;
    if (scriptResetMask.fetch_or(bit) & bit) return;
    TraceLifecycle(lines[category]);
}
void TraceMiniRetrySkip(unsigned reason) {
    static const char* const lines[] = {
        "webapp_retry_skip_navigation\r\n", "webapp_retry_skip_document\r\n",
        "webapp_retry_skip_origin\r\n", "webapp_retry_skip_loading\r\n",
        "webapp_retry_skip_interaction\r\n", "webapp_retry_skip_entry\r\n",
        "webapp_retry_skip_event_or_attempt\r\n", "webapp_retry_skip_recheck\r\n"
    };
    if (reason < 1 || reason > 8) return;
    TraceMiniAppDetail(MiniDetailEvent::RetrySkip, reason);
    const auto bit = 1u << (reason - 1);
    if (retrySkipMask.fetch_or(bit) & bit) return;
    TraceLifecycle(lines[reason - 1]);
}
void InitializeMiniPresentationTrace() {
#if defined(_DEBUG) || defined(AMUGRAM_NATIVE_DIAGNOSTICS)
    std::lock_guard<std::mutex> lock(lifecycleTraceMutex);
    detailSession.fetch_add(1);
    detailStartTick.store(GetTickCount64());
    detailRecords.store(0);
    detailDropped.store(0);
    for (auto& start : detailRateWindowStart) start = 0;
    for (auto& count : detailRateWindowCount) count = 0;
    engineDiagnosticMask.store(0);
    engineLifecycleMask.store(0);
    scriptResetMask.store(0);
    scriptDiagnosticMask.store(0);
    connectionDiagnosticMask.store(0);
    runtimeDiagnosticMask.store(0);
    retrySkipMask.store(0);
    documentSnapshot.store(-1);
    {
        std::lock_guard<std::mutex> lock(netDiagnosticMutex);
        netDiagnosticCount = 0;
    }
    lastEngineSnapshot.store(-1);
    try {
        auto folder = std::wstring(Windows::Storage::ApplicationData::Current().LocalFolder().Path());
        InstallMiniExceptionTrace(folder);
        mini_exception_diagnostics::InstallMiniExceptionDiagnostics(folder);
        if (mini_exit_diagnostics::logFile == INVALID_HANDLE_VALUE) {
            CREATEFILE2_EXTENDED_PARAMETERS options{};
            options.dwSize = sizeof(options);
            options.dwFileAttributes = FILE_ATTRIBUTE_NORMAL;
            mini_exit_diagnostics::logFile = CreateFile2((folder + L"\\MiniAppProcessExit.txt").c_str(),
                FILE_APPEND_DATA | FILE_READ_ATTRIBUTES, FILE_SHARE_READ | FILE_SHARE_WRITE,
                OPEN_ALWAYS, &options);
        }
        presentationTracePath = folder + L"\\MiniAppPresentation.txt";
        lifecycleTracePath = folder + L"\\MiniAppLifecycle.txt";
        memoryTracePath = folder + L"\\MiniAppMemory.txt";
        detailTracePath = folder + L"\\MiniAppTrace.txt";
    } catch (winrt::hresult_error const&) {
        presentationTracePath.clear();
        detailTracePath.clear();
    }
#endif
}
void TraceMiniPresentation(int mode) {
#if defined(_DEBUG) || defined(AMUGRAM_NATIVE_DIAGNOSTICS)
    if (presentationTracePath.empty() || mode < 0 || mode > 3) return;
    CREATEFILE2_EXTENDED_PARAMETERS options{};
    options.dwSize = sizeof(options);
    options.dwFileAttributes = FILE_ATTRIBUTE_NORMAL;
    HANDLE file = CreateFile2(presentationTracePath.c_str(), FILE_APPEND_DATA | FILE_READ_ATTRIBUTES,
        FILE_SHARE_READ | FILE_SHARE_WRITE, OPEN_ALWAYS, &options);
    if (file == INVALID_HANDLE_VALUE) return;
    LARGE_INTEGER size{};
    bool full = GetFileSizeEx(file, &size) && size.QuadPart >= 4096;
    CloseHandle(file);
    if (full) {
        file = CreateFile2(presentationTracePath.c_str(), GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE,
            CREATE_ALWAYS, &options);
    } else {
        file = CreateFile2(presentationTracePath.c_str(), FILE_APPEND_DATA, FILE_SHARE_READ | FILE_SHARE_WRITE,
            OPEN_EXISTING, &options);
    }
    if (file == INVALID_HANDLE_VALUE) return;
    const char* line = mode == 0 ? "bitmap\r\n" : mode == 1 ? "d3d11\r\n" :
        mode == 2 ? "angle\r\n" : "compositor\r\n";
    DWORD written = 0;
    WriteFile(file, line, static_cast<DWORD>(std::strlen(line)), &written, nullptr);
    CloseHandle(file);
#else
    (void)mode;
#endif
}
extern "C" void* MiniCreate(void** root, MiniEvent cb, MiniFailure failure, void* context) {
    failureResult = E_FAIL;
    if (root) *root = nullptr;
    try { return MiniCreateImpl(root, cb, failure, context); }
    catch (winrt::hresult_error const& e) { failureResult = e.code(); }
    catch (...) { failureResult = E_FAIL; }
    if (failureStage > 1)
        TraceMiniAppDetail(MiniDetailEvent::CreateFailed, static_cast<unsigned>(failureStage),
                           0, static_cast<unsigned>(failureResult), 0, true);
    if (root && *root) {
        active.reset();
        static_cast<IUnknown*>(*root)->Release();
        *root = nullptr;
    }
    return nullptr;
}
extern "C" int MiniFailureStage() { return failureStage; }
extern "C" long MiniFailureResult() { return failureResult; }
extern "C" bool MiniIsMemoryPressureFailure(void* p) {
    return active && active.get() == p && active->memoryPressureFailure;
}
extern "C" void MiniNavigate(void* p, const wchar_t* url, const wchar_t* origin) {
    auto s = static_cast<State*>(p);
    if (!s || s != active.get() || s->failed || !url || !origin) return;
    auto& host = engine::EngineHost::Get();
    TraceMiniAppDetail(MiniDetailEvent::Navigate, host.started() ? 1u : 0u);
    auto module = LoadPackagedLibrary(L"venetium_engine.dll", 0);
    if (!module) {
        const auto loadError = GetLastError();
        TraceMiniAppDetail(MiniDetailEvent::NavigateFailed, 1, 0,
                           static_cast<unsigned>(HRESULT_FROM_WIN32(loadError)), 0, true);
        return;
    }
    // The loader has already validated this image. Record its bounds while
    // normal execution is safe so the exception filter needs no loader calls.
#if defined(_DEBUG) || defined(AMUGRAM_NATIVE_DIAGNOSTICS)
    const auto base = reinterpret_cast<const unsigned char*>(module);
    const auto dos = reinterpret_cast<const IMAGE_DOS_HEADER*>(base);
    if (dos->e_magic == IMAGE_DOS_SIGNATURE) {
        const auto nt = reinterpret_cast<const IMAGE_NT_HEADERS*>(base + dos->e_lfanew);
        if (nt->Signature == IMAGE_NT_SIGNATURE) {
            exceptionEngineBase.store(reinterpret_cast<uintptr_t>(module));
            exceptionEngineSize.store(nt->OptionalHeader.SizeOfImage);
        }
    }
    mini_exception_diagnostics::RefreshMiniExceptionModules(module);
#endif
    auto authorize = reinterpret_cast<decltype(&venetium_w10m_webapp_authorize_origin)>(GetProcAddress(module, "venetium_w10m_webapp_authorize_origin"));
    FreeLibrary(module);
    if (!authorize) {
        TraceMiniAppDetail(MiniDetailEvent::NavigateFailed, 2, 0,
                           static_cast<unsigned>(HRESULT_FROM_WIN32(ERROR_PROC_NOT_FOUND)), 0, true);
        return;
    }
    auto u = engine::Narrow(url), o = engine::Narrow(origin);
    if (!s->localPermissions.empty()) {
        if (host.api().permission_reply)
            for (auto id : s->localPermissions) host.api().permission_reply(id, 0);
        s->localPermissions.clear();
    }
    if (!s->url.empty()) s->pending.clear();
    s->url = u; s->origin = o;
    s->ready = false;
    s->documentConfirmed = false;
    s->initialState.clear();
    s->guardRecoveryActive = false;
    s->guardObserved = false;
    s->emergencySampleStarted = {};
    s->previousMemorySample = {};
    s->previousMemoryUsage = 0;
    s->sawTabState = s->sawMatchingOrigin = s->sawLoaded = s->sawFrame = false;
    StartWatchdog(active);
    if (s->starting) return;
    if (host.started()) {
        StartMemorySampling(active);
        // A new page owns a new EngineView even when the process-wide engine
        // survives the previous close. Reattach rendering and input sizing.
        s->view->Start();
        const auto oldTab = s->tab;
        SetRootTab(*s, 0);
        if (oldTab && host.api().tab_close) host.api().tab_close(oldTab);
        // Create the contents without navigating an extra blank document.
        // Authorization is queued before the real navigation below.
        SetRootTab(*s, host.api().tab_create("", 1));
        if (!s->tab) {
            TraceMiniAppDetail(MiniDetailEvent::TabCreateFailed, 1, 0, 0, 0, true);
            Fail(active, MiniOutcomeReason::TabCreate);
            return;
        }
        TraceMiniAppDetail(MiniDetailEvent::TabCreate, 1);
        authorize(s->tab, s->origin.c_str());
        host.api().tab_navigate(s->tab, s->url.c_str());
        TraceMiniAppDetail(MiniDetailEvent::TabNavigate, 1);
        return;
    }
    auto data = Windows::Storage::ApplicationData::Current();
    engine::StartParams params;
    params.installDir = std::wstring(Windows::ApplicationModel::Package::Current().InstalledLocation().Path());
    params.profileDir = std::wstring(data.LocalFolder().Path()) + L"\\VenetiumMiniApps";
    params.cacheDir = std::wstring(data.LocalCacheFolder().Path()) + L"\\VenetiumMiniApps";
    params.tempDir = std::wstring(data.TemporaryFolder().Path());
    params.scale = s->scale;
    // Keep JIT enabled for local ARM builds. Store uploads use jitless for
    // restricted-capability compliance, so their manifest does not declare
    // codeGeneration and script execution remains available without JIT.
#if defined(AMUGRAM_STORE_UPLOAD) || defined(AMUGRAM_LOCAL_JITLESS_PROBE)
    params.jit = false;
#else
    params.jit = true;
#endif
    try {
        const auto limit = Windows::System::MemoryManager::AppMemoryUsageLimit();
        if (limit > 0 && limit <= 512ULL * 1024 * 1024) {
            // These are evictable caches, not page or JavaScript limits.
            // The browser shares the phone quota with TDLib and the XAML UI.
            params.switches = "--vw-compact-js "
                "--skia-resource-cache-limit-mb=8 "
                "--enable-features=MemoryCacheStrongReference:"
                "memory_cache_strong_ref_total_size_threshold/4194304/"
                "memory_cache_strong_ref_resource_size_threshold/1048576";
            TraceLifecycle("bounded_graphics_caches\r\n", true);
        }
    } catch (winrt::hresult_error const&) {}
    // Let Venetium select GPU raster and its presentation fallback. The
    // forced CPU raster path did not resolve the memory growth on Lumia.
    // Use the actual ID returned by tab_create. Avoid keeping a
    // second, hidden bootstrap WebContents alive for the entire session.
    // Hide browser scrollbars in Mini Apps while retaining touch scrolling.
    params.switches += " --vw-no-initial-tab --hide-scrollbars";
    params.initialUrl.clear();
    // Let Venetium's presentation guard select GPU, D3D11 or bitmap fallback.
    CreateDirectoryW(params.profileDir.c_str(), nullptr);
    s->starting = true;
    auto keep = active;
    s->view->WhenRoomKnown([s,keep,params,authorize] {
        if (s != active.get()) return;
        auto& host = engine::EngineHost::Get();
        s->starting = false;
        TraceLifecycle("engine_start_before\r\n", true);
        const auto startedAt = GetTickCount64();
        if (!host.Start(params)) {
            const auto startError = GetLastError();
            TraceMiniAppDetail(MiniDetailEvent::EngineStartFailed, 0, 0,
                               static_cast<unsigned>(startError ? HRESULT_FROM_WIN32(startError) : E_FAIL),
                               GetTickCount64() - startedAt, true);
            TraceLifecycle("engine_start_failed\r\n", true);
            Fail(keep, MiniOutcomeReason::EngineStart);
            return;
        }
        TraceMiniAppDetail(MiniDetailEvent::EngineStart, 0, 0, 0,
                           GetTickCount64() - startedAt);
        TraceLifecycle("engine_start_after\r\n", true);
        StartMemorySampling(keep);
        s->view->Start();
        SetRootTab(*s, host.api().tab_create("", 1));
        if (s->tab) {
            TraceMiniAppDetail(MiniDetailEvent::TabCreate, 0);
            authorize(s->tab, s->origin.c_str());
            TraceLifecycle("tab_navigate_before\r\n", true);
            host.api().tab_navigate(s->tab, s->url.c_str());
            TraceMiniAppDetail(MiniDetailEvent::TabNavigate, 0);
            TraceLifecycle("tab_navigate_after\r\n", true);
        } else {
            TraceMiniAppDetail(MiniDetailEvent::TabCreateFailed, 0, 0, 0, 0, true);
            TraceLifecycle("tab_create_failed\r\n", true);
            Fail(keep, MiniOutcomeReason::TabCreate);
        }
    });
}
extern "C" void MiniPermissionReply(void* p, int32_t id, bool granted) {
    auto s = static_cast<State*>(p);
    if (!s || s != active.get() || !s->localPermissions.erase(id)) return;
    TraceMiniAppDetail(MiniDetailEvent::PermissionReply, granted ? 1u : 0u);
    auto& host = engine::EngineHost::Get();
    if (host.api().permission_reply) host.api().permission_reply(id, granted ? 1 : 0);
    if (s->localPermissions.empty() && !s->ready && !s->failed) StartWatchdog(active);
}
extern "C" void MiniSend(void* p, const wchar_t* type, const wchar_t* json) {
    auto s = static_cast<State*>(p);
    if (!s || s != active.get() || s->failed || !type || !json) return;
    RememberInitialState(active, engine::Narrow(type), engine::Narrow(json));
    if (!s->ready) {
        if (s->pending.size() < 64) s->pending.emplace_back(engine::Narrow(type), engine::Narrow(json));
        return;
    }
    const auto target = BridgeTab(*s);
    if (!target) return;
    auto module = LoadPackagedLibrary(L"venetium_engine.dll", 0);
    if (!module) return;
    auto send = reinterpret_cast<decltype(&venetium_w10m_webapp_send_event)>(GetProcAddress(module, "venetium_w10m_webapp_send_event"));
    if (send) send(target, engine::Narrow(type).c_str(), engine::Narrow(json).c_str());
    FreeLibrary(module);
}
extern "C" void MiniSetApplicationSuspended(bool suspended) {
    try {
        auto& host = engine::EngineHost::Get();
        if (host.started() && host.api().app_state) host.api().app_state(suspended ? 1 : 0);
    } catch (...) {}
}
extern "C" void MiniClose(void* p) {
    auto s = static_cast<State*>(p);
    if (!s || s != active.get()) return;
    TraceLifecycle("native_close\r\n", true);
#if defined(AMUGRAM_NATIVE_DIAGNOSTICS)
    TraceCloseCommit("close_begin");
#endif
    auto keep = active;
    TraceMiniAppDetail(MiniDetailEvent::Close, 0, detailDropped.load(), 0, 0, true);
    TraceMiniAppOutcome(keep, MiniOutcomeReason::Closed);
    try { StopWatchdog(keep); } catch (...) {}
    try { StopMemorySampling(keep); } catch (...) {}
    active.reset();
    auto& host = engine::EngineHost::Get();
    if (host.api().permission_reply)
        for (auto id : s->localPermissions) host.api().permission_reply(id, 0);
    s->localPermissions.clear();
    // Close popup descendants too. Their WebContents can retain renderer and
    // graphics allocations after the root view has been detached.
    if (host.api().tab_close) {
        for (auto tab : s->childTabs) {
            try { if (tab && tab != s->tab) host.api().tab_close(tab); } catch (...) {}
        }
        if (s->tab) {
            pendingCloseTrimTab = s->tab;
            try { host.api().tab_close(s->tab); }
            catch (...) { pendingCloseTrimTab = 0; }
        }
    }
    TraceMiniAppDetail(MiniDetailEvent::ViewStop, 3, 0, 0, 0, true);
    try {
        s->view->Stop();
        TraceMiniAppDetail(MiniDetailEvent::ViewStop, 4, 0, 0, 0, true);
    } catch (...) {
        TraceMiniAppDetail(MiniDetailEvent::ViewStop, 5, 0, 0, 0, true);
        TraceLifecycle("view_stop_failed\r\n", true);
    }
    // Compare this with the next native_create and launch samples to detect
    // growth across opens. Tab destruction and collection are asynchronous.
#if defined(_DEBUG) || defined(AMUGRAM_NATIVE_DIAGNOSTICS)
    try {
        char line[128]{};
        sprintf_s(line, sizeof(line), "close_memory usage=%llu limit=%llu\r\n",
            static_cast<unsigned long long>(Windows::System::MemoryManager::AppMemoryUsage()),
            static_cast<unsigned long long>(Windows::System::MemoryManager::AppMemoryUsageLimit()));
        TraceLifecycle(line, true);
        TraceCycleMemory(line);
    } catch (...) {}
#endif
    // Request a trim even if the engine does not deliver tabClosed. The
    // notification performs a second trim after asynchronous destruction.
    RequestCloseTrim();

}
