// Copyright 2018 The Chromium Authors
// Use of this source code is governed by a BSD-style license that can be
// found in the LICENSE file.

#ifndef CC_TILES_IMAGE_DECODE_CACHE_UTILS_CC_
#define CC_TILES_IMAGE_DECODE_CACHE_UTILS_CC_

#include "cc/tiles/image_decode_cache_utils.h"

#include "base/byte_size.h"
#include "build/build_config.h"

#if !BUILDFLAG(IS_ANDROID)
#include "base/system/sys_info.h"
#endif

namespace cc {

// static
size_t ImageDecodeCacheUtils::GetWorkingSetBytesForImageDecode(
    bool for_renderer) {
  // Small Windows phones share a tight application quota with the host UI.
  // Limit retained decoded images while still allowing larger live images.
#if BUILDFLAG(IS_WIN)
  const auto physical = base::SysInfo::AmountOfTotalPhysicalMemory();
  if (physical.InBytes() > 0 && physical <= base::GiBU(1) + base::MiBU(512))
    return base::MiBU(8).InBytes();
#endif
  base::ByteSize decoded_image_working_set_budget = base::MiBU(128);
#if !BUILDFLAG(IS_ANDROID)
  if (for_renderer) {
    const bool using_low_memory_policy = base::SysInfo::IsLowEndDevice();
    // If there's over 4GB of RAM, increase the working set size to 256MB for
    // both gpu and software.
    constexpr base::ByteSize kImageDecodeMemoryThreshold = base::GiBU(4);
    if (using_low_memory_policy) {
      // Venetium 0058: desktop "low end" reaches up to 2 GiB, where the
      // Android-Go value of 32 MiB re-decodes images on ordinary pages; use
      // 64 MiB above 1 GiB of RAM.
      decoded_image_working_set_budget =
          base::SysInfo::AmountOfTotalPhysicalMemory() > base::GiBU(1)
              ? base::MiBU(64)
              : base::MiBU(32);
    } else if (base::SysInfo::AmountOfTotalPhysicalMemory() >=
               kImageDecodeMemoryThreshold) {
      decoded_image_working_set_budget = base::MiBU(256);
    }
  }
#endif  // !BUILDFLAG(IS_ANDROID)
  return decoded_image_working_set_budget.InBytes();
}

}  // namespace cc

#endif  // CC_TILES_IMAGE_DECODE_CACHE_UTILS_CC_
