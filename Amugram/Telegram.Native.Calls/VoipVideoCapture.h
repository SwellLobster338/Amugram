#pragma once

#include "VoipVideoCapture.g.h"
#include "VideoCaptureInterface.h"
#include <atomic>
#include "api/video/video_frame.h"
#include "api/video/video_source_interface.h"

namespace winrt::Telegram::Native::Calls::implementation
{
    struct VoipVideoCapture : VoipVideoCaptureT<VoipVideoCapture, winrt::Telegram::Native::Calls::VoipCaptureBase>
    {
        VoipVideoCapture(hstring id);
        void Stop();

        void SwitchToDevice(hstring deviceId);
        void SetState(VoipVideoState state);
        void SetPreferredAspectRatio(float aspectRatio);
        void SetRotation(int32_t degrees);
        int32_t CapturedFrameCount() const;
        int32_t CapturedWidth() const;
        int32_t CapturedHeight() const;
        void SetOutput(winrt::Telegram::Native::Calls::VoipVideoOutputSink sink);
        bool FocusAt(float normalizedX, float normalizedY);

        std::shared_ptr<tgcalls::VideoCaptureInterface> m_impl = nullptr;

        winrt::event_token FatalErrorOccurred(Windows::Foundation::TypedEventHandler<
            winrt::Telegram::Native::Calls::VoipCaptureBase,
            winrt::Windows::Foundation::IInspectable> const& value);
        void FatalErrorOccurred(winrt::event_token const& token);

    private:
        std::atomic<int32_t> m_capturedFrameCount{ 0 };
        std::atomic<int32_t> m_capturedWidth{ 0 };
        std::atomic<int32_t> m_capturedHeight{ 0 };
        std::shared_ptr<rtc::VideoSinkInterface<webrtc::VideoFrame>> m_frameProbe;
        bool m_failed{ false };
        winrt::event<Windows::Foundation::TypedEventHandler<
            winrt::Telegram::Native::Calls::VoipCaptureBase,
            winrt::Windows::Foundation::IInspectable>> m_fatalErrorOccurred;
    };
} // namespace winrt::Telegram::Native::Calls::implementation

namespace winrt::Telegram::Native::Calls::factory_implementation
{
    struct VoipVideoCapture : VoipVideoCaptureT<VoipVideoCapture, implementation::VoipVideoCapture>
    {
    };
} // namespace winrt::Telegram::Native::Calls::factory_implementation
