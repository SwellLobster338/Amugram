#include "pch.h"
#include "VoipVideoCapture.h"
#if __has_include("VoipVideoCapture.g.cpp")
#include "VoipVideoCapture.g.cpp"
#endif

#include "VoipVideoOutputSink.h"

#include "StaticThreads.h"
#include <mutex>
#include "platform/uwp/UwpContext.h"
#if defined(_M_ARM)
#include "platform/tdesktop/VideoCameraCapturer.h"
#include "modules/video_capture/windows/video_capture_winrt.h"
#endif


namespace
{
    // Phase22.6u: keep the diagnostics probe installed permanently, but also
    // fan captured frames out to the local-preview renderer. Swapping the UI
    // sink must not replace the probe because camera-switch validation relies
    // on CapturedFrameCount continuing to advance.
    class W10mCaptureFrameProbe final : public rtc::VideoSinkInterface<webrtc::VideoFrame>
    {
    public:
        W10mCaptureFrameProbe(
            std::atomic<int32_t>* count,
            std::atomic<int32_t>* width,
            std::atomic<int32_t>* height)
            : m_count(count), m_width(width), m_height(height) {}

        void SetSecondary(std::shared_ptr<rtc::VideoSinkInterface<webrtc::VideoFrame>> sink)
        {
            std::lock_guard<std::mutex> guard(m_sinkMutex);
            m_secondary = std::move(sink);
        }

        void OnFrame(const webrtc::VideoFrame& frame) override
        {
            if (m_count)
            {
                m_count->fetch_add(1, std::memory_order_relaxed);
            }
            if (m_width)
            {
                m_width->store(frame.width(), std::memory_order_relaxed);
            }
            if (m_height)
            {
                m_height->store(frame.height(), std::memory_order_relaxed);
            }

            std::shared_ptr<rtc::VideoSinkInterface<webrtc::VideoFrame>> secondary;
            {
                std::lock_guard<std::mutex> guard(m_sinkMutex);
                secondary = m_secondary;
            }
            if (secondary)
            {
                secondary->OnFrame(frame);
            }
        }

    private:
        std::atomic<int32_t>* m_count;
        std::atomic<int32_t>* m_width;
        std::atomic<int32_t>* m_height;
        std::mutex m_sinkMutex;
        std::shared_ptr<rtc::VideoSinkInterface<webrtc::VideoFrame>> m_secondary;
    };
}

namespace winrt::Telegram::Native::Calls::implementation
{
    VoipVideoCapture::VoipVideoCapture(hstring id)
    {
        m_impl = tgcalls::VideoCaptureInterface::Create(
            tgcalls::StaticThreads::getThreads(),
            winrt::to_string(id));
#if defined(_M_ARM)
        m_frameProbe = std::make_shared<W10mCaptureFrameProbe>(
            &m_capturedFrameCount, &m_capturedWidth, &m_capturedHeight);
        m_impl->setOutput(m_frameProbe);
#endif
        m_impl->setOnFatalError([weakThis{ get_weak() }] {
            if (auto strongThis = weakThis.get())
            {
                strongThis->m_failed = true;
                strongThis->m_fatalErrorOccurred(*strongThis, nullptr);
            }
            });
    }

    void VoipVideoCapture::Stop()
    {
#if defined(_M_ARM)
        if (auto probe = std::dynamic_pointer_cast<W10mCaptureFrameProbe>(m_frameProbe))
        {
            probe->SetSecondary(nullptr);
        }
#endif
        if (m_impl)
        {
            m_impl->setOutput(nullptr);
        }
        m_frameProbe.reset();
        m_impl.reset();
        m_impl = nullptr;
    }

    void VoipVideoCapture::SwitchToDevice(hstring deviceId)
    {
        if (m_impl)
        {
            m_impl->switchToDevice(winrt::to_string(deviceId), false);
        }
    }

    void VoipVideoCapture::SetState(VoipVideoState state)
    {
        if (m_impl)
        {
            m_impl->setState((tgcalls::VideoState)state);
        }
    }

    void VoipVideoCapture::SetPreferredAspectRatio(float aspectRatio)
    {
        if (m_impl)
        {
            m_impl->setPreferredAspectRatio(aspectRatio);
        }
    }

    void VoipVideoCapture::SetRotation(int32_t degrees)
    {
#if defined(_M_ARM)
        tgcalls::SetW10mCameraRotation(degrees);
#else
        (void)degrees;
#endif
    }

    int32_t VoipVideoCapture::CapturedFrameCount() const
    {
        return m_capturedFrameCount.load(std::memory_order_relaxed);
    }

    int32_t VoipVideoCapture::CapturedWidth() const
    {
        return m_capturedWidth.load(std::memory_order_relaxed);
    }

    int32_t VoipVideoCapture::CapturedHeight() const
    {
        return m_capturedHeight.load(std::memory_order_relaxed);
    }

    void VoipVideoCapture::SetOutput(winrt::Telegram::Native::Calls::VoipVideoOutputSink sink)
    {
#if defined(_M_ARM)
        // On ARM32 the probe remains the primary tgcalls output and forwards to
        // the optional local-preview sink. This keeps frame counters stable.
        if (auto probe = std::dynamic_pointer_cast<W10mCaptureFrameProbe>(m_frameProbe))
        {
            if (sink != nullptr)
            {
                auto implementation = winrt::get_self<VoipVideoOutputSink>(sink);
                probe->SetSecondary(implementation->Sink());
            }
            else
            {
                probe->SetSecondary(nullptr);
            }
        }
#else
        if (m_impl)
        {
            if (sink != nullptr)
            {
                auto implementation = winrt::get_self<VoipVideoOutputSink>(sink);
                m_impl->setOutput(implementation->Sink());
            }
            else
            {
                m_impl->setOutput(nullptr);
            }
        }
#endif
    }

    bool VoipVideoCapture::FocusAt(float normalizedX, float normalizedY)
    {
#if defined(_M_ARM)
        if (tgcalls::FocusW10mLegacyCamera(normalizedX, normalizedY)) return true;
        return webrtc::videocapturemodule::SetWinRTCameraFocusPoint(
            normalizedX, normalizedY);
#else
        (void)normalizedX;
        (void)normalizedY;
        return false;
#endif
    }

    winrt::event_token VoipVideoCapture::FatalErrorOccurred(Windows::Foundation::TypedEventHandler<
        winrt::Telegram::Native::Calls::VoipCaptureBase,
        winrt::Windows::Foundation::IInspectable> const& value)
    {
        auto token = m_fatalErrorOccurred.add(value);

        if (m_failed)
        {
            m_fatalErrorOccurred(*this, nullptr);
        }

        return token;
    }

    void VoipVideoCapture::FatalErrorOccurred(winrt::event_token const& token)
    {
        m_fatalErrorOccurred.remove(token);
    }

} // namespace winrt::Telegram::Native::Calls::implementation
