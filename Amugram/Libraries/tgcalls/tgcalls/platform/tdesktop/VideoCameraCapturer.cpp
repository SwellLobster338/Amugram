#include "VideoCameraCapturer.h"
#include "../../../../../Telegram.Native.Calls/pch.h"
#include "LegacyPreview.h"

#include "api/video/i420_buffer.h"
#include "api/video/video_frame_buffer.h"
#include "api/video/video_rotation.h"
#include "modules/video_capture/video_capture_factory.h"
#include "rtc_base/checks.h"
#include "rtc_base/logging.h"

#ifdef WEBRTC_LINUX // Breaks compilation on MSVC because of ERROR define.
#include <modules/video_capture/video_capture_options.h>
#endif // WEBRTC_LINUX

#include <stdint.h>
#include <memory>
#include <algorithm>
#include <atomic>
#if defined(TGCALLS_W10M_CAMERA_ONLY)
#include <windows.h>
#endif

namespace tgcalls {

#if defined(TGCALLS_W10M_CAMERA_ONLY)
namespace {
std::atomic<int> gW10mCameraRotationDegrees{90};
}

void SetW10mCameraRotation(int degrees) {
    degrees %= 360;
    if (degrees < 0) {
        degrees += 360;
    }
    if (degrees != 0 && degrees != 90 && degrees != 180 && degrees != 270) {
        degrees = 0;
    }
    gW10mCameraRotationDegrees.store(degrees, std::memory_order_relaxed);
}
#endif

namespace {

#if defined(TGCALLS_W10M_CAMERA_ONLY)
std::wstring W10mUtf8ToWide(const std::string &value) {
    if (value.empty()) {
        return std::wstring();
    }
    const auto required = MultiByteToWideChar(
        CP_UTF8, 0, value.c_str(), -1, nullptr, 0);
    if (required <= 1) {
        return std::wstring();
    }
    std::vector<wchar_t> buffer(static_cast<size_t>(required));
    if (!MultiByteToWideChar(
            CP_UTF8, 0, value.c_str(), -1, buffer.data(), required)) {
        return std::wstring();
    }
    return std::wstring(buffer.data());
}

// Phase22.6j: prefer 720p/30 on Lumia. If the device rejects that exact
// native mode, create() falls back to VGA/30 without reopening MediaCapture.
constexpr auto kPreferredWidth = 1280;
constexpr auto kPreferredHeight = 720;
constexpr auto kPreferredFps = 30;
#else
constexpr auto kPreferredWidth = 1280;
constexpr auto kPreferredHeight = 720;
constexpr auto kPreferredFps = 30;
#endif

#ifdef WEBRTC_LINUX
[[nodiscard]] webrtc::VideoCaptureOptions GetVideoCaptureOptions() {
	auto result = webrtc::VideoCaptureOptions();
	result.set_allow_v4l2(true);
#ifdef WEBRTC_USE_PIPEWIRE
	//result.set_allow_pipewire(true);
	// This requires a call to result.Init(callback)
	// and waiting for the callback to finish.
#endif
	return result;
}
#endif

} // namespace

VideoCameraCapturer::VideoCameraCapturer(
	std::shared_ptr<rtc::VideoSinkInterface<webrtc::VideoFrame>> sink)
: _sink(sink) {
}

VideoCameraCapturer::~VideoCameraCapturer() {
	destroy();
}

void VideoCameraCapturer::create() {
	_failed = false;

#if defined(TGCALLS_W10M_CAMERA_ONLY)
	// IMPORTANT: do not call GetBestMatchedCapability on the W10M bring-up path.
	// The UWP DeviceInfo implementation opens a temporary MediaCapture while
	// probing formats. In the WebRTC fork used by this port that probe requests
	// AudioAndVideo and, on failure, can leave the camera open. That is especially
	// hostile while a group call already owns the microphone. Start with the exact
	// DeviceInformation.Id supplied by managed code and let VideoCaptureWinRT own
	// the first/only real MediaCapture instance.
	if (!_requestedDeviceId.empty() && _requestedDeviceId != "default") {
		if (create(nullptr, _requestedDeviceId)) {
			return;
		}
        failed(); return; // Never silently select the other sensor after an explicit camera request.
	}
#endif

#ifdef WEBRTC_LINUX
	auto options = GetVideoCaptureOptions();
	const auto info = std::unique_ptr<
		webrtc::VideoCaptureModule::DeviceInfo
	>(webrtc::VideoCaptureFactory::CreateDeviceInfo(&options));
#else // WEBRTC_LINUX
	const auto info = std::unique_ptr<
		webrtc::VideoCaptureModule::DeviceInfo
	>(webrtc::VideoCaptureFactory::CreateDeviceInfo());
#endif // WEBRTC_LINUX

	if (!info) {
		failed();
		return;
	}
	const auto count = info->NumberOfDevices();
	if (count <= 0) {
		failed();
		return;
	}
	const auto getId = [&](int index) {
		constexpr auto kLengthLimit = 256;
		char name[kLengthLimit] = { 0 };
		char id[kLengthLimit] = { 0 };
		return (info->GetDeviceName(index, name, kLengthLimit, id, kLengthLimit) == 0)
			? std::string(id)
			: std::string();
	};
	auto preferredId = std::string();
	for (auto i = 0; i != count; ++i) {
		const auto id = getId(i);
		if ((_requestedDeviceId == id)
			|| (preferredId.empty()
				&& (_requestedDeviceId.empty() || _requestedDeviceId == "default"))) {
			preferredId = id;
		}
	}
	if (!preferredId.empty() && create(info.get(), preferredId)) {
		return;
	}
	for (auto i = 0; i != count; ++i) {
		const auto id = getId(i);
		if (!id.empty() && id != preferredId && create(info.get(), id)) {
			return;
		}
	}
	failed();
}

void VideoCameraCapturer::failed() {
	_failed = true;
	if (_error) {
		_error();
	}
}

bool VideoCameraCapturer::create(
		webrtc::VideoCaptureModule::DeviceInfo *info,
		const std::string &deviceId) {
	const auto deviceString = deviceId.c_str();
#ifdef WEBRTC_LINUX
	auto options = GetVideoCaptureOptions();
	_module = webrtc::VideoCaptureFactory::Create(&options, deviceString);
#else // WEBRTC_LINUX
	_module = webrtc::VideoCaptureFactory::Create(deviceString);
#endif // WEBRTC_LINUX

	if (!_module) {
		RTC_LOG(LS_ERROR)
			<< "Failed to create VideoCameraCapturer '" << deviceId << "'.";
		return false;
	}
	_module->RegisterCaptureDataCallback(this);

	auto requested = webrtc::VideoCaptureCapability();
#if defined(TGCALLS_W10M_CAMERA_ONLY)
	// Skip DeviceInfo::GetBestMatchedCapability entirely on W10M. It opens a
	// temporary MediaCapture and can collide with the active group-call audio
	// session. Lumia cameras often expose their useful HD mode as MJPEG while
	// the conservative uncompressed path tops out at VGA. Try HD MJPEG first,
	// then HD NV12, then the known-working VGA NV12 fallback. The WinRT backend
	// delivers decoded frames to WebRTC; H.264 encoding still happens downstream.
	const auto deviceProfileId = W10mUtf8ToWide(deviceId);
	auto tryStart = [&](int width, int height, int fps, webrtc::VideoType type) {
		webrtc::VideoCaptureCapability candidate;
		candidate.width = width;
		candidate.height = height;
		candidate.maxFPS = fps;
		candidate.videoType = type;
		// WinRTC does NOT use VideoCaptureWinRT::_deviceUniqueId when opening
		// MediaCapture. StartCapture() reads capability.profile_id instead.
		// Leaving this empty made every reopen select the default camera, which
		// is why the front/back button appeared to work but never changed sensor.
		candidate.profile_id = deviceProfileId;
		if (_module->StartCapture(candidate) == 0) {
			_capability = candidate;
			RTC_LOG(LS_INFO)
				<< "W10M camera started device='" << deviceId << "' "
				<< width << "x" << height << "@" << fps
				<< " type=" << static_cast<int>(type);
			return true;
		}
		_module->StopCapture();
		return false;
	};

	// Prefer uncompressed NV12: MediaFrameReader delivers this directly to the
	// two-plane WinRTC path, avoiding MJPEG decode work on the Snapdragon. Keep
	// intermediate 16:9 modes before the VGA fallback for Lumia drivers whose
	// exact mode table does not expose 1280x720.
	if (!tryStart(1280, 720, 30, webrtc::VideoType::kNV12)
		&& !tryStart(1280, 720, 24, webrtc::VideoType::kNV12)
		&& !tryStart(960, 540, 30, webrtc::VideoType::kNV12)
		&& !tryStart(848, 480, 30, webrtc::VideoType::kNV12)
		&& !tryStart(1280, 720, 30, webrtc::VideoType::kMJPEG)
		&& !tryStart(640, 480, 30, webrtc::VideoType::kNV12)) {
		RTC_LOG(LS_ERROR)
			<< "Failed to start W10M VideoCameraCapturer '" << deviceId
			<< "' in all HD/SD camera modes";
        destroy();
        if (StartLegacy(this, deviceProfileId, [this](const webrtc::VideoFrame& frame) { OnFrame(frame); })) {
            _capability.width=640; _capability.height=480; _capability.maxFPS=30;
            _dimensions=std::make_pair(640,480); return true;
        }
        return false;
    }
#else
    requested.videoType = webrtc::VideoType::kI420;
	requested.width = kPreferredWidth;
	requested.height = kPreferredHeight;
	requested.maxFPS = kPreferredFps;
	const auto matchResult = info->GetBestMatchedCapability(
		_module->CurrentDeviceName(),
		requested,
		_capability);
	if (matchResult != 0 || !_capability.width || !_capability.height || !_capability.maxFPS) {
		_capability.width = kPreferredWidth;
		_capability.height = kPreferredHeight;
		_capability.maxFPS = kPreferredFps;
	}
#ifndef WEBRTC_WIN
	_capability.videoType = webrtc::VideoType::kI420;
#endif // WEBRTC_WIN
#endif
#if !defined(TGCALLS_W10M_CAMERA_ONLY)
	if (_module->StartCapture(_capability) != 0) {
		RTC_LOG(LS_ERROR)
			<< "Failed to start VideoCameraCapturer '" << deviceId
			<< "' " << _capability.width << "x" << _capability.height
			<< "@" << _capability.maxFPS;
		destroy();
		return false;
	}
#endif
	_dimensions = std::make_pair(_capability.width, _capability.height);
	return true;
}

void VideoCameraCapturer::setState(VideoState state) {
	if (_state == state) {
		return;
	}
	_state = state;
	if (_state == VideoState::Active) {
		create();
	} else {
		destroy();
	}
}

void VideoCameraCapturer::setDeviceId(std::string deviceId) {
	if (_requestedDeviceId == deviceId) {
		return;
	}
	destroy();
	_requestedDeviceId = deviceId;
	if (_state == VideoState::Active) {
		create();
	}
}

void VideoCameraCapturer::setPreferredCaptureAspectRatio(float aspectRatio) {
	_aspectRatio = aspectRatio;
}

void VideoCameraCapturer::setOnFatalError(std::function<void()> error) {
	_error = std::move(error);
	if (_failed && _error) {
		_error();
	}
}

std::pair<int, int> VideoCameraCapturer::resolution() const {
	return _dimensions;
}

void VideoCameraCapturer::destroy() {
    StopLegacy(this);
	_failed = false;
	if (!_module) {
		return;
	}

	_module->StopCapture();
	_module->DeRegisterCaptureDataCallback();
	_module = nullptr;
}

void VideoCameraCapturer::OnFrame(const webrtc::VideoFrame &frame) {
	if (_state != VideoState::Active) {
		return;
	}

#if defined(TGCALLS_W10M_CAMERA_ONLY)
	const auto degrees = gW10mCameraRotationDegrees.load(std::memory_order_relaxed);
	auto rotation = webrtc::kVideoRotation_0;
	switch (degrees) {
	case 90: rotation = webrtc::kVideoRotation_90; break;
	case 180: rotation = webrtc::kVideoRotation_180; break;
	case 270: rotation = webrtc::kVideoRotation_270; break;
	default: break;
	}

	auto sendFrame = [&](rtc::scoped_refptr<webrtc::VideoFrameBuffer> buffer,
		const webrtc::VideoFrame *source) {
		auto builder = webrtc::VideoFrame::Builder()
			.set_video_frame_buffer(buffer)
			.set_rotation(rotation)
			.set_timestamp_us(source->timestamp_us())
			.set_id(source->id());
		// Do not forward UpdateRect on W10M when rotation metadata is forced:
		// the rect is expressed in the raw sensor coordinate space. Full-frame
		// updates are cheap enough here and avoid mismatched rotated regions.
		_sink->OnFrame(builder.build());
	};

	if (_aspectRatio <= 0.001) {
		sendFrame(frame.video_frame_buffer(), &frame);
		return;
	}
#else
	if (_aspectRatio <= 0.001) {
		_sink->OnFrame(frame);
		return;
	}
#endif
	const auto originalWidth = frame.width();
	const auto originalHeight = frame.height();
	auto width = (originalWidth > _aspectRatio * originalHeight)
		? int(std::round(_aspectRatio * originalHeight))
		: originalWidth;
	auto height = (originalWidth > _aspectRatio * originalHeight)
		? originalHeight
		: int(std::round(originalHeight / _aspectRatio));
	if ((width >= originalWidth && height >= originalHeight) || !width || !height) {
		_sink->OnFrame(frame);
		return;
	}

	width &= ~int(1);
	height &= ~int(1);
	const auto left = (originalWidth - width) / 2;
	const auto top = (originalHeight - height) / 2;
	rtc::scoped_refptr<webrtc::I420Buffer> croppedBuffer =
		webrtc::I420Buffer::Create(width, height);
	croppedBuffer->CropAndScaleFrom(
		*frame.video_frame_buffer()->ToI420(),
		left,
		top,
		width,
		height);
	webrtc::VideoFrame::Builder croppedBuilder =
		webrtc::VideoFrame::Builder()
		.set_video_frame_buffer(croppedBuffer)
#if defined(TGCALLS_W10M_CAMERA_ONLY)
		.set_rotation(rotation)
#else
		.set_rotation(webrtc::kVideoRotation_0)
#endif
		.set_timestamp_us(frame.timestamp_us())
		.set_id(frame.id());
#if !defined(TGCALLS_W10M_CAMERA_ONLY)
	if (frame.has_update_rect()) {
		croppedBuilder.set_update_rect(frame.update_rect().ScaleWithFrame(
			frame.width(),
			frame.height(),
			left,
			top,
			width,
			height,
			width,
			height));
	}
#endif
	_sink->OnFrame(croppedBuilder.build());
}

}  // namespace tgcalls
