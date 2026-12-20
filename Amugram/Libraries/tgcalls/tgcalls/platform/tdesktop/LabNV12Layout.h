#pragma once
#include <cstddef>
#include <cstdint>
// A preview buffer can contain padded rows; never assume width == pitch.
inline bool LabValidNV12Layout(uint32_t width, uint32_t height, int32_t pitch,
    size_t offset, size_t allocationLength) {
    if (!width || !height || width > 1920 || height > 1080 || (width & 1) || (height & 1)
        || pitch < static_cast<int32_t>(width) || offset > allocationLength) return false;
    const size_t rows = height + height / 2;
    return rows <= (allocationLength - offset) / static_cast<size_t>(pitch);
}

