#include "DesktopInterface.h"

// Phase 19.0g:
// The factory headers intentionally forward-declare VideoEncoder/VideoDecoder.
// Our audio-only empty factories return std::unique_ptr<T>, and MSVC needs the
// complete types when instantiating std::default_delete<T>.
#include "api/video_codecs/video_encoder.h"
#include "api/video_codecs/video_decoder.h"

namespace tgcalls {
namespace {

class EmptyVideoEncoderFactory final : public webrtc::VideoEncoderFactory {
public:
    std::vector<webrtc::SdpVideoFormat> GetSupportedFormats() const override { return {}; }
    std::vector<webrtc::SdpVideoFormat> GetImplementations() const override { return {}; }
    std::unique_ptr<webrtc::VideoEncoder> CreateVideoEncoder(const webrtc::SdpVideoFormat&) override { return nullptr; }
    std::unique_ptr<EncoderSelectorInterface> GetEncoderSelector() const override { return nullptr; }
};

class EmptyVideoDecoderFactory final : public webrtc::VideoDecoderFactory {
public:
    std::vector<webrtc::SdpVideoFormat> GetSupportedFormats() const override { return {}; }
    std::unique_ptr<webrtc::VideoDecoder> CreateVideoDecoder(const webrtc::SdpVideoFormat&) override { return nullptr; }
};

} // namespace

std::unique_ptr<webrtc::VideoEncoderFactory> DesktopInterface::makeVideoEncoderFactory(bool, bool) {
    return std::make_unique<EmptyVideoEncoderFactory>();
}
std::unique_ptr<webrtc::VideoDecoderFactory> DesktopInterface::makeVideoDecoderFactory() {
    return std::make_unique<EmptyVideoDecoderFactory>();
}
rtc::scoped_refptr<webrtc::VideoTrackSourceInterface> DesktopInterface::makeVideoSource(rtc::Thread*, rtc::Thread*) {
    return nullptr;
}
bool DesktopInterface::supportsEncoding(const std::string&) { return false; }
void DesktopInterface::adaptVideoSource(rtc::scoped_refptr<webrtc::VideoTrackSourceInterface>, int, int, int) {}
std::unique_ptr<VideoCapturerInterface> DesktopInterface::makeVideoCapturer(
    rtc::scoped_refptr<webrtc::VideoTrackSourceInterface>, std::string,
    std::function<void(VideoState)>, std::function<void(PlatformCaptureInfo)>,
    std::shared_ptr<PlatformContext>, std::pair<int,int>& outResolution) {
    outResolution = {0,0};
    return nullptr;
}
std::unique_ptr<PlatformInterface> CreatePlatformInterface() { return std::make_unique<DesktopInterface>(); }

} // namespace tgcalls
