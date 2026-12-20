// Phase22.6d - ARM32/W10M compatibility shims for the optimized WebRTC archive.
//
// The Release ARM32 webrtc.lib used by this project contains
// internal_encoder_factory.obj / internal_decoder_factory.obj, but the archive
// intentionally does not contain the libvpx VP8/VP9 codec implementations those
// factory objects reference. Enabling group-video makes WebRTC pull those factory
// objects into Telegram.Native.Calls even though the W10M path itself advertises
// and instantiates Media Foundation H.264 only.
//
// These definitions satisfy ONLY the unreachable VP8/VP9 fallback symbols. They
// deliberately return no software codec. H.264 still comes from
// H264MFEncoderFactory/H264MFDecoderFactory in DesktopInterface.cpp.
//
// Keep this file ARM32-only. Do not use it for desktop/non-ARM builds.

#if defined(TGCALLS_W10M_CAMERA_ONLY)

#include <memory>
#include <vector>

#include "api/video_codecs/scalability_mode.h"
#include "api/video_codecs/sdp_video_format.h"
#include "api/video_codecs/video_decoder.h"
#include "api/video_codecs/video_encoder.h"

namespace cricket {
struct Codec;
}

namespace webrtc {

// Minimal declarations intentionally mirror only the static members referenced
// by WebRTC's internal codec factory objects. No VP8/VP9 object is ever created.
class VP8Encoder {
public:
    static std::unique_ptr<VideoEncoder> Create();
};

class VP8Decoder {
public:
    static std::unique_ptr<VideoDecoder> Create();
};

class VP9Encoder {
public:
    static std::unique_ptr<VP9Encoder> Create(const cricket::Codec& codec);
    static bool SupportsScalabilityMode(ScalabilityMode mode);
};

class VP9Decoder {
public:
    static std::unique_ptr<VP9Decoder> Create();
};

std::unique_ptr<VideoEncoder> VP8Encoder::Create() {
    return nullptr;
}

std::unique_ptr<VideoDecoder> VP8Decoder::Create() {
    return nullptr;
}

std::unique_ptr<VP9Encoder> VP9Encoder::Create(const cricket::Codec&) {
    return nullptr;
}

bool VP9Encoder::SupportsScalabilityMode(ScalabilityMode) {
    return false;
}

std::unique_ptr<VP9Decoder> VP9Decoder::Create() {
    return nullptr;
}

std::vector<SdpVideoFormat> SupportedVP9Codecs(bool) {
    return {};
}

std::vector<SdpVideoFormat> SupportedVP9DecoderCodecs() {
    return {};
}

} // namespace webrtc

#endif // TGCALLS_W10M_CAMERA_ONLY
