#pragma once

#include <windows.h>
#include <cstdint>

namespace venetium_w10m::diagnostics {
// Physical values describe the system. Virtual values describe the caller's
// address space. Neither is the UWP AppMemoryUsage quota.
struct SystemMemorySnapshot {
    bool ok{};
    DWORD error{};
    DWORD load{};
    uint64_t availableVirtual{}, totalVirtual{};
    uint64_t availablePhysical{}, totalPhysical{};
};

inline SystemMemorySnapshot ReadSystemMemorySnapshot() noexcept {
    SystemMemorySnapshot snapshot{};
    MEMORYSTATUSEX status{};
    status.dwLength = sizeof(status);
    if (!GlobalMemoryStatusEx(&status)) {
        snapshot.error = GetLastError();
        return snapshot;
    }
    snapshot.ok = true;
    snapshot.load = status.dwMemoryLoad;
    snapshot.availableVirtual = status.ullAvailVirtual;
    snapshot.totalVirtual = status.ullTotalVirtual;
    snapshot.availablePhysical = status.ullAvailPhys;
    snapshot.totalPhysical = status.ullTotalPhys;
    return snapshot;
}
} // namespace venetium_w10m::diagnostics
