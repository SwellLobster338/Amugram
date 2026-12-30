// Copyright 2026 The Venetium-W10M Authors. GPL-3.0 (see LICENSE).

#ifndef BASE_MEMORY_PLATFORM_SHARED_MEMORY_MAPPER_STATS_H_
#define BASE_MEMORY_PLATFORM_SHARED_MEMORY_MAPPER_STATS_H_

#include <cstdint>

#include "base/base_export.h"

namespace base {

// Diagnostic accounting for large live shared-memory views on Windows Mobile.
// Return addresses are module-relative offsets, never process addresses.
struct BASE_EXPORT LargeSharedMappingSummary {
  struct Callsite {
    uint64_t bytes = 0;
    uint32_t count = 0;
    uint32_t rva = 0;
  };
  uint64_t bytes = 0;
  uint32_t count = 0;
  uint32_t dropped = 0;
  Callsite largest[8]{};
};

BASE_EXPORT LargeSharedMappingSummary GetLargeSharedMappingSummary();

}  // namespace base

#endif  // BASE_MEMORY_PLATFORM_SHARED_MEMORY_MAPPER_STATS_H_
