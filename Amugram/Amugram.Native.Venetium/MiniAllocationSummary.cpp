#include "MiniAllocationSummary.h"
#include <windows.h>
#include <cstddef>
#include <limits>

namespace venetium_w10m::diagnostics {
namespace {
unsigned PageFlags(DWORD protection) noexcept {
    unsigned flags = (protection & PAGE_GUARD) ? Guard : 0;
    switch (protection & 0xff) {
    case PAGE_READWRITE: case PAGE_WRITECOPY: flags |= Writable; break;
    case PAGE_EXECUTE_READWRITE: case PAGE_EXECUTE_WRITECOPY:
        flags |= Writable | Executable; break;
    case PAGE_EXECUTE: case PAGE_EXECUTE_READ: flags |= Executable; break;
    case PAGE_NOACCESS: flags |= NoAccess; break;
    case PAGE_READONLY: flags |= ReadOnly; break;
    default: break;
    }
    return flags;
}
void FinishGroup(AllocationSummary& result, const AllocationGroup& group) noexcept {
    if (!group.committed) return;
    ++result.privateGroups;
    const unsigned bucket = group.committed < 65536 ? 0 :
        group.committed < 1048576 ? 1 : group.committed < 8388608 ? 2 : 3;
    result.committedBySize[bucket] += group.committed;
    for (size_t i = 0; i < 4; ++i) {
        if (group.committed <= result.largest[i].committed) continue;
        for (size_t j = 3; j > i; --j) result.largest[j] = result.largest[j-1];
        result.largest[i] = group;
        break;
    }
}
int TypeIndex(DWORD type) noexcept {
    switch (type) {
    case MEM_PRIVATE: return 0;
    case MEM_MAPPED: return 1;
    case MEM_IMAGE: return 2;
    default: return -1;
    }
}
unsigned ProtectionIndex(DWORD protection) noexcept {
    switch (protection & 0xff) {
    case PAGE_NOACCESS: return 0;
    case PAGE_READONLY: return 1;
    case PAGE_READWRITE: case PAGE_WRITECOPY: return 2;
    case PAGE_EXECUTE: case PAGE_EXECUTE_READ: return 3;
    case PAGE_EXECUTE_READWRITE: case PAGE_EXECUTE_WRITECOPY: return 4;
    default: return 5;
    }
}
void InsertLargest(TypedAllocationGroup (&largest)[4], const TypedAllocationGroup& group) noexcept {
    for (size_t i = 0; i < 4; ++i) {
        if (group.committed <= largest[i].committed) continue;
        for (size_t j = 3; j > i; --j)
            largest[j] = largest[j-1];
        largest[i] = group;
        break;
    }
}
void FinishTypedGroup(AllocationSummary& result, const TypedAllocationGroup& group) noexcept {
    if (!group.committed) return;
    InsertLargest(result.largestAllocations, group);
    if (group.type == 1) InsertLargest(result.largestMapped, group);
}
}
AllocationSummary CollectAllocationSummary(const std::atomic_bool& enabled) noexcept {
    AllocationSummary result{};
    SYSTEM_INFO system{};
    GetSystemInfo(&system);
    // The highest application address is inclusive. VirtualQuery may reject
    // addresses above it even when the process uses less than 2 GiB.
    const uintptr_t highest = reinterpret_cast<uintptr_t>(system.lpMaximumApplicationAddress);
    const uintptr_t maxAddress = highest == (std::numeric_limits<uintptr_t>::max)() ?
        highest : highest + 1;
    uintptr_t at = reinterpret_cast<uintptr_t>(system.lpMinimumApplicationAddress);
    const uintptr_t heapAnchor = reinterpret_cast<uintptr_t>(GetProcessHeap());
    const void* allocationBase = nullptr; // Used for grouping only, never returned.
    AllocationGroup group{};
    const void* typedBase = nullptr;
    TypedAllocationGroup typedGroup{};
    constexpr size_t kMaxQueries = 32768;
    while (true) {
        if (at >= maxAddress) {
            result.stop = ScanStop::AddressLimit;
            result.complete = true;
            break;
        }
        if (!enabled.load()) { result.stop = ScanStop::Cancelled; break; }
        if (result.queryCount >= kMaxQueries) { result.stop = ScanStop::QueryLimit; break; }
        MEMORY_BASIC_INFORMATION region{};
        ++result.queryCount;
        if (!VirtualQuery(reinterpret_cast<const void*>(at), &region, sizeof(region))) {
            result.queryError = GetLastError();
            result.stop = ScanStop::QueryFailed;
            break;
        }
        const bool privateRegion = region.State != MEM_FREE && region.Type == MEM_PRIVATE &&
                                   region.AllocationBase != nullptr;
        const int typeIndex = TypeIndex(region.Type);
        const bool typedRegion = region.State != MEM_FREE && typeIndex >= 0 &&
                                 region.AllocationBase != nullptr;
        if (!typedRegion || region.AllocationBase != typedBase) {
            FinishTypedGroup(result, typedGroup);
            typedGroup = {};
            typedBase = typedRegion ? region.AllocationBase : nullptr;
            if (typedRegion) typedGroup.type = static_cast<unsigned>(typeIndex);
        }
        if (typedRegion) {
            if (region.State == MEM_COMMIT) {
                result.committedByType[typeIndex] += region.RegionSize;
                result.committedByTypeProtection[typeIndex][ProtectionIndex(region.Protect)] += region.RegionSize;
                if (region.Protect & PAGE_GUARD) result.guardedByType[typeIndex] += region.RegionSize;
                typedGroup.committed += region.RegionSize;
                typedGroup.flags |= PageFlags(region.Protect);
            } else if (region.State == MEM_RESERVE) {
                result.reservedByType[typeIndex] += region.RegionSize;
                typedGroup.reserved += region.RegionSize;
            }
        }
        if (!privateRegion || region.AllocationBase != allocationBase) {
            FinishGroup(result, group);
            group = {};
            allocationBase = privateRegion ? region.AllocationBase : nullptr;
        }
        if (region.State == MEM_FREE) {
            result.freeBytes += region.RegionSize;
            if (region.RegionSize > result.largestFree) result.largestFree = region.RegionSize;
        } else if (privateRegion) {
            if (region.State == MEM_COMMIT) {
                result.privateBytes += region.RegionSize;
                group.committed += region.RegionSize;
                group.flags |= PageFlags(region.Protect);
                const uintptr_t regionStart = reinterpret_cast<uintptr_t>(region.BaseAddress);
                if (heapAnchor && heapAnchor >= regionStart && heapAnchor - regionStart < region.RegionSize)
                    group.flags |= ProcessHeapAnchor;
                if (region.RegionSize > result.largestPrivateRegion)
                    result.largestPrivateRegion = region.RegionSize;
            } else if (region.State == MEM_RESERVE) {
                group.reserved += region.RegionSize;
            }
        } else if (region.State == MEM_COMMIT) {
            if (region.Type == MEM_MAPPED) result.mappedBytes += region.RegionSize;
            else if (region.Type == MEM_IMAGE) result.imageBytes += region.RegionSize;
        }
        const uintptr_t start = reinterpret_cast<uintptr_t>(region.BaseAddress);
        if (region.RegionSize > (std::numeric_limits<uintptr_t>::max)() - start) { break; }
        const uintptr_t next = start + region.RegionSize;
        if (next <= at) break;
        at = next;
    }
    FinishGroup(result, group);
    FinishTypedGroup(result, typedGroup);

    return result;
}
}
