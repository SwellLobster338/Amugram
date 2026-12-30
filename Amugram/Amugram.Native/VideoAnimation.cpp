#include "pch.h"
#include "VideoAnimation.h"

using namespace Unigram::Native;
using namespace Platform;

// Last LoadFromFile result. These are best-effort diagnostics shown by the
// managed debug overlay; no exception crosses the WinRT ABI.
static volatile LONG g_lastLoadStage = 0;
static volatile LONG g_lastLoadError = 0;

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

static int open_codec_context(int* stream_idx, AVCodecContext** dec_ctx, AVFormatContext* fmt_ctx, enum AVMediaType type) {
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

        // HEVC software decoding is substantially heavier than the H.264 path
        // on the target Lumia 640. This playback path did not request decoder
        // parallelism, so FFmpeg's default was used. Enable frame threading
        // only when the selected decoder advertises support;
        // file playback can feed future packets and tolerate its small startup
        // delay. Keep the cap at four for the quad-core ARM target and avoid
        // changing unrelated codecs or callers.
        if (type == AVMEDIA_TYPE_VIDEO && st->codecpar->codec_id == AV_CODEC_ID_HEVC &&
            (dec->capabilities & AV_CODEC_CAP_FRAME_THREADS) != 0) {
            const int cpuCount = av_cpu_count();
            (*dec_ctx)->thread_count = cpuCount > 0 ? std::min(cpuCount, 4) : 1;
            (*dec_ctx)->thread_type = FF_THREAD_FRAME;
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
    int ret = 0;
    int decoded = info->pkt.size;
    *got_frame = 0;

    if (info->pkt.stream_index == info->video_stream_idx) {
#pragma warning(disable: 4996)
        ret = avcodec_decode_video2(info->video_dec_ctx, info->frame, got_frame, &info->pkt);
        if (ret != 0) {
            return ret;
        }
    }

    return decoded;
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

    ret = open_codec_context(&info->video_stream_idx, &info->video_dec_ctx, info->fmt_ctx, AVMEDIA_TYPE_VIDEO);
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
    int64_t pts = (int64_t)(ms / av_q2d(info->video_stream->time_base) / 1000);
    int ret = 0;
    av_packet_unref(&info->pkt);
    if ((ret = av_seek_frame(info->fmt_ctx, info->video_stream_idx, pts, AVSEEK_FLAG_BACKWARD | AVSEEK_FLAG_FRAME)) < 0) {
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
    //int64_t time = ConnectionsManager::getInstance(0).getCurrentTimeMonotonicMillis();
    VideoAnimation^ info = this;

    if (info->limitFps && info->nextFrame && info->nextFrame < info->prevFrame + info->prevDuration + info->limitedDuration) {
        info->nextFrame += info->limitedDuration;
        return 0;
    }

    int ret = 0;
    int got_frame = 0;
    int32_t triesCount = preview ? 50 : 6;
    //info->has_decoded_frames = false;
    while (!info->stopped && triesCount != 0) {
        if (info->pkt.size <= 0) {
            // av_read_frame expects a clean AVPacket. With FFmpeg 4.4 the old
            // orig_pkt shallow-copy trick can leave pkt.buf dangling after the
            // first decoded frame and crash on the next read.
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
            // Flush after EOF.
            av_packet_unref(&info->pkt);
            info->pkt.data = NULL;
            info->pkt.size = 0;
            info->pkt.stream_index = info->video_stream_idx;
            ret = decode_packet(info, &got_frame);
            if (ret < 0) {
                return 0;
            }
            if (!preview && got_frame == 0) {
                if (info->has_decoded_frames) {
                    info->nextFrame = 0;
                    av_packet_unref(&info->pkt);
                    if ((ret = av_seek_frame(info->fmt_ctx, info->video_stream_idx, 0, AVSEEK_FLAG_BACKWARD | AVSEEK_FLAG_FRAME)) < 0) {
                        return 0;
                    }
                    else {
                        avcodec_flush_buffers(info->video_dec_ctx);
                    }
                }
            }
        }
        if (ret < 0 || info->seeking) {
            return 0;
        }
        if (got_frame) {
            auto timestamp = (1000 * info->frame->best_effort_timestamp * av_q2d(info->video_stream->time_base));

            if (info->limitFps && timestamp < info->nextFrame) {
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
            if (info->frame->format > AV_PIX_FMT_NONE && info->frame->format < AV_PIX_FMT_NB &&
                outputWidth > 0 && outputHeight > 0 &&
                outputWidth <= std::numeric_limits<int32_t>::max() / 4 &&
                outputHeight <= std::numeric_limits<int32_t>::max()) {
                const size_t width = static_cast<size_t>(outputWidth);
                const size_t height = static_cast<size_t>(outputHeight);
                const size_t maxSize = std::numeric_limits<size_t>::max();
                if (width <= maxSize / 4 && height <= maxSize / (width * 4)) {
                    const size_t requiredBytes = width * height * 4;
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
                        // Frame format/size may change after decoder reconfigure.
                        // Avoid entering swscale for each frame when the conversion
                        // parameters are unchanged. Recreate on any shape change.
                        if (!info->sws_ctx ||
                            info->swsSourceWidth != info->frame->width ||
                            info->swsSourceHeight != info->frame->height ||
                            info->swsSourceFormat != info->frame->format ||
                            info->swsOutputWidth != static_cast<int>(outputWidth) ||
                            info->swsOutputHeight != static_cast<int>(outputHeight)) {
                            info->sws_ctx = sws_getCachedContext(
                                info->sws_ctx,
                                info->frame->width,
                                info->frame->height,
                                (AVPixelFormat)info->frame->format,
                                static_cast<int>(outputWidth),
                                static_cast<int>(outputHeight),
                                AV_PIX_FMT_RGBA,
                                SWS_BILINEAR,
                                NULL,
                                NULL,
                                NULL);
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
                            const int scaled = sws_scale(
                                info->sws_ctx,
                                info->frame->data,
                                info->frame->linesize,
                                0,
                                info->frame->height,
                                outputData,
                                outputLines);

                            if (scaled > 0) {
                                ComPtr<ABI::Microsoft::Graphics::Canvas::ICanvasBitmap> bitmapAbi;
                                auto unknown = reinterpret_cast<IUnknown*>(bitmap);
                                if (SUCCEEDED(unknown->QueryInterface(IID_PPV_ARGS(&bitmapAbi)))) {
                                    bitmapAbi->SetPixelBytes(static_cast<uint32_t>(requiredBytes), info->renderPixels);

                                    info->prevFrame = timestamp;
                                    info->prevDuration = (1000 * info->frame->pkt_duration * av_q2d(info->video_stream->time_base));
                                    info->nextFrame = timestamp + info->limitedDuration;

                                    info->has_decoded_frames = true;
                                    av_frame_unref(info->frame);
                                    return 1;
                                }
                            }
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
