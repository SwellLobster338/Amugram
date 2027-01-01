#include "pch.h"
#include "VideoAnimation.h"
#include "StoryFrameTiming.h"
#include "StoryScale3To4Neon.h"
#include <chrono>
#include <cstring>
#if defined(_M_ARM)
#include <arm_neon.h>
#endif

using namespace Unigram::Native;
using namespace Platform;

// Last LoadFromFile result. These are best-effort diagnostics shown by the
// managed debug overlay; no exception crosses the WinRT ABI.
static volatile LONG g_lastLoadStage = 0;
static volatile LONG g_lastLoadError = 0;

#ifdef AMUGRAM_NATIVE_DIAGNOSTICS
static LONG story_elapsed_us(std::chrono::steady_clock::time_point start,
    std::chrono::steady_clock::time_point end)
{
    const auto us = std::chrono::duration_cast<std::chrono::microseconds>(end - start).count();
    // At most 256 samples are collected, so the sums fit in a signed LONG.
    return static_cast<LONG>(us < 0 ? 0 : us > 2000000 ? 2000000 : us);
}
#endif

static void set_load_error(int stage, int error)
{
    InterlockedExchange(&g_lastLoadStage, stage);
    InterlockedExchange(&g_lastLoadError, error);
}

int VideoAnimation::GetLastLoadStage()
{
    return (int)g_lastLoadStage;
}

int VideoAnimation::GetLastLoadError()
{
    return (int)g_lastLoadError;
}

VideoAnimation::VideoAnimation()
{
    // AVPacket must be valid even when LoadFromFile fails early and the
    // C++/CX object is destroyed before the normal decoder initialization.
    memset(&pkt, 0, sizeof(pkt));
    pkt.pts = AV_NOPTS_VALUE;
    pkt.dts = AV_NOPTS_VALUE;
    pkt.pos = -1;
    pkt.stream_index = -1;
}

static int open_codec_context(int* stream_idx, AVCodecContext** dec_ctx, AVFormatContext* fmt_ctx,
    enum AVMediaType type, bool skipNonReference) {
    int ret, stream_index;
    AVStream* st;
    AVCodec* dec = NULL;
    AVDictionary* opts = NULL;

    ret = av_find_best_stream(fmt_ctx, type, -1, -1, NULL, 0);
    if (ret < 0) {
        //OutputDebugStringFormat(L"can't find %s stream in input file", av_get_media_type_string(type));
        return ret;
    }
    else {
        stream_index = ret;
        st = fmt_ctx->streams[stream_index];

        // Telegram video stickers are VP9 WebM and may contain alpha.
        // Modern Unigram intentionally prefers the libvpx VP9 decoder for this
        // path. Fall back to FFmpeg's built-in decoder when libvpx is absent.
        if (st->codecpar->codec_id == AV_CODEC_ID_VP9) {
            dec = avcodec_find_decoder_by_name("libvpx-vp9");
        }
        if (!dec) {
            dec = avcodec_find_decoder(st->codecpar->codec_id);
        }
        if (!dec) {
            //OutputDebugStringFormat(L"failed to find %s codec", av_get_media_type_string(type));
            return AVERROR(EINVAL);
        }

        *dec_ctx = avcodec_alloc_context3(dec);
        if (!*dec_ctx) {
            //OutputDebugStringFormat(L"Failed to allocate the %s codec context", av_get_media_type_string(type));
            return AVERROR(ENOMEM);
        }

        if ((ret = avcodec_parameters_to_context(*dec_ctx, st->codecpar)) < 0) {
            //OutputDebugStringFormat(L"Failed to copy %s codec parameters to decoder context", av_get_media_type_string(type));
            return ret;
        }

        // Story fallback only. Reference pictures retain their in-loop
        // filters, so differences cannot propagate via prediction.
        if (skipNonReference && type == AVMEDIA_TYPE_VIDEO && st->codecpar->codec_id == AV_CODEC_ID_HEVC)
            (*dec_ctx)->skip_loop_filter = AVDISCARD_NONREF;

        // H.264 and HEVC software decoding can exceed the frame budget on
        // ARM32. Frame threading lets FFmpeg overlap decode work. Bound the
        // number of in-flight frames and leave other codecs unchanged.
        if (type == AVMEDIA_TYPE_VIDEO &&
            (st->codecpar->codec_id == AV_CODEC_ID_HEVC || st->codecpar->codec_id == AV_CODEC_ID_H264) &&
            (dec->capabilities & AV_CODEC_CAP_FRAME_THREADS) != 0) {
            const int cpuCount = av_cpu_count();
            (*dec_ctx)->thread_count = cpuCount > 0 ? std::min(cpuCount, 4) : 1;
            (*dec_ctx)->thread_type = FF_THREAD_FRAME;
        }
        else if (type == AVMEDIA_TYPE_VIDEO && st->codecpar->codec_id == AV_CODEC_ID_VP9 &&
            st->codecpar->width > 0 && st->codecpar->width <= 512 &&
            st->codecpar->height > 0 && st->codecpar->height <= 512) {
            // Video stickers can have two active decoders on mobile. Give
            // each at most two workers, including the libvpx decoder which
            // handles its own threading through thread_count.
            const int cpuCount = av_cpu_count();
            if (dec->name && std::strcmp(dec->name, "libvpx-vp9") == 0) {
                (*dec_ctx)->thread_count = cpuCount >= 2 ? 2 : 1;
            } else if ((dec->capabilities & AV_CODEC_CAP_FRAME_THREADS) != 0) {
                (*dec_ctx)->thread_count = cpuCount >= 2 ? 2 : 1;
                (*dec_ctx)->thread_type = FF_THREAD_FRAME;
            }
        }

        av_dict_set(&opts, "refcounted_frames", "1", 0);
        if ((ret = avcodec_open2(*dec_ctx, dec, &opts)) < 0) {
            //OutputDebugStringFormat(L"Failed to open %s codec", av_get_media_type_string(type));
            return ret;
        }
        *stream_idx = stream_index;
    }

    return 0;
}

int VideoAnimation::decode_packet(VideoAnimation^ info, int* got_frame)
{
    *got_frame = 0;
    const int packetSize = info->pkt.size;
    if (info->pkt.stream_index != info->video_stream_idx) {
        return packetSize;
    }

    // send_packet takes a reference (or copies) the complete packet. A return
    // of zero bytes consumed on EAGAIN keeps the caller's packet alive until
    // the next call, after we have received the pending frame.
    const bool flushing = packetSize == 0;
    int sent = avcodec_send_packet(info->video_dec_ctx, flushing ? nullptr : &info->pkt);
    if (sent < 0 && sent != AVERROR(EAGAIN) && !(flushing && sent == AVERROR_EOF)) {
        return sent;
    }

    int received = avcodec_receive_frame(info->video_dec_ctx, info->frame);
    if (received == 0) {
        *got_frame = 1;
    } else if (received != AVERROR(EAGAIN) && !(flushing && received == AVERROR_EOF)) {
        return received;
    } else if (sent == AVERROR(EAGAIN) && received == AVERROR(EAGAIN)) {
        // The send/receive API guarantees that both sides cannot be EAGAIN.
        return AVERROR_BUG;
    }
    return sent == AVERROR(EAGAIN) ? 0 : packetSize;
}

static void requestFd(VideoAnimation^ info)
{
    //JNIEnv* jniEnv = nullptr;

    //JavaVMAttachArgs jvmArgs;
    //jvmArgs.version = JNI_VERSION_1_6;

    //bool attached;
    //if (JNI_EDETACHED == javaVm->GetEnv((void**)&jniEnv, JNI_VERSION_1_6)) {
    //    javaVm->AttachCurrentThread(&jniEnv, &jvmArgs);
    //    attached = true;
    //}
    //else {
    //    attached = false;
    //}
    //jniEnv->CallIntMethod(info->stream, jclass_AnimatedFileDrawableStream_read, (jint)0, (jint)1);
    //if (attached) {
    //    javaVm->DetachCurrentThread();
    //}
    //info->fd = open(info->src, O_RDONLY, S_IRUSR);
    if (info->sourcePath != nullptr) {
        info->src = info->sourcePath->Data();
    }
    info->fd = CreateFile2(info->src, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE, OPEN_EXISTING, nullptr);
}

static int readCallback(void* opaque, uint8_t* buf, int buf_size)
{
    VideoAnimation^ info = reinterpret_cast<VideoAnimation^>(opaque);
    if (info->stopped) {
        return AVERROR_EOF;
    }

    if (info->fd == INVALID_HANDLE_VALUE) {
        requestFd(info);
    }
    if (info->fd == INVALID_HANDLE_VALUE) {
        return AVERROR(EIO);
    }

    if (info->last_seek_p >= info->file_size) {
        return AVERROR_EOF;
    }

    const int64_t remaining = info->file_size - info->last_seek_p;
    if (remaining < buf_size) {
        buf_size = (int)remaining;
    }
    if (buf_size <= 0) {
        return AVERROR_EOF;
    }

    DWORD bytesRead = 0;
    if (!ReadFile(info->fd, buf, (DWORD)buf_size, &bytesRead, NULL)) {
        return AVERROR(EIO);
    }
    if (bytesRead == 0) {
        return AVERROR_EOF;
    }

    info->last_seek_p += bytesRead;
    return (int)bytesRead;
}

static int64_t seekCallback(void* opaque, int64_t offset, int whence)
{
    VideoAnimation^ info = reinterpret_cast<VideoAnimation^>(opaque);
    if (info->stopped) {
        return AVERROR_EOF;
    }

    if (info->fd == INVALID_HANDLE_VALUE) {
        requestFd(info);
    }
    if (info->fd == INVALID_HANDLE_VALUE) {
        return AVERROR(EIO);
    }

    if (whence & FFMPEG_AVSEEK_SIZE) {
        return info->file_size;
    }

#ifdef AVSEEK_FORCE
    whence &= ~AVSEEK_FORCE;
#endif

    DWORD moveMethod;
    switch (whence) {
    case SEEK_SET:
        moveMethod = FILE_BEGIN;
        break;
    case SEEK_CUR:
        moveMethod = FILE_CURRENT;
        break;
    case SEEK_END:
        moveMethod = FILE_END;
        break;
    default:
        return AVERROR(EINVAL);
    }

    LARGE_INTEGER distance;
    distance.QuadPart = offset;
    LARGE_INTEGER newPosition;
    if (!SetFilePointerEx(info->fd, distance, &newPosition, moveMethod)) {
        return AVERROR(EIO);
    }

    info->last_seek_p = newPosition.QuadPart;
    return info->last_seek_p;
}

VideoAnimation^ VideoAnimation::LoadFromFile(String^ filePath, bool preview, bool limitFps)
{
    return LoadFromFileCore(filePath, preview, limitFps, false);
}

VideoAnimation^ VideoAnimation::LoadFromFileForStory(String^ filePath, bool preview, bool limitFps)
{
    return LoadFromFileCore(filePath, preview, limitFps, true);
}

#ifdef AMUGRAM_NATIVE_DIAGNOSTICS
VideoAnimation^ VideoAnimation::LoadFromFileStoryFilterTest(String^ filePath, bool preview, bool limitFps, bool skipNonReference)
{
    return LoadFromFileCore(filePath, preview, limitFps, skipNonReference);
}
#endif

VideoAnimation^ VideoAnimation::LoadFromFileCore(String^ filePath, bool preview, bool limitFps, bool skipNonReference)
{
    set_load_error(0, 0);

    if (filePath == nullptr || filePath->Length() == 0) {
        set_load_error(1, EINVAL);
        return nullptr;
    }

    VideoAnimation^ info = ref new VideoAnimation();
    info->sourcePath = filePath; // Keep the backing string alive for requestFd().
    info->src = info->sourcePath->Data();
    info->limitFps = limitFps;

    info->fd = CreateFile2(info->src, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE, OPEN_EXISTING, nullptr);
    if (info->fd == INVALID_HANDLE_VALUE) {
        set_load_error(2, (int)GetLastError());
        delete info;
        return nullptr;
    }

    LARGE_INTEGER size;
    if (!GetFileSizeEx(info->fd, &size) || size.QuadPart <= 0) {
        set_load_error(3, (int)GetLastError());
        delete info;
        return nullptr;
    }

    info->file_size = size.QuadPart;
    info->ioBuffer = (unsigned char*)av_malloc(64 * 1024);
    if (info->ioBuffer == nullptr) {
        set_load_error(4, AVERROR(ENOMEM));
        delete info;
        return nullptr;
    }

    info->ioContext = avio_alloc_context(info->ioBuffer, 64 * 1024, 0, (void*)info, readCallback, nullptr, seekCallback);
    if (info->ioContext == nullptr) {
        set_load_error(4, AVERROR(ENOMEM));
        delete info;
        return nullptr;
    }

    info->fmt_ctx = avformat_alloc_context();
    if (info->fmt_ctx == nullptr) {
        set_load_error(5, AVERROR(ENOMEM));
        delete info;
        return nullptr;
    }
    info->fmt_ctx->pb = info->ioContext;
    info->fmt_ctx->flags |= AVFMT_FLAG_CUSTOM_IO;

    // Give WebM an explicit Matroska demuxer. The old implementation used a
    // fake HTTP URL and relied entirely on probing, which is fragile with the
    // custom UWP AVIO callbacks and was especially bad with relative seeks.
    AVInputFormat* inputFormat = nullptr;
    const wchar_t* dot = wcsrchr(info->src, L'.');
    const bool isWebm = dot != nullptr && _wcsicmp(dot, L".webm") == 0;
    if (isWebm) {
        inputFormat = av_find_input_format("matroska");
        if (inputFormat == nullptr) {
            set_load_error(6, AVERROR(EINVAL));
            delete info;
            return nullptr;
        }
    }

    AVDictionary* options = NULL;
    av_dict_set(&options, "usetoc", "1", 0);
    int ret = avformat_open_input(&info->fmt_ctx, isWebm ? "sticker.webm" : "animation.bin", inputFormat, &options);
    av_dict_free(&options);
    if (ret < 0) {
        set_load_error(7, ret);
        delete info;
        return nullptr;
    }

    info->fmt_ctx->flags |= AVFMT_FLAG_FAST_SEEK;
    if (preview) {
        info->fmt_ctx->flags |= AVFMT_FLAG_NOBUFFER;
    }

    if ((ret = avformat_find_stream_info(info->fmt_ctx, NULL)) < 0) {
        set_load_error(8, ret);
        delete info;
        return nullptr;
    }

    ret = open_codec_context(&info->video_stream_idx, &info->video_dec_ctx, info->fmt_ctx, AVMEDIA_TYPE_VIDEO, skipNonReference);
    if (ret >= 0) {
        info->video_stream = info->fmt_ctx->streams[info->video_stream_idx];
    }
    else {
        set_load_error(9, ret);
        delete info;
        return nullptr;
    }

    if (info->video_stream == nullptr) {
        set_load_error(9, AVERROR_STREAM_NOT_FOUND);
        delete info;
        return nullptr;
    }

    info->frame = av_frame_alloc();
    if (info->frame == nullptr) {
        set_load_error(9, AVERROR(ENOMEM));
        delete info;
        return nullptr;
    }

    av_packet_unref(&info->pkt);
    info->pkt.data = NULL;
    info->pkt.size = 0;
    info->pkt.stream_index = -1;

    info->pixelWidth = info->video_dec_ctx->width;
    info->pixelHeight = info->video_dec_ctx->height;
    if (info->pixelWidth <= 0 || info->pixelHeight <= 0) {
        set_load_error(9, AVERROR_INVALIDDATA);
        delete info;
        return nullptr;
    }

    AVDictionaryEntry* rotate_tag = av_dict_get(info->video_stream->metadata, "rotate", NULL, 0);
    if (rotate_tag && *rotate_tag->value && strcmp(rotate_tag->value, "0")) {
        char* tail;
        info->rotation = (int)av_strtod(rotate_tag->value, &tail);
        if (*tail) {
            info->rotation = 0;
        }
    }
    else {
        info->rotation = 0;
    }
    info->duration = (int32_t)(info->fmt_ctx->duration * 1000 / AV_TIME_BASE);

    if (info->video_stream->codecpar->codec_id == AV_CODEC_ID_H264) {
        info->framerate = (int)av_q2d(info->video_stream->avg_frame_rate);
    }
    else {
        info->framerate = (int)av_q2d(info->video_stream->r_frame_rate);
    }

    const AVRational storyRate = av_guess_frame_rate(info->fmt_ctx, info->video_stream, nullptr);
    if (storyRate.num > 0 && storyRate.den > 0) {
        const double frameMs = 1000.0 * storyRate.den / storyRate.num;
        if (frameMs >= 1 && frameMs <= 1000) info->storyFrameDurationMs = frameMs;
    }

    set_load_error(10, 0);
    return info;
}

void VideoAnimation::Stop()
{
    VideoAnimation^ info = this;
    info->stopped = true;
}

void VideoAnimation::PrepareToSeek()
{
    VideoAnimation^ info = this;
    info->seeking = true;
}

void VideoAnimation::SeekToMilliseconds(int64_t ms, bool precise)
{
    VideoAnimation^ info = this;
    info->seeking = false;
    if (info->storyFramePending) av_frame_unref(info->frame);
    info->storyFramePending = false;
    info->storyHasTime = false;
    info->storyLoopOffsetMs = 0;
    info->storyLastTimeMs = static_cast<double>(ms);
    int64_t pts = (int64_t)(ms / av_q2d(info->video_stream->time_base) / 1000);
    int ret = 0;
    av_packet_unref(&info->pkt);
    if ((ret = av_seek_frame(info->fmt_ctx, info->video_stream_idx, pts, AVSEEK_FLAG_BACKWARD | AVSEEK_FLAG_FRAME)) < 0) {
        info->SetRenderDiagnostic(7, ret);
        //OutputDebugStringFormat(L"can't seek file %s, %s", info->src, av_err2str(ret));
        return;
    }
    else {
        avcodec_flush_buffers(info->video_dec_ctx);
        if (!precise) {
            return;
        }
        int got_frame = 0;
        int32_t tries = 1000;
        while (tries > 0) {
            if (info->pkt.size <= 0) {
                // Never reuse an AVPacket after its backing AVBufferRef has been
                // released. The old code shallow-copied pkt to orig_pkt and
                // unref'ed only orig_pkt, leaving pkt.buf dangling.
                av_packet_unref(&info->pkt);
                ret = av_read_frame(info->fmt_ctx, &info->pkt);
            }

            if (ret >= 0 && info->pkt.size > 0) {
                ret = decode_packet(info, &got_frame);
                if (ret < 0) {
                    av_packet_unref(&info->pkt);
                    if (info->has_decoded_frames) {
                        ret = 0;
                    }
                }
                else {
                    info->pkt.data += ret;
                    info->pkt.size -= ret;

                    if (info->pkt.size <= 0) {
                        av_packet_unref(&info->pkt);
                    }
                }
            }
            else {
                // Flush the video decoder at EOF. Make sure decode_packet sees
                // the packet as belonging to the video stream.
                av_packet_unref(&info->pkt);
                info->pkt.data = NULL;
                info->pkt.size = 0;
                info->pkt.stream_index = info->video_stream_idx;
                ret = decode_packet(info, &got_frame);
                if (ret < 0) {
                    return;
                }
                if (got_frame == 0) {
                    av_packet_unref(&info->pkt);
                    av_seek_frame(info->fmt_ctx, info->video_stream_idx, 0, AVSEEK_FLAG_BACKWARD | AVSEEK_FLAG_FRAME);
                    avcodec_flush_buffers(info->video_dec_ctx);
                    return;
                }
            }
            if (ret < 0) {
                return;
            }
            if (got_frame) {
                if (info->frame->format == AV_PIX_FMT_YUV420P || info->frame->format == AV_PIX_FMT_BGRA || info->frame->format == AV_PIX_FMT_YUVJ420P) {
                    int64_t pkt_pts = info->frame->best_effort_timestamp;
                    if (pkt_pts >= pts) {
                        return;
                    }
                }
                av_frame_unref(info->frame);
            }
            tries--;
        }
    }
}

int VideoAnimation::RenderSync(CanvasBitmap^ bitmap, bool preview)
{
    return RenderFrameCore(bitmap, preview, -1);
}

int VideoAnimation::RenderStoryFrame(CanvasBitmap^ bitmap, double positionMs, bool preview)
{
    return RenderFrameCore(bitmap, preview, positionMs >= 0 ? positionMs : 0);
}

#if defined(_M_ARM)
// BT.601 limited-range, opaque I420. Eight luma samples share four chroma
// samples. Widen to 32 bits before multiplying, then round and saturate.
static inline uint8x8_t story_neon_channel(int16x8_t y, int16x8_t u, int16x8_t v, int cu, int cv)
{
    auto lo = vmull_n_s16(vget_low_s16(y), 298);
    auto hi = vmull_n_s16(vget_high_s16(y), 298);
    lo = vmlal_n_s16(lo, vget_low_s16(u), cu);
    hi = vmlal_n_s16(hi, vget_high_s16(u), cu);
    lo = vmlal_n_s16(lo, vget_low_s16(v), cv);
    hi = vmlal_n_s16(hi, vget_high_s16(v), cv);
    return vqmovun_s16(vcombine_s16(vqrshrn_n_s32(lo, 8), vqrshrn_n_s32(hi, 8)));
}

static inline uint8x8_t story_neon_chroma(const uint8_t* src)
{
    // memcpy permits unaligned input and reads only the four valid samples.
    uint32_t packed;
    memcpy(&packed, src, sizeof(packed));
    const auto bytes = vreinterpret_u8_u32(vdup_n_u32(packed));
    return vzip_u8(bytes, bytes).val[0];
}

static inline uint8_t story_clip_byte(int value)
{
    return (uint8_t)(value < 0 ? 0 : value > 255 ? 255 : value);
}

static void story_i420_to_bgra_neon(const uint8_t* y, int sy, const uint8_t* u, int su,
    const uint8_t* v, int sv, uint8_t* dst, int stride, int width, int height)
{
    const auto sixteen = vdupq_n_s16(16);
    const auto center = vdupq_n_s16(128);
    for (int row = 0; row < height; ++row) {
        auto py = y + (int64_t)row * sy;
        auto pu = u + (int64_t)(row / 2) * su;
        auto pv = v + (int64_t)(row / 2) * sv;
        auto out = dst + (size_t)row * stride;
        int x = 0;
        for (; x + 8 <= width; x += 8) {
            const auto yy = vsubq_s16(vreinterpretq_s16_u16(vmovl_u8(vld1_u8(py + x))), sixteen);
            const auto uu = vsubq_s16(vreinterpretq_s16_u16(vmovl_u8(story_neon_chroma(pu + x / 2))), center);
            const auto vv = vsubq_s16(vreinterpretq_s16_u16(vmovl_u8(story_neon_chroma(pv + x / 2))), center);
            uint8x8x4_t bgra;
            bgra.val[0] = story_neon_channel(yy, uu, vv, 516, 0);
            bgra.val[1] = story_neon_channel(yy, uu, vv, -100, -208);
            bgra.val[2] = story_neon_channel(yy, uu, vv, 0, 409);
            bgra.val[3] = vdup_n_u8(255);
            vst4_u8(out + (size_t)x * 4, bgra);
        }
        for (; x < width; ++x) {
            const int c = 298 * ((int)py[x] - 16);
            const int d = (int)pu[x / 2] - 128;
            const int e = (int)pv[x / 2] - 128;
            out[x * 4 + 0] = story_clip_byte((c + 516 * d + 128) >> 8);
            out[x * 4 + 1] = story_clip_byte((c - 100 * d - 208 * e + 128) >> 8);
            out[x * 4 + 2] = story_clip_byte((c + 409 * e + 128) >> 8);
            out[x * 4 + 3] = 255;
        }
    }
}
#endif

bool VideoAnimation::ConvertYuv420(int outputWidth, int outputHeight, bool story)
{
    // libyuv's ARGB byte order on little-endian Windows is BGRA, matching
    // the Canvas bitmap. Restrict this path to matrices libyuv implements.
    const auto format = frame->format;
    const bool alpha = format == AV_PIX_FMT_YUVA420P;
    if (format != AV_PIX_FMT_YUV420P && format != AV_PIX_FMT_YUVJ420P && !alpha)
        return false;

    const int sourceWidth = frame->width;
    const int sourceHeight = frame->height;
    // Keep libyuv's integer stride/plane calculations bounded.
    if (sourceWidth <= 0 || sourceHeight <= 0 || outputWidth <= 0 || outputHeight <= 0 ||
        sourceWidth > 16384 || sourceHeight > 16384 || outputWidth > 16384 || outputHeight > 16384)
        return false;

    const int chromaWidth = (sourceWidth + 1) / 2;
    auto validPlane = [](const uint8_t* data, int stride, int minimum) {
        const int64_t magnitude = stride < 0 ? -(int64_t)stride : stride;
        return data != nullptr && magnitude >= minimum;
    };
    if (!validPlane(frame->data[0], frame->linesize[0], sourceWidth) ||
        !validPlane(frame->data[1], frame->linesize[1], chromaWidth) ||
        !validPlane(frame->data[2], frame->linesize[2], chromaWidth) ||
        (alpha && !validPlane(frame->data[3], frame->linesize[3], sourceWidth)))
        return false;

    const bool fullRange = format == AV_PIX_FMT_YUVJ420P || frame->color_range == AVCOL_RANGE_JPEG;
    if (frame->color_range != AVCOL_RANGE_UNSPECIFIED &&
        frame->color_range != AVCOL_RANGE_MPEG && frame->color_range != AVCOL_RANGE_JPEG)
        return false;
    const bool bt709 = frame->colorspace == AVCOL_SPC_BT709;
    if (!bt709 && frame->colorspace != AVCOL_SPC_UNSPECIFIED &&
        frame->colorspace != AVCOL_SPC_BT470BG && frame->colorspace != AVCOL_SPC_SMPTE170M)
        return false;
    // This bundled libyuv has no full-range BT.709 conversion.
    if (bt709 && fullRange)
        return false;

    const uint8_t* y = frame->data[0];
    const uint8_t* u = frame->data[1];
    const uint8_t* v = frame->data[2];
    const uint8_t* a = alpha ? frame->data[3] : nullptr;
    int sy = frame->linesize[0], su = frame->linesize[1], sv = frame->linesize[2];
    int sa = alpha ? frame->linesize[3] : 0;

    if (sourceWidth != outputWidth || sourceHeight != outputHeight) {
        const size_t yBytes = (size_t)outputWidth * outputHeight;
        const int cw = (outputWidth + 1) / 2;
        const int ch = (outputHeight + 1) / 2;
        const size_t cBytes = (size_t)cw * ch;
        // Dimensions are bounded above, but also check size_t on ARM32.
        const size_t maxSize = std::numeric_limits<size_t>::max();
        if (cBytes > (maxSize - yBytes) / 2)
            return false;
        const size_t planesBytes = yBytes + 2 * cBytes;
        if (alpha && yBytes > maxSize - planesBytes)
            return false;
        const size_t needed = planesBytes + (alpha ? yBytes : 0);
        if (scaledYuvCapacity < needed) {
            auto replacement = static_cast<uint8_t*>(av_malloc(needed));
            if (!replacement)
                return false;
            av_freep(&scaledYuvPixels);
            scaledYuvPixels = replacement;
            scaledYuvCapacity = needed;
        }
        uint8_t* dy = scaledYuvPixels;
        uint8_t* du = dy + yBytes;
        uint8_t* dv = du + cBytes;
        uint8_t* da = alpha ? dv + cBytes : nullptr;
        bool scaled = false;
#if defined(_M_ARM) && !defined(_M_ARM64)
        bool useScaleNeon = story && !alpha && !(sourceWidth & 7) && !(sourceHeight & 7) &&
            outputWidth == sourceWidth / 4 * 3 && outputHeight == sourceHeight / 4 * 3;
#ifdef AMUGRAM_NATIVE_DIAGNOSTICS
        useScaleNeon = useScaleNeon && InterlockedCompareExchange(&storyScaleNeonEnabled, 0, 0) != 0;
#endif
        if (useScaleNeon)
        {
            scaled = StoryScale3To4Neon::ScalePlane(y, sy, sourceWidth, sourceHeight, dy, outputWidth, outputWidth, outputHeight) &&
                StoryScale3To4Neon::ScalePlane(u, su, chromaWidth, (sourceHeight + 1) / 2, du, cw, cw, ch) &&
                StoryScale3To4Neon::ScalePlane(v, sv, chromaWidth, (sourceHeight + 1) / 2, dv, cw, cw, ch);
#ifdef AMUGRAM_NATIVE_DIAGNOSTICS
            if (scaled) InterlockedIncrement(&storyScaleNeonFrames);
#endif
        }
#endif
        if (!scaled && libyuv::I420Scale(y, sy, u, su, v, sv, sourceWidth, sourceHeight,
            dy, outputWidth, du, cw, dv, cw, outputWidth, outputHeight, libyuv::kFilterBilinear) != 0)
            return false;
        if (alpha) {
            libyuv::ScalePlane(a, sa, sourceWidth, sourceHeight, da, outputWidth,
                outputWidth, outputHeight, libyuv::kFilterBilinear);
        }
        y = dy; u = du; v = dv; a = da;
        sy = outputWidth; su = cw; sv = cw; sa = outputWidth;
    }

    const int stride = outputWidth * 4;
#if defined(_M_ARM)
    bool useStoryNeon = story;
#ifdef AMUGRAM_NATIVE_DIAGNOSTICS
    // Benchmark can explicitly select the scalar baseline.
    useStoryNeon = useStoryNeon && InterlockedCompareExchange(&storyNeonEnabled, 0, 0) != 0;
#endif
    if (useStoryNeon && !alpha && !bt709 && !fullRange) {
        story_i420_to_bgra_neon(y, sy, u, su, v, sv, renderPixels, stride, outputWidth, outputHeight);
#ifdef AMUGRAM_NATIVE_DIAGNOSTICS
        InterlockedIncrement(&storyNeonFrames);
#endif
        return true;
    }
#else
    (void)story;
#endif
    int result;
    if (!bt709 && !fullRange && alpha) {
        // attenuate=1 produces premultiplied BGRA for Win2D.
        result = libyuv::I420AlphaToARGB(y, sy, u, su, v, sv, a, sa,
            renderPixels, stride, outputWidth, outputHeight, 1);
    } else {
        if (bt709)
            result = libyuv::H420ToARGB(y, sy, u, su, v, sv, renderPixels, stride, outputWidth, outputHeight);
        else if (fullRange)
            result = libyuv::J420ToARGB(y, sy, u, su, v, sv, renderPixels, stride, outputWidth, outputHeight);
        else
            result = libyuv::I420ToARGB(y, sy, u, su, v, sv, renderPixels, stride, outputWidth, outputHeight);
        if (result == 0 && alpha) {
            // The opaque converters above use the requested colour matrix.
            // Apply the straight alpha plane and premultiply each channel.
            for (int row = 0; row < outputHeight; ++row) {
                uint8_t* dst = renderPixels + (size_t)row * stride;
                const uint8_t* srcAlpha = a + (int64_t)row * sa;
                for (int col = 0; col < outputWidth; ++col, dst += 4) {
                    const unsigned av = srcAlpha[col];
                    dst[0] = (uint8_t)((dst[0] * av + 127) / 255);
                    dst[1] = (uint8_t)((dst[1] * av + 127) / 255);
                    dst[2] = (uint8_t)((dst[2] * av + 127) / 255);
                    dst[3] = (uint8_t)av;
                }
            }
        }
    }
    return result == 0;
}

int VideoAnimation::RenderFrameCore(CanvasBitmap^ bitmap, bool preview, double storyPositionMs)
{
    //int64_t time = ConnectionsManager::getInstance(0).getCurrentTimeMonotonicMillis();
    VideoAnimation^ info = this;

    // The story clock may tick at 60 Hz while the next video frame is
    // still in the future. Keep the decoded frame and avoid entering the
    // packet/conversion path until its presentation time.
    if (storyPositionMs >= 0 && info->storyFramePending &&
        amugram_story::DecideFrame(info->storyLoopOffsetMs + info->storyPendingTimeMs,
            storyPositionMs) == amugram_story::FrameDecision::Wait)
        return 0;

    info->SetRenderDiagnostic(0, 0);
    const bool story = storyPositionMs >= 0;
    if (!story && info->limitFps && info->nextFrame && info->nextFrame < info->prevFrame + info->prevDuration + info->limitedDuration) {
        info->nextFrame += info->limitedDuration;
        return 0;
    }

    int ret = 0;
    int got_frame = 0;
    int32_t triesCount = preview ? 50 : 6;
    const auto storyWorkStarted = story ? std::chrono::steady_clock::now() :
        std::chrono::steady_clock::time_point();
#ifdef AMUGRAM_NATIVE_DIAGNOSTICS
    const bool storyTiming = story && InterlockedCompareExchange(&info->storyTimingEnabled, 0, 0) != 0 &&
        InterlockedCompareExchange(&info->storyTimingSamples, 0, 0) < 256;
#endif
    //info->has_decoded_frames = false;
    while (!info->stopped && triesCount != 0) {
        const bool pendingStoryFrame = story && info->storyFramePending;
        if (pendingStoryFrame) {
            info->storyFramePending = false;
            got_frame = 1;
            ret = 0;
        } else {
            if (info->pkt.size <= 0) {
                // av_read_frame expects a clean AVPacket. With FFmpeg 4.4 the old
                // orig_pkt shallow-copy trick can leave pkt.buf dangling after the
                // first decoded frame and crash on the next read.
                av_packet_unref(&info->pkt);
                ret = av_read_frame(info->fmt_ctx, &info->pkt);
                if (ret < 0 && ret != AVERROR_EOF) info->SetRenderDiagnostic(1, ret);
            }

            if (ret >= 0 && info->pkt.size > 0) {
                ret = decode_packet(info, &got_frame);
                if (ret < 0) {
                    info->SetRenderDiagnostic(2, ret);
                    av_packet_unref(&info->pkt);
                    if (info->has_decoded_frames) {
                        ret = 0;
                    }
                }
                else {
                    info->pkt.data += ret;
                    info->pkt.size -= ret;

                    if (info->pkt.size <= 0) {
                        av_packet_unref(&info->pkt);
                    }
                }
            }
            else {
                // Flush after EOF.
                av_packet_unref(&info->pkt);
                info->pkt.data = NULL;
                info->pkt.size = 0;
                info->pkt.stream_index = info->video_stream_idx;
                ret = decode_packet(info, &got_frame);
                if (ret < 0) {
                    info->SetRenderDiagnostic(2, ret);
                    return 0;
                }
                // A preview stops at EOF instead of repeatedly flushing a
                // decoder that cannot produce another frame.
                if (preview && got_frame == 0) return 0;
                if (!preview && got_frame == 0) {
                    if (info->has_decoded_frames) {
                        info->nextFrame = 0;
                        if (story) {
                            const double durationMs = info->duration > 0 ? info->duration : 0;
                            info->storyLoopOffsetMs += amugram_story::LoopDuration(durationMs, info->storyLastTimeMs, info->storyFrameDurationMs);
                            info->storyLastTimeMs = 0;
                            info->storyHasTime = false;
                        }
                        av_packet_unref(&info->pkt);
                        if ((ret = av_seek_frame(info->fmt_ctx, info->video_stream_idx, 0, AVSEEK_FLAG_BACKWARD | AVSEEK_FLAG_FRAME)) < 0) {
                            info->SetRenderDiagnostic(7, ret);
                            return 0;
                        }
                        else {
                            avcodec_flush_buffers(info->video_dec_ctx);
                        }
                    }
                }
            }
        } // No decoder call while a future story frame is retained.
        if (ret < 0 || info->seeking) {
            return 0;
        }
        if (got_frame) {
            // Conversion is the next stage until the bitmap upload succeeds.
            info->SetRenderDiagnostic(3, AVERROR(EINVAL));
            auto timestamp = (1000.0 * info->frame->best_effort_timestamp * av_q2d(info->video_stream->time_base));
            if (story) {
                double frameTime;
                if (pendingStoryFrame) {
                    frameTime = info->storyPendingTimeMs;
                } else if (info->frame->best_effort_timestamp == AV_NOPTS_VALUE) {
                    frameTime = info->storyLastTimeMs + (info->storyHasTime ? info->storyFrameDurationMs : 0);
                } else {
                    const auto start = info->video_stream->start_time == AV_NOPTS_VALUE ? 0 : info->video_stream->start_time;
                    frameTime = 1000.0 * (info->frame->best_effort_timestamp - start) * av_q2d(info->video_stream->time_base);
                    if (frameTime < 0) frameTime = 0;
                }
                const double due = info->storyLoopOffsetMs + frameTime;
                const auto decision = amugram_story::DecideFrame(due, storyPositionMs);
                if (decision == amugram_story::FrameDecision::Wait) {
                    info->storyFramePending = true;
                    info->storyPendingTimeMs = frameTime;
                    return 0;
                }
                info->storyLastTimeMs = frameTime;
                info->storyHasTime = true;
                timestamp = frameTime;
                // Catch up after a stall without converting obsolete frames,
                // but present the newest decoded frame if decoding is already
                // expensive. Otherwise a slow decoder can skip every frame
                // forever while the media clock advances.
                if (decision == amugram_story::FrameDecision::Skip && triesCount > 1 &&
                    std::chrono::steady_clock::now() - storyWorkStarted < std::chrono::milliseconds(16)) {
                    info->has_decoded_frames = true;
                    av_frame_unref(info->frame);
                    triesCount--;
                    continue;
                }
            }

            if (!story && info->limitFps && timestamp < info->nextFrame) {
                info->has_decoded_frames = true;
                av_frame_unref(info->frame);

                continue;
            }

            //OutputDebugStringFormat(L"decoded frame with w = %d, h = %d, format = %d", info->frame->width, info->frame->height, info->frame->format);
            // Video stickers can decode to YUVA420P (alpha) when libvpx is
            // available. Use swscale for every valid software pixel format so
            // alpha-capable VP9 isn't silently ignored by the old YUV420-only
            // branch. Keep an aligned per-animation output buffer so 25-fps
            // playback doesn't allocate/free the full RGBA image every frame.
            // The caller can request a smaller story bitmap matching its actual
            // display size. Convert directly into that size instead of uploading
            // a full-resolution frame and scaling it again in the compositor.
            const auto bitmapSize = bitmap->SizeInPixels;
            const auto outputWidth = bitmapSize.Width;
            const auto outputHeight = bitmapSize.Height;
            info->SetRenderGeometry(info->frame->format, info->frame->width, info->frame->height,
                (int)outputWidth, (int)outputHeight);
            if (info->frame->format <= AV_PIX_FMT_NONE || info->frame->format >= AV_PIX_FMT_NB)
                info->SetRenderDiagnostic(8, AVERROR(EINVAL));
            else
                info->SetRenderDiagnostic(9, AVERROR(EINVAL));
            if (info->frame->format > AV_PIX_FMT_NONE && info->frame->format < AV_PIX_FMT_NB &&
                info->frame->width > 0 && info->frame->height > 0 &&
                outputWidth > 0 && outputHeight > 0 &&
                outputWidth <= std::numeric_limits<int32_t>::max() / 4 &&
                outputHeight <= std::numeric_limits<int32_t>::max()) {
                const size_t width = static_cast<size_t>(outputWidth);
                const size_t height = static_cast<size_t>(outputHeight);
                const size_t maxSize = std::numeric_limits<size_t>::max();
                info->SetRenderDiagnostic(10, AVERROR(EOVERFLOW));
                if (width <= maxSize / 4 && height <= maxSize / (width * 4)) {
                    const size_t requiredBytes = width * height * 4;
                    info->SetRenderDiagnostic(10, AVERROR(EOVERFLOW));
                    if (requiredBytes <= std::numeric_limits<uint32_t>::max())
                        info->SetRenderDiagnostic(11, AVERROR(ENOMEM));
                    if (requiredBytes <= std::numeric_limits<uint32_t>::max() &&
                        info->renderPixelsCapacity < requiredBytes) {
                        auto replacement = static_cast<uint8_t*>(av_malloc(requiredBytes));
                        if (replacement != nullptr) {
                            av_freep(&info->renderPixels);
                            info->renderPixels = replacement;
                            info->renderPixelsCapacity = requiredBytes;
                        }
                    }

                    if (info->renderPixels != nullptr && info->renderPixelsCapacity >= requiredBytes) {
#ifdef AMUGRAM_NATIVE_DIAGNOSTICS
                        const auto convertStarted = storyTiming ? std::chrono::steady_clock::now() :
                            std::chrono::steady_clock::time_point();
#endif
                        int scaled = info->ConvertYuv420((int)outputWidth, (int)outputHeight, story)
                            ? (int)outputHeight : 0;
                        if (scaled == 0) {
                            info->SetRenderDiagnostic(12, AVERROR(EINVAL));
                            // Other pixel formats and colour matrices still use swscale.
                            if (!info->sws_ctx ||
                                info->swsSourceWidth != info->frame->width ||
                                info->swsSourceHeight != info->frame->height ||
                                info->swsSourceFormat != info->frame->format ||
                                info->swsOutputWidth != static_cast<int>(outputWidth) ||
                                info->swsOutputHeight != static_cast<int>(outputHeight)) {
                                info->sws_ctx = sws_getCachedContext(
                                    info->sws_ctx, info->frame->width, info->frame->height,
                                    (AVPixelFormat)info->frame->format,
                                    static_cast<int>(outputWidth), static_cast<int>(outputHeight),
                                    AV_PIX_FMT_BGRA, SWS_BILINEAR, NULL, NULL, NULL);
                                if (info->sws_ctx != nullptr) {
                                    info->swsSourceWidth = info->frame->width;
                                    info->swsSourceHeight = info->frame->height;
                                    info->swsSourceFormat = info->frame->format;
                                    info->swsOutputWidth = static_cast<int>(outputWidth);
                                    info->swsOutputHeight = static_cast<int>(outputHeight);
                                }
                            }
                            if (info->sws_ctx != nullptr) {
                                uint8_t* outputData[4] = { info->renderPixels, nullptr, nullptr, nullptr };
                                int outputLines[4] = { static_cast<int>(outputWidth) * 4, 0, 0, 0 };
                                scaled = sws_scale(info->sws_ctx, info->frame->data,
                                    info->frame->linesize, 0, info->frame->height, outputData, outputLines);
                                info->SetRenderDiagnostic(13, scaled);
                            }
                        }
                        if (scaled > 0) {
#ifdef AMUGRAM_NATIVE_DIAGNOSTICS
                            const auto uploadStarted = storyTiming ? std::chrono::steady_clock::now() :
                                std::chrono::steady_clock::time_point();
#endif
                            ComPtr<ABI::Microsoft::Graphics::Canvas::ICanvasBitmap> bitmapAbi;
                            auto unknown = reinterpret_cast<IUnknown*>(bitmap);
                            const HRESULT queryResult = unknown->QueryInterface(IID_PPV_ARGS(&bitmapAbi));
                            if (SUCCEEDED(queryResult)) {
                                const HRESULT uploadResult = bitmapAbi->SetPixelBytes(
                                    static_cast<uint32_t>(requiredBytes), info->renderPixels);
                                if (FAILED(uploadResult)) {
                                    info->SetRenderDiagnostic(5, (int)uploadResult);
                                    info->has_decoded_frames = true;
                                    av_frame_unref(info->frame);
                                    return 0;
                                }
#ifdef AMUGRAM_NATIVE_DIAGNOSTICS
                                if (storyTiming) {
                                    const auto uploadEnded = std::chrono::steady_clock::now();
                                    InterlockedExchangeAdd(&info->storyDecodeUs, story_elapsed_us(storyWorkStarted, convertStarted));
                                    InterlockedExchangeAdd(&info->storyConvertUs, story_elapsed_us(convertStarted, uploadStarted));
                                    InterlockedExchangeAdd(&info->storyUploadUs, story_elapsed_us(uploadStarted, uploadEnded));
                                    InterlockedIncrement(&info->storyTimingSamples);
                                }
#endif
                                info->SetRenderDiagnostic(6, 0);
                                info->prevFrame = timestamp;
                                info->prevDuration = (1000 * info->frame->pkt_duration * av_q2d(info->video_stream->time_base));
                                info->nextFrame = timestamp + info->limitedDuration;
                                info->has_decoded_frames = true;
                                av_frame_unref(info->frame);
                                return 1;
                            }
                            info->SetRenderDiagnostic(4, (int)queryResult);
                        }
                    }
                }
            }
            // A frame was decoded but couldn't be converted to the Win2D bitmap.
            // Keep looking instead of reporting a successful render.
            info->has_decoded_frames = true;
            av_frame_unref(info->frame);
            triesCount--;
            continue;
        }
        if (!info->has_decoded_frames) {
            triesCount--;
        }
    }
#ifdef AMUGRAM_NATIVE_DIAGNOSTICS
    if (InterlockedCompareExchange(&info->renderStage, 0, 0) == 0)
        info->SetRenderDiagnostic(2, AVERROR(EAGAIN)); // No decoded frame yet.
#endif
    return 0;
}

//jint videoOnJNILoad(JavaVM* vm, JNIEnv* env) {
//    jclass_AnimatedFileDrawableStream = (jclass)env->NewGlobalRef(env->FindClass("org/telegram/messenger/AnimatedFileDrawableStream"));
//    if (jclass_AnimatedFileDrawableStream == 0) {
//        return JNI_FALSE;
//    }
//    jclass_AnimatedFileDrawableStream_read = env->GetMethodID(jclass_AnimatedFileDrawableStream, "read", "(II)I");
//    if (jclass_AnimatedFileDrawableStream_read == 0) {
//        return JNI_FALSE;
//    }
//    jclass_AnimatedFileDrawableStream_cancel = env->GetMethodID(jclass_AnimatedFileDrawableStream, "cancel", "()V");
//    if (jclass_AnimatedFileDrawableStream_cancel == 0) {
//        return JNI_FALSE;
//    }
//
//    return JNI_TRUE;
//}
