#pragma once

// Diagnostic only. Intercepts named static imports in one trusted, loaded
// application DLL. Does not cover delay imports, dynamic lookup or CRT internal
// termination paths. The caller must keep both the DLL and log handle alive.
#include <windows.h>
#include <cstdint>

#if defined(_DEBUG) || defined(AMUGRAM_NATIVE_DIAGNOSTICS)
namespace mini_exit_diagnostics {

#if defined(_M_ARM)
extern "C" uintptr_t CaptureMiniDiagnosticSp() noexcept;
#endif

inline HANDLE logFile = INVALID_HANDLE_VALUE;
inline volatile LONG writing = 0;

// Read only committed, accessible stack memory. SEH also handles a region
// changing between VirtualQuery and the read.
inline bool ReadWord(uintptr_t address, uint32_t* value) noexcept {
    MEMORY_BASIC_INFORMATION info{};
    if (!VirtualQuery(reinterpret_cast<void*>(address), &info, sizeof(info)) ||
        info.State != MEM_COMMIT || (info.Protect & (PAGE_GUARD | PAGE_NOACCESS))) return false;
    const auto base = reinterpret_cast<uintptr_t>(info.BaseAddress);
    if (address < base || address - base > info.RegionSize ||
        sizeof(*value) > info.RegionSize - (address - base)) return false;
    __try {
        *value = *reinterpret_cast<volatile const uint32_t*>(address);
        return true;
    } __except (EXCEPTION_EXECUTE_HANDLER) {
        return false;
    }
}
inline void Record(char kind, UINT code, char target) noexcept {
    if (logFile == INVALID_HANDLE_VALUE ||
        InterlockedCompareExchange(&writing, 1, 0) != 0) return;
    char buffer[4096];
    size_t pos = 0;
    auto add = [&](char c) { if (pos < sizeof(buffer)) buffer[pos++] = c; };
    auto hex = [&](uintptr_t value) {
        constexpr char digits[] = "0123456789ABCDEF";
        for (int n = int(sizeof(value) * 2) - 1; n >= 0; --n)
            add(digits[(value >> (n * 4)) & 15]);
    };
    add('e'); add('x'); add('i'); add('t'); add(' '); add(kind); add(' ');
    hex(code); add(' '); add('t'); add('a'); add('r'); add('g'); add('e'); add('t');
    add('='); add(target); add('\r'); add('\n');
    // Persist entry before stack walking or querying modules.
    DWORD written = 0;
    WriteFile(logFile, buffer, static_cast<DWORD>(pos), &written, nullptr);
    FlushFileBuffers(logFile);
    pos = 0;
#if defined(_M_ARM)
    // The leaf helper reads SP without changing the stack.
    const auto stackAnchor = CaptureMiniDiagnosticSp();
    add('s'); add('p'); add('=');
#else
    // Other architectures retain a labeled local-address fallback.
    uint32_t anchor = 0;
    const auto stackAnchor = reinterpret_cast<uintptr_t>(&anchor);
    add('s'); add('t'); add('a'); add('c'); add('k'); add('_');
    add('a'); add('n'); add('c'); add('h'); add('o'); add('r'); add('=');
#endif
    hex(stackAnchor); add('\r'); add('\n');
    for (unsigned i = 0; i < 32; ++i) {
        uint32_t word = 0;
        if (!ReadWord(stackAnchor + i * sizeof(word), &word)) break;
        add(' '); hex(word); add('\r'); add('\n');
    }
    void* frames[32]{};
    const WORD count = RtlCaptureStackBackTrace(0, 32, frames, nullptr);
    for (WORD i = 0; i < count && pos < sizeof(buffer) - 100; ++i) {
        MEMORY_BASIC_INFORMATION info{};
        const auto address = reinterpret_cast<uintptr_t>(frames[i]);
        const auto queried = VirtualQuery(frames[i], &info, sizeof(info));
        const auto base = queried && info.Type == MEM_IMAGE
            ? reinterpret_cast<uintptr_t>(info.AllocationBase) : uintptr_t(0);
        wchar_t name[MAX_PATH]{};
        DWORD length = base ? GetModuleFileNameW(reinterpret_cast<HMODULE>(base), name, MAX_PATH) : 0;
        if (length >= MAX_PATH) length = 0;
        DWORD start = 0;
        for (DWORD n = 0; n < length; ++n)
            if (name[n] == L'\\' || name[n] == L'/') start = n + 1;
        add(' ');
        for (DWORD n = start; n < length && n - start < 80; ++n)
            add(name[n] < 128 ? char(name[n]) : '?');
        add('+'); hex(base && address >= base ? address - base : address);
        add('\r'); add('\n');
    }
    written = 0;
    WriteFile(logFile, buffer, static_cast<DWORD>(pos), &written, nullptr);
    FlushFileBuffers(logFile);
    InterlockedExchange(&writing, 0);
}

// Each application module keeps its own original CRT/NT import addresses.
enum ImportKind : unsigned { CrtExit, CrtQuickExit, CrtAbort, NtTerminate, RtlExit, WinExit, WinTerminate, KindCount };
constexpr unsigned ModuleCount = 7;
inline void* originals[ModuleCount][KindCount]{};
using CrtExitFn = void (__cdecl*)(int);
using CrtAbortFn = void (__cdecl*)();
using NtTerminateFn = LONG (NTAPI*)(HANDLE, LONG);
using RtlExitFn = void (NTAPI*)(LONG);
using WinExitFn = void (WINAPI*)(UINT);
using WinTerminateFn = BOOL (WINAPI*)(HANDLE, UINT);
template<unsigned M> inline void WINAPI OnWinExit(UINT code) {
    Record('E', code, 'S');
    reinterpret_cast<WinExitFn>(originals[M][WinExit])(code);
}
template<unsigned M> inline BOOL WINAPI OnWinTerminate(HANDLE process, UINT code) {
    const DWORD lastError = GetLastError();
    const DWORD pid = process == GetCurrentProcess() ? GetCurrentProcessId() : GetProcessId(process);
    Record('T', code, pid == GetCurrentProcessId() ? 'S' : pid ? 'O' : '?');
    SetLastError(lastError);
    return reinterpret_cast<WinTerminateFn>(originals[M][WinTerminate])(process, code);
}
template<unsigned M> inline void __cdecl OnCrtExit(int code) {
    Record('C', static_cast<UINT>(code), 'S');
    reinterpret_cast<CrtExitFn>(originals[M][CrtExit])(code);
}
template<unsigned M> inline void __cdecl OnCrtQuickExit(int code) {
    Record('Q', static_cast<UINT>(code), 'S');
    reinterpret_cast<CrtExitFn>(originals[M][CrtQuickExit])(code);
}
template<unsigned M> inline void __cdecl OnCrtAbort() {
    Record('A', 0, 'S'); // abort has no exit-code argument
    reinterpret_cast<CrtAbortFn>(originals[M][CrtAbort])();
}
template<unsigned M> inline LONG NTAPI OnNtTerminate(HANDLE process, LONG code) {
    const DWORD lastError = GetLastError();
    const DWORD pid = process == GetCurrentProcess() ? GetCurrentProcessId() : GetProcessId(process);
    Record('N', static_cast<UINT>(code), pid == GetCurrentProcessId() ? 'S' : pid ? 'O' : '?');
    SetLastError(lastError);
    return reinterpret_cast<NtTerminateFn>(originals[M][NtTerminate])(process, code);
}
template<unsigned M> inline void NTAPI OnRtlExit(LONG code) {
    Record('R', static_cast<UINT>(code), 'S');
    reinterpret_cast<RtlExitFn>(originals[M][RtlExit])(code);
}
template<unsigned M> inline void* Wrapper(ImportKind kind) noexcept {
    switch (kind) {
    case WinExit: return reinterpret_cast<void*>(&OnWinExit<M>);
    case WinTerminate: return reinterpret_cast<void*>(&OnWinTerminate<M>);
    case CrtExit: return reinterpret_cast<void*>(&OnCrtExit<M>);
    case CrtQuickExit: return reinterpret_cast<void*>(&OnCrtQuickExit<M>);
    case CrtAbort: return reinterpret_cast<void*>(&OnCrtAbort<M>);
    case NtTerminate: return reinterpret_cast<void*>(&OnNtTerminate<M>);
    case RtlExit: return reinterpret_cast<void*>(&OnRtlExit<M>);
    default: return nullptr;
    }
}
inline void* WrapperFor(unsigned moduleIndex, ImportKind kind) noexcept {
    switch (moduleIndex) {
    case 0: return Wrapper<0>(kind);
    case 1: return Wrapper<1>(kind);
    case 2: return Wrapper<2>(kind);
    case 3: return Wrapper<3>(kind);
    case 4: return Wrapper<4>(kind);
    case 5: return Wrapper<5>(kind);
    case 6: return Wrapper<6>(kind);
    default: return nullptr;
    }
}
struct Result { unsigned matched; unsigned patched; unsigned failed; DWORD lastError; HMODULE crtModule; };

// Resolve only a genuine ucrtbase image reached through an application's
// named CRT termination import. API-set imports may resolve to ucrtbase.
inline HMODULE FindUcrtImage(void* address) noexcept {
    MEMORY_BASIC_INFORMATION info{};
    if (!address || !VirtualQuery(address, &info, sizeof(info)) ||
        info.Type != MEM_IMAGE || !info.AllocationBase) return nullptr;
    auto module = static_cast<HMODULE>(info.AllocationBase);
    wchar_t path[MAX_PATH]{};
    const DWORD length = GetModuleFileNameW(module, path, MAX_PATH);
    if (!length || length >= MAX_PATH) return nullptr;
    DWORD start = 0;
    for (DWORD i = 0; i < length; ++i)
        if (path[i] == L'\\' || path[i] == L'/') start = i + 1;
    constexpr wchar_t expected[] = L"ucrtbase.dll";
    if (length - start != (sizeof(expected) / sizeof(expected[0])) - 1) return nullptr;
    for (DWORD i = 0; start + i < length; ++i) {
        wchar_t c = path[start + i];
        if (c >= L'A' && c <= L'Z') c += L'a' - L'A';
        if (c != expected[i]) return nullptr;
    }
    return module;
}
// Call once after LoadPackagedLibrary and before starting the engine. A failed
// protection change leaves the import untouched. No executable page is modified.
inline Result Install(HMODULE module, HANDLE file, unsigned moduleIndex = 0) noexcept {
    Result result{};
    if (!module || file == INVALID_HANDLE_VALUE || file == nullptr || moduleIndex >= ModuleCount) return result;
    logFile = file;
    const auto base = reinterpret_cast<const unsigned char*>(module);
    const auto dos = reinterpret_cast<const IMAGE_DOS_HEADER*>(base);
    if (dos->e_magic != IMAGE_DOS_SIGNATURE || dos->e_lfanew < sizeof(*dos) ||
        dos->e_lfanew > 0x100000) return result;
    const auto nt = reinterpret_cast<const IMAGE_NT_HEADERS*>(base + dos->e_lfanew);
    if (nt->Signature != IMAGE_NT_SIGNATURE ||
        nt->OptionalHeader.Magic != IMAGE_NT_OPTIONAL_HDR_MAGIC ||
        nt->OptionalHeader.NumberOfRvaAndSizes <= IMAGE_DIRECTORY_ENTRY_IMPORT) return result;
    const size_t size = nt->OptionalHeader.SizeOfImage;
    auto valid = [size](size_t rva, size_t length) {
        return rva < size && length <= size - rva;
    };
    const auto dir = nt->OptionalHeader.DataDirectory[IMAGE_DIRECTORY_ENTRY_IMPORT];
    if (!dir.VirtualAddress || !valid(dir.VirtualAddress, dir.Size)) return result;
    const size_t descriptors = dir.Size / sizeof(IMAGE_IMPORT_DESCRIPTOR);
    auto imports = reinterpret_cast<const IMAGE_IMPORT_DESCRIPTOR*>(base + dir.VirtualAddress);
    for (size_t d = 0; d < descriptors && imports[d].Name; ++d) {
        const auto lookup = imports[d].OriginalFirstThunk;
        const auto iat = imports[d].FirstThunk;
        if (!lookup || !iat) continue;
        for (size_t n = 0;; ++n) {
            const size_t a = size_t(lookup) + n * sizeof(IMAGE_THUNK_DATA);
            const size_t b = size_t(iat) + n * sizeof(IMAGE_THUNK_DATA);
            if (!valid(a, sizeof(IMAGE_THUNK_DATA)) || !valid(b, sizeof(IMAGE_THUNK_DATA))) break;
            const auto thunk = reinterpret_cast<const IMAGE_THUNK_DATA*>(base + a);
            if (!thunk->u1.AddressOfData) break;
            if (IMAGE_SNAP_BY_ORDINAL(thunk->u1.Ordinal)) continue;
            const size_t nameRva = static_cast<size_t>(thunk->u1.AddressOfData);
            if (!valid(nameRva, sizeof(WORD) + 1)) continue;
            const char* name = reinterpret_cast<const char*>(base + nameRva + sizeof(WORD));
            const size_t remaining = size - nameRva - sizeof(WORD);
            auto equals = [name, remaining](const char* text) {
                size_t k = 0;
                while (k < remaining && text[k] && name[k] == text[k]) ++k;
                return k < remaining && !text[k] && !name[k];
            };
            ImportKind kind = KindCount;
            if (equals("exit")) kind = CrtExit;
            else if (equals("_exit")) kind = CrtQuickExit;
            else if (equals("abort")) kind = CrtAbort;
            else if (equals("NtTerminateProcess")) kind = NtTerminate;
            else if (equals("RtlExitUserProcess")) kind = RtlExit;
            else if (equals("ExitProcess")) kind = WinExit;
            else if (equals("TerminateProcess")) kind = WinTerminate;
            void* replacement = kind != KindCount ? WrapperFor(moduleIndex, kind) : nullptr;
            if (!replacement) continue;
            ++result.matched;
            auto slot = reinterpret_cast<void* volatile*>(const_cast<unsigned char*>(base) + b);
            const auto old = *slot;
            if (!old || old == replacement) continue;
            // Capture the resolved CRT image before replacing the slot.
            // Never infer its address from an API-set descriptor name.
            if (moduleIndex != 6 && !result.crtModule &&
                (kind == CrtExit || kind == CrtQuickExit || kind == CrtAbort))
                result.crtModule = FindUcrtImage(old);
            if (kind != KindCount) {
                void*& original = originals[moduleIndex][kind];
                if (original && original != old) {
                    ++result.failed; result.lastError = ERROR_INVALID_DATA; continue;
                }
                original = old;
            }
            ULONG protection = 0;
            if (!VirtualProtectFromApp(const_cast<void**>(slot), sizeof(void*), PAGE_READWRITE, &protection)) {
                ++result.failed; result.lastError = GetLastError(); continue;
            }
            if (InterlockedCompareExchangePointer(slot, replacement, old) == old) ++result.patched;
            else { ++result.failed; result.lastError = ERROR_BUSY; }
            ULONG ignored = 0;
            if (!VirtualProtectFromApp(const_cast<void**>(slot), sizeof(void*), protection, &ignored)) {
                ++result.failed; result.lastError = GetLastError();
            }
        }
    }
    return result;
}

} // namespace mini_exit_diagnostics

#endif
