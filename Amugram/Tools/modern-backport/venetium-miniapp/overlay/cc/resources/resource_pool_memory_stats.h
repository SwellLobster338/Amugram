// Copyright 2026 The Chromium Authors
// Use of this source code is governed by a BSD-style license that can be
// found in the LICENSE file.

#ifndef CC_RESOURCES_RESOURCE_POOL_MEMORY_STATS_H_
#define CC_RESOURCES_RESOURCE_POOL_MEMORY_STATS_H_

#include <stddef.h>

#include "cc/cc_export.h"

namespace cc {

// Estimated backing bytes held by ResourcePools across compositor sequences.
// This is not a GPU driver memory measurement.
CC_EXPORT size_t GetTrackedResourcePoolBytes();

}  // namespace cc

#endif  // CC_RESOURCES_RESOURCE_POOL_MEMORY_STATS_H_
