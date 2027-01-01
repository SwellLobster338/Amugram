#pragma once

#include <stdint.h>
#include <stddef.h>

#if defined(_M_ARM) && !defined(_M_ARM64)
#include <arm_neon.h>

namespace StoryScale3To4Neon
{
    // Exact rounded division by six for integer inputs 0..1530. The signed
    // rounded multiply-high implements (value * 5462 + 16384) >> 15.
    inline uint8x8_t DivideSixRounded(uint16x8_t value)
    {
        const int16x8_t scaled = vqrdmulhq_s16(
            vreinterpretq_s16_u16(value), vdupq_n_s16(5462));
        return vmovn_u16(vreinterpretq_u16_s16(scaled));
    }

    // Round (5*a+b)/6 exactly for all byte pairs.
    inline uint8x8_t EdgeFiveToOne(uint8x8_t a, uint8x8_t b)
    {
        uint16x8_t sum = vmull_u8(a, vdup_n_u8(5));
        sum = vaddw_u8(sum, b);
        return DivideSixRounded(sum);
    }

    inline uint8x8x3_t Horizontal(const uint8_t* src)
    {
        const uint8x8x4_t input = vld4_u8(src);
        uint8x8x3_t out;
        out.val[0] = EdgeFiveToOne(input.val[0], input.val[1]);
        out.val[1] = vrhadd_u8(input.val[1], input.val[2]);
        out.val[2] = EdgeFiveToOne(input.val[3], input.val[2]);
        return out;
    }

    inline uint8x8x3_t Vertical(uint8x8x3_t top, uint8x8x3_t bottom, int phase)
    {
        uint8x8x3_t out;
        for (int i = 0; i < 3; ++i)
        {
            if (phase == 0)
                out.val[i] = EdgeFiveToOne(top.val[i], bottom.val[i]);
            else if (phase == 1)
                out.val[i] = vrhadd_u8(top.val[i], bottom.val[i]);
            else
                out.val[i] = EdgeFiveToOne(bottom.val[i], top.val[i]);
        }
        return out;
    }

    inline uint8_t Sample(uint8_t a, uint8_t b, int weight)
    {
        return static_cast<uint8_t>(((6 - weight) * (int)a + weight * (int)b + 3) / 6);
    }

    // Center-sampled bilinear 3/4 downscale for a single I420 plane.
    // Source dimensions must be multiples of four, so every group is complete.
    // Negative source strides are supported. Destination rows are positive-stride.
    inline bool ScalePlane(const uint8_t* src, int srcStride, int srcWidth, int srcHeight,
        uint8_t* dst, int dstStride, int dstWidth, int dstHeight)
    {
        if (!src || !dst || srcWidth <= 0 || srcHeight <= 0 ||
            srcWidth > 16384 || srcHeight > 16384 ||
            (srcWidth & 3) || (srcHeight & 3) ||
            dstWidth != (srcWidth / 4) * 3 || dstHeight != (srcHeight / 4) * 3 ||
            dstStride <= 0 || dstStride < dstWidth)
            return false;

        const int64_t sourceStride = srcStride < 0 ? -(int64_t)srcStride : srcStride;
        if (sourceStride < srcWidth || sourceStride > 65536 || dstStride > 65536)
            return false;

        for (int y = 0; y < dstHeight; ++y)
        {
            const int phase = y % 3;
            const int sy = (y / 3) * 4 + phase;
            const uint8_t* row0 = src + (int64_t)sy * srcStride;
            const uint8_t* row1 = row0 + srcStride;
            uint8_t* output = dst + (size_t)y * dstStride;

            int x = 0;
            for (; x + 32 <= srcWidth; x += 32)
            {
                const uint8x8x3_t top = Horizontal(row0 + x);
                const uint8x8x3_t bottom = Horizontal(row1 + x);
                vst3_u8(output + (size_t)(x / 4) * 3, Vertical(top, bottom, phase));
            }

            const int weightY = phase == 0 ? 1 : phase == 1 ? 3 : 5;
            for (; x < srcWidth; x += 4)
            {
                const int weightsX[3] = { 1, 3, 5 };
                for (int i = 0; i < 3; ++i)
                {
                    const uint8_t top = Sample(row0[x + i], row0[x + i + 1], weightsX[i]);
                    const uint8_t bottom = Sample(row1[x + i], row1[x + i + 1], weightsX[i]);
                    output[(size_t)(x / 4) * 3 + i] = Sample(top, bottom, weightY);
                }
            }
        }
        return true;
    }
}
#endif
