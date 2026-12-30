#pragma once
#include <atomic>
#include <cstdint>

namespace venetium_w10m::diagnostics {
// Flags describe observed page protections, not the allocation's owner.
enum PrivatePageFlags : unsigned {
    Writable = 1, Executable = 2, Guard = 4, NoAccess = 8, ReadOnly = 16, ProcessHeapAnchor = 32
};
struct AllocationGroup {
    uint64_t committed{};
    uint64_t reserved{};
    unsigned flags{};
};
// Virtual allocation sizes are address-space observations, not the OS quota.
// Type order is private, mapped, image. Protection order is no access, read,
// write, execute, execute/write, other. No addresses are retained.
struct TypedAllocationGroup {
    uint64_t committed{}, reserved{};
    unsigned type{}, flags{};
};
enum class ScanStop : unsigned { AddressLimit, Cancelled, QueryLimit, QueryFailed, InvalidRegion };
struct AllocationSummary {
    uint64_t freeBytes{}, largestFree{}, privateBytes{}, mappedBytes{}, imageBytes{};
    uint64_t largestPrivateRegion{};
    uint64_t privateGroups{};
    // Committed bytes by total committed size of each allocation group.
    // Buckets: <64 KiB, <1 MiB, <8 MiB, >=8 MiB.
    uint64_t committedBySize[4]{};
    AllocationGroup largest[4]{};
    uint64_t committedByType[3]{};
    uint64_t committedByTypeProtection[3][6]{};
    uint64_t reservedByType[3]{};
    uint64_t guardedByType[3]{};
    TypedAllocationGroup largestAllocations[4]{};
    // Largest mapped allocations, independently of private and image groups.
    TypedAllocationGroup largestMapped[4]{};
    unsigned queryCount{};
    unsigned queryError{};
    ScanStop stop{ScanStop::InvalidRegion};
    bool complete{};
};
// Call on a worker thread. No addresses or page contents are returned.
AllocationSummary CollectAllocationSummary(const std::atomic_bool& enabled) noexcept;
}
