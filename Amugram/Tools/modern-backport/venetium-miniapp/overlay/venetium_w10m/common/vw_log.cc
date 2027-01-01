// Copyright 2026 The Venetium-W10M Authors. GPL-3.0 (see LICENSE).

#include "venetium_w10m/common/vw_log.h"
#include "venetium_w10m/common/vw_fatal_marker.h"

#include <windows.h>

#include <atomic>
#include <cstdlib>
#include <cstring>
#include <string_view>
#include <string>

#include "base/logging.h"

namespace venetium_w10m {

namespace {

std::atomic<venetium_w10m_log_fn> g_logger{nullptr};
HANDLE g_fatal_file = INVALID_HANDLE_VALUE;
volatile LONG g_fatal_written = 0;
// First-chance exceptions can be handled by V8. Record distinct engine
// locations only, and never change exception dispatch.
uintptr_t g_engine_base = 0;
size_t g_engine_size = 0;
HANDLE firstChanceFile = INVALID_HANDLE_VALUE;
std::atomic<uint32_t> firstChanceOffsets[16]{};
volatile LONG firstChanceCount = 0;
std::atomic<uint32_t> externalExceptionOffsets[16]{};
constexpr const wchar_t* kObservedModules[] = {
    L"ntdll.dll", L"kernelbase.dll", L"kernel32.dll", L"combase.dll",
    L"ucrtbase.dll", L"vcruntime140_app.dll", L"Windows.UI.Xaml.dll"};
HMODULE observedModules[sizeof(kObservedModules) / sizeof(kObservedModules[0])]{};

void WriteHex(char* output, uint32_t value, unsigned digits) noexcept {
  constexpr char hex[] = "0123456789ABCDEF";
  for (unsigned n = 0; n < digits; ++n)
    output[n] = hex[(value >> ((digits - 1 - n) * 4)) & 15];
}

// A normal CRT exit or DLL unload can run this callback. OS termination and
// fail-fast need not. The marker alone does not distinguish exit from unload.
void MarkCrtTeardown() noexcept {
    if (firstChanceFile == INVALID_HANDLE_VALUE) return;
    constexpr char line[] = "crt_teardown\r\n";
    DWORD written = 0;
    WriteFile(firstChanceFile, line, sizeof(line) - 1, &written, nullptr);
    FlushFileBuffers(firstChanceFile);
}
LONG CALLBACK TraceMiniFirstChance(EXCEPTION_POINTERS* info) noexcept {
    if (!info || !info->ExceptionRecord || firstChanceFile == INVALID_HANDLE_VALUE)
        return EXCEPTION_CONTINUE_SEARCH;
    const auto code = info->ExceptionRecord->ExceptionCode;
    constexpr uint32_t codes[] = {0x80000003u, 0xC0000005u, 0xC000001Du, 0xC0000094u,
        0xC00000FDu, 0xC0000017u, 0xC0000374u, 0xC0000409u};
    unsigned kind = 0;
    while (kind < sizeof(codes) / sizeof(codes[0]) && codes[kind] != code) ++kind;
    if (kind == sizeof(codes) / sizeof(codes[0])) return EXCEPTION_CONTINUE_SEARCH;
    const auto base = g_engine_base;
    const auto size = g_engine_size;
    const auto address = reinterpret_cast<uintptr_t>(info->ExceptionRecord->ExceptionAddress);
    if (!base) return EXCEPTION_CONTINUE_SEARCH;
    if (address < base || address - base >= size) {
        // Distinguish faults in JIT/private code from image-backed code.
        // Store only a module index and relative offset, never an address.
        MEMORY_BASIC_INFORMATION memory{};
        const bool queried = ::VirtualQuery(
            reinterpret_cast<const void*>(address), &memory, sizeof(memory)) != 0;
        unsigned category = !queried ? 0 : memory.Type == MEM_IMAGE ? 1 :
            memory.Type == MEM_PRIVATE ? 2 : memory.Type == MEM_MAPPED ? 3 : 0;
        unsigned module = 0;
        uint32_t offset = 0;
        if (queried && memory.Type == MEM_IMAGE) {
          for (unsigned i = 0; i < sizeof(observedModules) / sizeof(observedModules[0]); ++i) {
            if (observedModules[i] && memory.AllocationBase == observedModules[i]) {
              module = i + 1;
              offset = static_cast<uint32_t>(address - reinterpret_cast<uintptr_t>(memory.AllocationBase));
              break;
            }
          }
        }
        const unsigned access = info->ExceptionRecord->NumberParameters
            ? static_cast<unsigned>(info->ExceptionRecord->ExceptionInformation[0] & 15) : 0;
        const uint32_t key = (code * 16777619u ^ offset * 31u ^
            (category << 12) ^ (module << 6) ^ access) | 1u;
        for (auto& slot : externalExceptionOffsets) {
          auto previous = slot.load();
          if (previous == key) break;
          if (!previous && slot.compare_exchange_strong(previous, key)) {
            char line[] = "first_chance code=00000000 external=1 kind=0 module=00 rva=00000000 access=0\r\n";
            auto field = [&](const char* name) { return std::strstr(line, name) + std::strlen(name); };
            WriteHex(field("code="), code, 8);
            WriteHex(field("kind="), category, 1);
            WriteHex(field("module="), module, 2);
            WriteHex(field("rva="), offset, 8);
            WriteHex(field("access="), access, 1);
            DWORD written = 0;
            WriteFile(firstChanceFile, line, sizeof(line) - 1, &written, nullptr);
            FlushFileBuffers(firstChanceFile);
            break;
          }
        }
        return EXCEPTION_CONTINUE_SEARCH;
    }
    const auto offset = static_cast<uint32_t>(address - base);
    for (auto& slot : firstChanceOffsets) {
        auto current = slot.load();
        if (current == offset + 1) return EXCEPTION_CONTINUE_SEARCH;
        if (current == 0 && slot.compare_exchange_strong(current, offset + 1)) {
            if (InterlockedIncrement(&firstChanceCount) > 16) return EXCEPTION_CONTINUE_SEARCH;
            char line[] = "first_chance code=00000000 engine_rva=00000000\r\n";
            constexpr char hex[] = "0123456789ABCDEF";
            for (unsigned n = 0; n < 8; ++n) {
                line[18 + n] = hex[(code >> (28 - n * 4)) & 15];
                line[38 + n] = hex[(offset >> (28 - n * 4)) & 15];
            }
            DWORD written = 0;
            WriteFile(firstChanceFile, line, sizeof(line) - 1, &written, nullptr);
            FlushFileBuffers(firstChanceFile);
            break;
        }
    }
    return EXCEPTION_CONTINUE_SEARCH;
}


_invalid_parameter_handler g_previous_invalid_parameter = nullptr;

void MarkInvalidParameter(const wchar_t* expression, const wchar_t* function,
                          const wchar_t* file, unsigned line, uintptr_t reserved) {
  WriteFatalMarker(4, nullptr, line);
  if (g_previous_invalid_parameter)
    g_previous_invalid_parameter(expression, function, file, line, reserved);
}

const char* SeverityName(int severity) {
  switch (severity) {
    case logging::LOGGING_INFO:
      return "INFO";
    case logging::LOGGING_WARNING:
      return "WARNING";
    case logging::LOGGING_ERROR:
      return "ERROR";
    case logging::LOGGING_FATAL:
      return "FATAL";
    default:
      return "VERBOSE";
  }
}

// Chromium can compile paths with either Windows or POSIX separators.
bool IsBlinkV8Initializer(const char* file) {
  constexpr std::string_view suffix =
      "third_party/blink/renderer/bindings/core/v8/v8_initializer.cc";
  std::string_view path(file);
  if (path.size() < suffix.size()) return false;
  path.remove_prefix(path.size() - suffix.size());
  for (size_t i = 0; i < suffix.size(); ++i) {
    if (path[i] != suffix[i] && !(suffix[i] == '/' && path[i] == '\\'))
      return false;
  }
  return true;
}

bool OnChromiumLog(int severity,
                   const char* file,
                   int line,
                   size_t message_start,
                   const std::string& str) {
  // Browser diagnostics may include a Mini App launch URL or page data.
  // Forward only the location and severity, and suppress Chromium's file log.
  // Blink reports V8 OOM with LOG(ERROR) immediately before OOM_CRASH.
  // Match its source and fixed message prefix without retaining message data.
  if (severity == logging::LOGGING_ERROR && file &&
      IsBlinkV8Initializer(file) &&
      (str.find("V8 javascript OOM (") != std::string::npos ||
       str.find("V8 process OOM (") != std::string::npos)) {
    WriteFatalMarker(3, file, line > 0 ? static_cast<unsigned>(line) : 0);
    return true;
  }
  if (severity == logging::LOGGING_FATAL) {
    WriteFatalMarker(2, file, line > 0 ? static_cast<unsigned>(line) : 0);
    return true;
  }
  if (severity >= logging::LOGGING_WARNING) {
    const char* base = file;
    for (const char* p = file; p && *p; ++p) {
      if (*p == '/' || *p == '\\') base = p + 1;
    }
    Note(absl::StrFormat("chromium %s %s:%d", SeverityName(severity),
                         base ? base : "?", line));
  }
  return true;
}
}  // namespace

// No heap allocation, formatting library, or shell callback on fatal paths.
void InstallInvalidParameterMarker() {
#if defined(AMUGRAM_ENGINE_RELEASE)
  return;
#else
  // Leave the CRT default alone. Preserve Chromium's existing handler and
  // its termination behavior when one has already been registered.
  auto previous = _get_invalid_parameter_handler();
  if (!previous || previous == &MarkInvalidParameter) return;
  g_previous_invalid_parameter = previous;
  _set_invalid_parameter_handler(&MarkInvalidParameter);
#endif
}

void OpenFatalMarker(const wchar_t* path) {
#if defined(AMUGRAM_ENGINE_RELEASE)
  return;
#else
  if (!path || g_fatal_file != INVALID_HANDLE_VALUE) return;
  CREATEFILE2_EXTENDED_PARAMETERS options = {};
  options.dwSize = sizeof(options);
  options.dwFileAttributes = FILE_ATTRIBUTE_NORMAL;
  g_fatal_file = ::CreateFile2(path, GENERIC_WRITE, FILE_SHARE_READ,
                               CREATE_ALWAYS, &options);
  // Keep the optional first-chance observer in the native engine, where
  // the desktop SDK declares the Windows exception registration API.
  const auto module = ::GetModuleHandleW(L"venetium_engine.dll");
  if (!module) return;
  const auto base = reinterpret_cast<const unsigned char*>(module);
  const auto dos = reinterpret_cast<const IMAGE_DOS_HEADER*>(base);
  if (dos->e_magic != IMAGE_DOS_SIGNATURE) return;
  const auto nt = reinterpret_cast<const IMAGE_NT_HEADERS*>(base + dos->e_lfanew);
  if (nt->Signature != IMAGE_NT_SIGNATURE) return;
  for (unsigned i = 0; i < sizeof(observedModules) / sizeof(observedModules[0]); ++i)
    observedModules[i] = ::GetModuleHandleW(kObservedModules[i]);
  g_engine_base = reinterpret_cast<uintptr_t>(module);
  g_engine_size = nt->OptionalHeader.SizeOfImage;
  std::wstring name(path);
  const auto separator = name.find_last_of(L"\\/");
  name.erase(separator == std::wstring::npos ? 0 : separator + 1);
  name += L"MiniAppFirstChance.txt";
  firstChanceFile = ::CreateFile2(name.c_str(), GENERIC_WRITE, FILE_SHARE_READ,
                                  CREATE_ALWAYS, &options);
  if (firstChanceFile != INVALID_HANDLE_VALUE) {
    std::atexit(&MarkCrtTeardown);
    ::AddVectoredExceptionHandler(0, &TraceMiniFirstChance);
  }
#endif
}

void WriteFatalMarker(unsigned reason, const char* file, unsigned line) {
#if defined(AMUGRAM_ENGINE_RELEASE)
  return;
#else
  if (g_fatal_file == INVALID_HANDLE_VALUE ||
      ::InterlockedCompareExchange(&g_fatal_written, 1, 0) != 0) return;
  const char* basename = file;
  for (const char* p = file; p && *p; ++p)
    if (*p == '/' || *p == '\\') basename = p + 1;
  unsigned hash = 0;
  if (basename && *basename) {
    hash = 2166136261u;
    for (const char* p = basename; *p; ++p)
      hash = (hash ^ static_cast<unsigned char>(*p)) * 16777619u;
  }
  char record[40];
  char* out = record;
  auto number = [&out](unsigned value) {
    char digits[10];
    unsigned count = 0;
    do { digits[count++] = static_cast<char>('0' + value % 10); value /= 10; } while (value);
    while (count) *out++ = digits[--count];
  };
  number(reason); *out++ = ' ';
  number(hash); *out++ = ' ';
  number(line); *out++ = '\r'; *out++ = '\n';
  DWORD written = 0;
  if (::WriteFile(g_fatal_file, record, static_cast<DWORD>(out - record),
                  &written, nullptr)) {
    ::SetEndOfFile(g_fatal_file);
    ::FlushFileBuffers(g_fatal_file);
  }
#endif
}
void SetShellLogger(venetium_w10m_log_fn fn) {
#if !defined(AMUGRAM_ENGINE_RELEASE)
  g_logger.store(fn);
#endif
}

void Note(std::string_view line) {
#if !defined(AMUGRAM_ENGINE_RELEASE)
  venetium_w10m_log_fn fn = g_logger.load();
  if (!fn) {
    return;
  }
  std::string copy(line);
  fn(copy.c_str());
#endif
}

void ForwardChromiumLogs() {
#if !defined(AMUGRAM_ENGINE_RELEASE)
  logging::SetLogMessageHandler(&OnChromiumLog);
#endif
}

extern "C" __declspec(dllexport) void VenetiumNoteDebuggerExit() {
  WriteFatalMarker(5, nullptr, 1);
}

extern "C" __declspec(dllexport) void VenetiumNoteInvalidParameter() {
  WriteFatalMarker(6, nullptr, 0);
}

}  // namespace venetium_w10m
