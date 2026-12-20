// Camera Lab only. Legacy VideoPreview path for W10M drivers with no FrameSources.
#pragma once
#include <windows.media.capture.h>
#include <windows.media.h>
#include <mfapi.h>
#include <mfidl.h>
#include <mferror.h>
#include <wrl.h>
#include <winrt/Windows.Media.Capture.h>
#include <winrt/Windows.Media.MediaProperties.h>
#include "modules/video_capture/windows/help_functions_winrt.h"
#include "third_party/libyuv/include/libyuv.h"
#include "api/video/i420_buffer.h"
#include "rtc_base/time_utils.h"
#include <mutex>
#include <map>
#include <algorithm>
#include <winrt/Windows.Media.Devices.h>
#include "LabNV12Layout.h"
using Microsoft::WRL::ComPtr;
using Microsoft::WRL::RuntimeClass;
using Microsoft::WRL::RuntimeClassFlags;
using Microsoft::WRL::ClassicCom;
using Microsoft::WRL::WinRtClassicComMix;

#include "LabSink.h"
namespace {
winrt::fire_and_forget RunLegacyFocus(winrt::Windows::Media::Capture::MediaCapture capture,
    float x, float y, bool tap) {
    try {
        using namespace winrt::Windows::Media::Devices;
        auto controller=capture.VideoDeviceController();
        auto focus=controller.FocusControl();
        if(!focus || !focus.Supported()) co_return;
        try {
            FocusSettings settings;
            auto modes=focus.SupportedFocusModes();
            auto wanted=tap ? FocusMode::Single : FocusMode::Continuous;
            uint32_t modeIndex=0;
            if(!modes.IndexOf(wanted,modeIndex)) wanted=FocusMode::Auto;
            if(modes.IndexOf(wanted,modeIndex)) {
                settings.Mode(wanted);
                settings.AutoFocusRange(AutoFocusRange::FullRange);
                focus.Configure(settings);
            }
        } catch(...) { /* Old drivers may accept FocusAsync but reject explicit settings. */ }
        if(tap) {
            auto regions=controller.RegionsOfInterestControl();
            if(regions && regions.AutoFocusSupported() && regions.MaxRegions()>0) {
                try {
                    RegionOfInterest region;
                    const float side=0.18f;
                    region.Bounds(winrt::Windows::Foundation::Rect{
                        std::clamp(x-side/2,0.0f,1.0f-side),std::clamp(y-side/2,0.0f,1.0f-side),side,side});
                    region.BoundsNormalized(true); region.AutoFocusEnabled(true);
                    region.AutoExposureEnabled(false); region.AutoWhiteBalanceEnabled(false);
                    region.Type(RegionOfInterestType::Unknown); region.Weight(100);
                    auto list=winrt::single_threaded_vector<RegionOfInterest>(); list.Append(region);
                    co_await regions.SetRegionsAsync(list,true);
                } catch(...) { /* Refocus even if normalized ROI is unsupported. */ }
            }
        }
        co_await focus.FocusAsync();
        RTC_LOG(LS_INFO) << "W10M legacy focus completed tap=" << tap;
    } catch(const winrt::hresult_error& error) {
        RTC_LOG(LS_WARNING) << "W10M legacy focus failed HRESULT=" << static_cast<uint32_t>(error.code());
    } catch(...) { RTC_LOG(LS_WARNING) << "W10M legacy focus failed"; }
}


class LegacyPreview {
public:
    winrt::Windows::Media::Capture::MediaCapture capture{nullptr};
    ComPtr<LabSink> sink;
    bool preview=false;
    ~LegacyPreview() { Stop(); }
    bool Start(const std::wstring& device,std::function<void(const webrtc::VideoFrame&)> callback) {
        const char* stage="initialize";
        try {
            using namespace winrt::Windows::Media::Capture;
            using namespace winrt::Windows::Media::MediaProperties;
            MediaCaptureInitializationSettings settings;
            settings.VideoDeviceId(device); settings.StreamingCaptureMode(StreamingCaptureMode::Video);
            ComPtr<ABI::Windows::Media::Capture::IMediaCapture> abi;
            winrt::check_hresult(webrtc::videocapturemodule::GetMediaCaptureWithInitSettings(
                reinterpret_cast<ABI::Windows::Media::Capture::IMediaCaptureInitializationSettings*>(winrt::get_abi(settings)),
                &abi));
            capture=MediaCapture(abi.Detach(),winrt::take_ownership_from_abi);
            stage="custom sink";
            sink=Microsoft::WRL::Make<LabSink>();
            winrt::check_hresult(sink->Init(std::move(callback)));
            MediaEncodingProfile profile;
            auto video=VideoEncodingProperties::CreateUncompressed(MediaEncodingSubtypes::Nv12(),640,480);
            video.Width(640); video.Height(480);
            video.FrameRate().Numerator(30); video.FrameRate().Denominator(1);
            video.PixelAspectRatio().Numerator(1); video.PixelAspectRatio().Denominator(1);
            profile.Video(video);
            stage="start preview";
            ComPtr<ABI::Windows::Media::IMediaExtension> abiExtension;
            winrt::check_hresult(sink.As(&abiExtension));
            auto extension=winrt::Windows::Media::IMediaExtension(abiExtension.Detach(),winrt::take_ownership_from_abi);
            auto action=capture.StartPreviewToCustomSinkAsync(profile,extension);
            const auto startHr=webrtc::videocapturemodule::WaitForAsyncAction(
                reinterpret_cast<ABI::Windows::Foundation::IAsyncAction*>(winrt::get_abi(action)),5000);
            if(FAILED(startHr)) { action.Cancel(); winrt::check_hresult(startHr); }
            preview=true;
            RunLegacyFocus(capture,0.5f,0.5f,false);
            RTC_LOG(LS_INFO) << "CameraLab legacy preview started NV12 640x480@30; awaiting frames";
            return true;
        } catch(const winrt::hresult_error& error) {
            RTC_LOG(LS_ERROR) << "CameraLab legacy stage=" << stage << " HRESULT=" << static_cast<uint32_t>(error.code());
        } catch(...) {
            RTC_LOG(LS_ERROR) << "CameraLab legacy unexpected error stage=" << stage;
        }
        Stop(); return false;
    }
    void Stop() {
        if(sink && sink->stream) sink->stream->Detach(); // Wait for in-flight callback before owner can die.
        if(capture) {
            try {
                if(preview) {
                    auto action=capture.StopPreviewAsync();
                    auto hr=webrtc::videocapturemodule::WaitForAsyncAction(
                        reinterpret_cast<ABI::Windows::Foundation::IAsyncAction*>(winrt::get_abi(action)),5000);
                    if(FAILED(hr)) RTC_LOG(LS_ERROR) << "CameraLab stop preview HRESULT=" << static_cast<uint32_t>(hr);
                }
                capture.Close();
            } catch(...) { RTC_LOG(LS_ERROR) << "CameraLab close capture failed"; }
            capture=nullptr;
        }
        preview=false;
        if(sink) { sink->Shutdown(); sink.Reset(); }
    }
};
std::map<const void*,std::unique_ptr<LegacyPreview>> labCaptures;
std::mutex labCapturesGuard;
void StopLegacy(const void* owner) {
    std::unique_ptr<LegacyPreview> capture;
    { std::lock_guard<std::mutex> lock(labCapturesGuard);
      auto i=labCaptures.find(owner);
      if(i!=labCaptures.end()) { capture=std::move(i->second); labCaptures.erase(i); } }
    // No registry lock while waiting for camera shutdown / in-flight frames.
    if(capture) capture->Stop();
}
bool StartLegacy(const void* owner,const std::wstring& device,
    std::function<void(const webrtc::VideoFrame&)> callback) {
    auto capture=std::make_unique<LegacyPreview>();
    if(!capture->Start(device,std::move(callback))) return false;
    std::lock_guard<std::mutex> lock(labCapturesGuard);
    labCaptures.emplace(owner,std::move(capture)); return true;
}
} // namespace


namespace tgcalls {
bool FocusW10mLegacyCamera(float x,float y) {
    winrt::Windows::Media::Capture::MediaCapture capture{nullptr};
    { std::lock_guard<std::mutex> lock(labCapturesGuard);
      if(labCaptures.empty()) return false;
      capture=labCaptures.begin()->second->capture; }
    try {
        if(!capture || !capture.VideoDeviceController().FocusControl().Supported()) return false;
        RunLegacyFocus(capture,std::clamp(x,0.0f,1.0f),std::clamp(y,0.0f,1.0f),true);
        return true;
    } catch(...) { return false; }
}
}
