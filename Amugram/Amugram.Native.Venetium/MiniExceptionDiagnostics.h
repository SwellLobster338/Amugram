#pragma once

// First-chance diagnostics. The exception path must not allocate, take locks,
// or call the module loader. Module bounds are refreshed during normal work.
#include <atomic>
#include <windows.h>
#include <stdint.h>
#include <string>

#if defined(_DEBUG) || defined(AMUGRAM_NATIVE_DIAGNOSTICS)
namespace mini_exception_diagnostics {
struct Module {
    const wchar_t* file;
    const char* label;
    std::atomic<uintptr_t> base{0};
    std::atomic<uintptr_t> size{0};
};
static Module modules[] = {
    {L"venetium_engine.dll", "venetium_engine.dll"},
    {L"Amugram.exe", "Amugram.exe"},
    {L"ntdll.dll", "ntdll.dll"}, {L"kernelbase.dll", "kernelbase.dll"},
    {L"kernel32.dll", "kernel32.dll"}, {L"combase.dll", "combase.dll"},
    {L"d3d11.dll", "d3d11.dll"}, {L"dxgi.dll", "dxgi.dll"},
    {L"libEGL.dll", "libEGL.dll"}, {L"libGLESv2.dll", "libGLESv2.dll"},
    {L"mfplat.dll", "mfplat.dll"}, {L"ucrtbase.dll", "ucrtbase.dll"},
    {L"vcruntime140_app.dll", "vcruntime140_app.dll"},
    {L"windows.ui.xaml.dll", "windows.ui.xaml.dll"},
    {L"dwrite.dll", "dwrite.dll"}, {L"d2d1.dll", "d2d1.dll"},
    {L"winhttp.dll", "winhttp.dll"}
};
static std::atomic<uintptr_t> hostBase{0}, hostSize{0};
static HANDLE file = INVALID_HANDLE_VALUE;
static PVOID handler = nullptr;
static volatile LONG writing = 0;
static unsigned recordCount = 0, cppCount = 0;
static uintptr_t seen[16]{};
static char buffer[4096];

static void SetBounds(HMODULE module, std::atomic<uintptr_t>& base,
                      std::atomic<uintptr_t>& size) noexcept {
    if (!module) return;
    const auto p = reinterpret_cast<const unsigned char*>(module);
    const auto dos = reinterpret_cast<const IMAGE_DOS_HEADER*>(p);
    if (dos->e_magic != IMAGE_DOS_SIGNATURE) return;
    const auto nt = reinterpret_cast<const IMAGE_NT_HEADERS*>(p + dos->e_lfanew);
    if (nt->Signature != IMAGE_NT_SIGNATURE) return;
    size.store(nt->OptionalHeader.SizeOfImage, std::memory_order_relaxed);
    base.store(reinterpret_cast<uintptr_t>(module), std::memory_order_release);
}
static HMODULE ImageForAddress(const void* address) noexcept {
    MEMORY_BASIC_INFORMATION memory{};
    if (!VirtualQuery(address, &memory, sizeof(memory)) || memory.Type != MEM_IMAGE) return nullptr;
    return static_cast<HMODULE>(memory.AllocationBase);
}
static void RefreshMiniExceptionModules(HMODULE engine = nullptr) noexcept {
    SetBounds(ImageForAddress(reinterpret_cast<const void*>(&RefreshMiniExceptionModules)), hostBase, hostSize);
    if (engine) SetBounds(engine, modules[0].base, modules[0].size);
}
static PVOID RegisterMiniVectoredHandler(PVECTORED_EXCEPTION_HANDLER callback) noexcept {
    // Desktop-only declarations are hidden in the UWP SDK partition.
    const auto systemImage = ImageForAddress(reinterpret_cast<const void*>(&CreateFile2));
    if (!systemImage) return nullptr;
    using Register = PVOID (WINAPI*)(ULONG, PVECTORED_EXCEPTION_HANDLER);
    const auto add = reinterpret_cast<Register>(GetProcAddress(systemImage, "AddVectoredExceptionHandler"));
    return add ? add(1, callback) : nullptr;
} 
static bool ReadStackWord(uintptr_t address, uint32_t* value) noexcept {
    MEMORY_BASIC_INFORMATION memory{};
    if (!address || !VirtualQuery(reinterpret_cast<const void*>(address), &memory, sizeof(memory)) ||
        memory.State != MEM_COMMIT || (memory.Protect & (PAGE_GUARD | PAGE_NOACCESS))) return false;
    const auto start = reinterpret_cast<uintptr_t>(memory.BaseAddress);
    if (address < start || address - start > memory.RegionSize ||
        memory.RegionSize - (address - start) < sizeof(uint32_t)) return false;
    __try { *value = *reinterpret_cast<const volatile uint32_t*>(address); }
    __except (EXCEPTION_EXECUTE_HANDLER) { return false; }
    return true;
}
static unsigned CaptureHandlerFrames(void** frames, unsigned count) noexcept {
    __try { return CaptureStackBackTrace(0, count, frames, nullptr); }
    __except (EXCEPTION_EXECUTE_HANDLER) { return 0; }
}
static bool ReadImageName(HMODULE image, char* name, unsigned capacity) noexcept {
    __try {
        const auto base = reinterpret_cast<const unsigned char*>(image);
        const auto dos = reinterpret_cast<const IMAGE_DOS_HEADER*>(base);
        if (dos->e_magic != IMAGE_DOS_SIGNATURE || dos->e_lfanew < 0 || dos->e_lfanew > 0x100000) return false;
        const auto nt = reinterpret_cast<const IMAGE_NT_HEADERS*>(base + dos->e_lfanew);
        if (nt->Signature != IMAGE_NT_SIGNATURE) return false;
        const auto size = nt->OptionalHeader.SizeOfImage;
        const auto rva = nt->OptionalHeader.DataDirectory[IMAGE_DIRECTORY_ENTRY_EXPORT].VirtualAddress;
        if (!rva || rva >= size || size - rva < sizeof(IMAGE_EXPORT_DIRECTORY)) return false;
        const auto exports = reinterpret_cast<const IMAGE_EXPORT_DIRECTORY*>(base + rva);
        if (!exports->Name || exports->Name >= size) return false;
        unsigned i = 0;
        for (; i + 1 < capacity && i < size - exports->Name; ++i) {
            const char c = static_cast<char>(base[exports->Name + i]);
            if (!c) { name[i] = 0; return i != 0; }
            if (c < 32 || c > 126) return false;
            name[i] = c;
        }
    } __except (EXCEPTION_EXECUTE_HANDLER) { }
    return false;
}
struct Writer {
    unsigned n;
    void Text(const char* s) noexcept {
        while (*s && n < sizeof(buffer) - 1) buffer[n++] = *s++;
    }
    void Hex(uintptr_t v) noexcept {
        constexpr char digits[] = "0123456789ABCDEF";
        for (int i = sizeof(v) * 2 - 1; i >= 0; --i)
            if (n < sizeof(buffer) - 1) buffer[n++] = digits[(v >> (i * 4)) & 15];
    }
    void Address(uintptr_t value) noexcept {
        const auto address = value & ~uintptr_t(1); // ARM Thumb address bit
        Text("0x"); Hex(value);
        const auto host = hostBase.load(std::memory_order_acquire);
        if (host && address >= host && address - host < hostSize.load()) {
            Text(" host+0x"); Hex(address - host); return;
        }
        for (auto& m : modules) {
            const auto base = m.base.load(std::memory_order_acquire);
            if (base && address >= base && address - base < m.size.load()) {
                Text(" "); Text(m.label); Text("+0x"); Hex(address - base); return;
            }
        }
        const auto image = ImageForAddress(reinterpret_cast<const void*>(address));
        if (image) {
            const auto base = reinterpret_cast<uintptr_t>(image);
            char name[64]{};
            Text(" ");
            if (ReadImageName(image, name, sizeof(name))) Text(name);
            else { Text("image@0x"); Hex(base); }
            Text("+0x"); Hex(address - base);
        }
    }
    void Flush() noexcept {
        DWORD written = 0;
        WriteFile(file, buffer, n, &written, nullptr);
        FlushFileBuffers(file);
    }
};
static LONG CALLBACK TraceMiniNativeException(EXCEPTION_POINTERS* info) noexcept {
    if (!info || !info->ExceptionRecord || !info->ContextRecord || file == INVALID_HANDLE_VALUE)
        return EXCEPTION_CONTINUE_SEARCH;
    const DWORD code = info->ExceptionRecord->ExceptionCode;
    switch (code) {
    case 0xC0000005u: case 0x80000003u: case 0xC000001Du:
    case 0xC00000FDu: case 0xC0000409u: case 0xE06D7363u:
        break;
    default:
        return EXCEPTION_CONTINUE_SEARCH;
    }
    if (InterlockedCompareExchange(&writing, 1, 0) != 0) return EXCEPTION_CONTINUE_SEARCH;
    const auto context = info->ContextRecord;
    uintptr_t pc = reinterpret_cast<uintptr_t>(info->ExceptionRecord->ExceptionAddress);
    uintptr_t lr = 0, sp = 0;
#if defined(_M_ARM) || defined(_M_ARM64)
    pc = context->Pc; lr = context->Lr; sp = context->Sp;
#elif defined(_M_IX86)
    pc = context->Eip; sp = context->Esp;
#elif defined(_M_X64)
    pc = context->Rip; sp = context->Rsp;
#endif
    const uintptr_t key = pc ^ (static_cast<uintptr_t>(code) * 16777619u);
    bool duplicate = false;
    for (unsigned i = 0; i < recordCount; ++i) if (seen[i] == key) duplicate = true;
    if (!duplicate && recordCount < 16 && (code != 0xE06D7363u || cppCount < 2)) {
        seen[recordCount++] = key;
        if (code == 0xE06D7363u) ++cppCount;
        Writer w{};
        w.Text("first_chance code=0x"); w.Hex(code);
        w.Text(" pc="); w.Address(pc); w.Text(" lr="); w.Address(lr);
        w.Text(" sp=0x"); w.Hex(sp); w.Text("\r\n");
        for (unsigned i = 0; i < 24; ++i) {
            uint32_t word = 0;
            if (sp > UINTPTR_MAX - i * sizeof(word) || !ReadStackWord(sp + i * sizeof(word), &word)) break;
            w.Text("stack["); w.Hex(i); w.Text("]="); w.Address(word); w.Text("\r\n");
        }
        // This is the handler stack, which may include the exception dispatcher.
        // The fault PC and raw interrupted stack above remain the primary evidence.
        if (code != 0xC00000FDu) {
            void* frames[32]{};
            const unsigned count = CaptureHandlerFrames(frames, 32);
            for (unsigned i = 0; i < count; ++i) {
                w.Text("handler_frame["); w.Hex(i); w.Text("]=");
                w.Address(reinterpret_cast<uintptr_t>(frames[i])); w.Text("\r\n");
            }
        }
        w.Flush();
    }
    InterlockedExchange(&writing, 0);
    return EXCEPTION_CONTINUE_SEARCH;
}
static void InstallMiniExceptionDiagnostics(const std::wstring& folder) noexcept {
    if (file != INVALID_HANDLE_VALUE) return;
    try {
        CREATEFILE2_EXTENDED_PARAMETERS options{};
        options.dwSize = sizeof(options);
        options.dwFileAttributes = FILE_ATTRIBUTE_NORMAL;
        options.dwFileFlags = FILE_FLAG_WRITE_THROUGH;
        file = CreateFile2((folder + L"\\MiniAppNativeException.txt").c_str(), GENERIC_WRITE,
            FILE_SHARE_READ | FILE_SHARE_WRITE, CREATE_ALWAYS, &options);
        if (file == INVALID_HANDLE_VALUE) return;
        RefreshMiniExceptionModules();
        handler = RegisterMiniVectoredHandler(&TraceMiniNativeException);
        const char* marker = handler ? "veh_installed\r\n" : "veh_registration_failed\r\n";
        DWORD written = 0;
        unsigned length = 0; while (marker[length]) ++length;
        WriteFile(file, marker, length, &written, nullptr);
        FlushFileBuffers(file);
    } catch (...) { }
}
} // namespace mini_exception_diagnostics

#endif
