// Copyright 2022 The Chromium Authors
// Use of this source code is governed by a BSD-style license that can be
// found in the LICENSE file.

#include "base/memory/platform_shared_memory_mapper.h"
#include "base/memory/platform_shared_memory_mapper_stats.h"

#include <aclapi.h>
#include <intrin.h>
#include <cstdint>

#include "base/compiler_specific.h"
#include "base/logging.h"
#include "partition_alloc/page_allocator.h"

namespace base {

namespace {
#if defined(VENETIUM_W10M)
constexpr size_t kMinTrackedView = 64 * 1024;
constexpr size_t kMaxTrackedViews = 1024;
struct TrackedView {
  void* address = nullptr;
  size_t bytes = 0;
  uint32_t callsite_rva = 0;
};
SRWLOCK g_view_lock = SRWLOCK_INIT;
TrackedView g_views[kMaxTrackedViews]{};
uint32_t g_dropped_views = 0;

uint32_t EngineCallsiteRva(void* pc) {
  static const uintptr_t engine =
      reinterpret_cast<uintptr_t>(::GetModuleHandleW(L"venetium_engine.dll"));
  const uintptr_t address = reinterpret_cast<uintptr_t>(pc);
  return engine && address >= engine && address - engine < 128 * 1024 * 1024
             ? static_cast<uint32_t>(address - engine)
             : 0;
}
#endif
// Returns the length of the memory section starting at the supplied address.
size_t GetMemorySectionSize(void* address) {
  MEMORY_BASIC_INFORMATION memory_info;
  if (!::VirtualQuery(address, &memory_info, sizeof(memory_info))) {
    return 0;
  }
  return memory_info.RegionSize -
         static_cast<size_t>(static_cast<char*>(address) -
                             static_cast<char*>(memory_info.AllocationBase));
}
}  // namespace

std::optional<span<uint8_t>> PlatformSharedMemoryMapper::Map(
    subtle::PlatformSharedMemoryHandle handle,
    bool write_allowed,
    uint64_t offset,
    size_t size) {
  // Try to map the shared memory. On the first failure, release any reserved
  // address space for a single retry.
  void* address;
  for (int i = 0; i < 2; ++i) {
    address = MapViewOfFile(
        handle, FILE_MAP_READ | (write_allowed ? FILE_MAP_WRITE : 0),
        static_cast<DWORD>(offset >> 32), static_cast<DWORD>(offset), size);
    if (address) {
      break;
    }
    partition_alloc::ReleaseReservation();
  }
  if (!address) {
    DPLOG(ERROR) << "Failed executing MapViewOfFile";
    return std::nullopt;
  }

  const size_t mapped_bytes = GetMemorySectionSize(address);
#if defined(VENETIUM_W10M)
  if (mapped_bytes >= kMinTrackedView) {
    // MapAt is common to every region. Attribute the view to its caller.
    // The Windows stack capture is bounded and used only for large views.
    void* frames[8]{};
    const auto frame_count = ::CaptureStackBackTrace(0, 8, frames, nullptr);
    uint32_t caller = 0;
    for (int index = frame_count > 5 ? 5 : static_cast<int>(frame_count) - 1;
         index >= 3; --index) {
      caller = EngineCallsiteRva(frames[index]);
      if (caller) break;
    }
    if (!caller) caller = EngineCallsiteRva(_ReturnAddress());
    AcquireSRWLockExclusive(&g_view_lock);
    bool recorded = false;
    for (auto& view : g_views) {
      if (view.address) continue;
      view = {address, mapped_bytes, caller};
      recorded = true;
      break;
    }
    if (!recorded) ++g_dropped_views;
    ReleaseSRWLockExclusive(&g_view_lock);
  }
#endif

  return UNSAFE_TODO(
      span(static_cast<uint8_t*>(address), mapped_bytes));
}

void PlatformSharedMemoryMapper::Unmap(span<uint8_t> mapping) {
  if (!UnmapViewOfFile(mapping.data())) {
    DPLOG(ERROR) << "UnmapViewOfFile";
    return;
  }
#if defined(VENETIUM_W10M)
  AcquireSRWLockExclusive(&g_view_lock);
  for (auto& view : g_views) {
    if (view.address != mapping.data()) continue;
    view = {};
    break;
  }
  ReleaseSRWLockExclusive(&g_view_lock);
#endif
}

LargeSharedMappingSummary GetLargeSharedMappingSummary() {
  LargeSharedMappingSummary result{};
#if defined(VENETIUM_W10M)
  struct Group {
    uint32_t rva = 0;
    uint64_t bytes = 0;
    uint32_t count = 0;
  };
  Group groups[128]{};
  size_t group_count = 0;
  AcquireSRWLockShared(&g_view_lock);
  result.dropped = g_dropped_views;
  for (const auto& view : g_views) {
    if (!view.address) continue;
    result.bytes += view.bytes;
    ++result.count;
    size_t index = 0;
    while (index < group_count && groups[index].rva != view.callsite_rva)
      ++index;
    if (index == group_count) {
      if (group_count == 128) {
        ++result.dropped;
        continue;
      }
      groups[group_count++].rva = view.callsite_rva;
    }
    groups[index].bytes += view.bytes;
    ++groups[index].count;
  }
  ReleaseSRWLockShared(&g_view_lock);
  for (size_t index = 0; index < group_count; ++index) {
    const auto& group = groups[index];
    for (size_t slot = 0; slot < 8; ++slot) {
      if (group.bytes <= result.largest[slot].bytes) continue;
      for (size_t move = 7; move > slot; --move)
        result.largest[move] = result.largest[move - 1];
      result.largest[slot] = {group.bytes, group.count, group.rva};
      break;
    }
  }
#endif
  return result;
}

}  // namespace base
