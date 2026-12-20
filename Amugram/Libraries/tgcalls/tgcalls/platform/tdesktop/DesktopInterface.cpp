#include "DesktopInterface.h"

#include "platform/tdesktop/VideoCapturerInterfaceImpl.h"
#include "platform/tdesktop/VideoCapturerTrackSource.h"

#include "api/video_codecs/builtin_video_encoder_factory.h"
#include "api/video_codecs/builtin_video_decoder_factory.h"
#include "pc/video_track_source_proxy.h"

#if TGCALLS_UWP_DESKTOP
#include "modules/video_coding/codecs/h264/win/h264_mf_factory.h"
#endif

namespace tgcalls {

std::unique_ptr<webrtc::VideoEncoderFactory> DesktopInterface::makeVideoEncoderFactory(bool preferHardwareEncoding, bool isScreencast) {
#if defined(TGCALLS_W10M_CAMERA_ONLY)
    // The optimized ARM32 WebRTC archive used by this project intentionally does
    // not carry the libvpx VP8/VP9 implementations required by
    // CreateBuiltinVideoEncoderFactory(). Pulling that factory therefore links
    // internal_encoder_factory.obj and fails with unresolved VP8/VP9 symbols.
    // Keep the W10M bring-up on the UWP Media Foundation H.264 factory while
    // retaining the Phase22.6b real-device, 640x480/15fps and single-layer fixes.
    return std::make_unique<webrtc::H264MFEncoderFactory>();
#elif TGCALLS_UWP_DESKTOP
	return std::make_unique<webrtc::H264MFEncoderFactory>();
#else
	return webrtc::CreateBuiltinVideoEncoderFactory();
#endif
}

std::unique_ptr<webrtc::VideoDecoderFactory> DesktopInterface::makeVideoDecoderFactory() {
#if defined(TGCALLS_W10M_CAMERA_ONLY)
    // Be explicit for ARM32 as well: never instantiate the built-in VP8/VP9
    // decoder factory from the optimized archive. Incoming video rendering is
    // still intentionally disabled at this phase, but the peer connection needs
    // a codec factory during setup.
    return std::make_unique<webrtc::H264MFDecoderFactory>();
#elif TGCALLS_UWP_DESKTOP
	return std::make_unique<webrtc::H264MFDecoderFactory>();
#else
	return webrtc::CreateBuiltinVideoDecoderFactory();
#endif
}

rtc::scoped_refptr<webrtc::VideoTrackSourceInterface> DesktopInterface::makeVideoSource(rtc::Thread *signalingThread, rtc::Thread *workerThread) {
	const auto videoTrackSource = rtc::scoped_refptr<VideoCapturerTrackSource>(
		new rtc::RefCountedObject<VideoCapturerTrackSource>());
	return videoTrackSource
		? webrtc::VideoTrackSourceProxy::Create(signalingThread, workerThread, videoTrackSource)
		: nullptr;
}

bool DesktopInterface::supportsEncoding(const std::string &codecName) {
#if defined(TGCALLS_W10M_CAMERA_ONLY)
    // Match the actual ARM32 encoder factory. Advertising VP8 here while the
    // W10M build only has MF H.264 can make group-call negotiation select a
    // codec that cannot be instantiated.
    return codecName == cricket::kH264CodecName;
#else
	return (codecName == cricket::kH264CodecName)
		|| (codecName == cricket::kVp8CodecName);
#endif
}

void DesktopInterface::adaptVideoSource(rtc::scoped_refptr<webrtc::VideoTrackSourceInterface> videoSource, int width, int height, int fps) {
}

std::unique_ptr<VideoCapturerInterface> DesktopInterface::makeVideoCapturer(rtc::scoped_refptr<webrtc::VideoTrackSourceInterface> source, std::string deviceId, std::function<void(VideoState)> stateUpdated, std::function<void(PlatformCaptureInfo)> captureInfoUpdated, std::shared_ptr<PlatformContext> platformContext, std::pair<int, int> &outResolution) {
	return std::make_unique<VideoCapturerInterfaceImpl>(source, deviceId, stateUpdated, platformContext, outResolution);
}

std::unique_ptr<PlatformInterface> CreatePlatformInterface() {
	return std::make_unique<DesktopInterface>();
}

} // namespace tgcalls
