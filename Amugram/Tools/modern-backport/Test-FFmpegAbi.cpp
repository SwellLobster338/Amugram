#include <stddef.h>
extern "C" {
#include <libavcodec/avcodec.h>
#include <libavutil/frame.h>
#include <libavutil/pixfmt.h>
}
static_assert(sizeof(void*) == 4, "ARM32 pointer required");
static_assert(offsetof(AVPacket, data) == 24, "Managed AVPacket data offset mismatch");
static_assert(offsetof(AVFrame, linesize) == 32, "Managed AVFrame linesize offset mismatch");
static_assert(offsetof(AVFrame, width) == 68, "Managed AVFrame width offset mismatch");
static_assert(offsetof(AVFrame, height) == 72, "Managed AVFrame height offset mismatch");
static_assert(offsetof(AVFrame, format) == 80, "Managed AVFrame pixel format offset mismatch");
static_assert(AV_PIX_FMT_BGRA == 28, "Managed BGRA enum mismatch");
