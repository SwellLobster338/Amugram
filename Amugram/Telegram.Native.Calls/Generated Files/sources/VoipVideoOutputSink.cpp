#include "pch.h"
#include "VoipVideoOutputSink.h"
#include "VoipVideoOutputSink.g.cpp"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

namespace winrt::Telegram::Native::Calls::implementation
{
    VoipVideoOutputSink::VoipVideoOutputSink(Windows::UI::Composition::Compositor const& compositor, Windows::UI::Composition::SpriteVisual const& visual, bool mirrored, bool uniformToFill)
    {
        throw hresult_not_implemented();
    }
    void VoipVideoOutputSink::Stop()
    {
        throw hresult_not_implemented();
    }
    bool VoipVideoOutputSink::IsMirrored()
    {
        throw hresult_not_implemented();
    }
    void VoipVideoOutputSink::IsMirrored(bool value)
    {
        throw hresult_not_implemented();
    }
    int32_t VoipVideoOutputSink::PixelWidth()
    {
        throw hresult_not_implemented();
    }
    int32_t VoipVideoOutputSink::PixelHeight()
    {
        throw hresult_not_implemented();
    }
    winrt::event_token VoipVideoOutputSink::FrameReceived(Windows::Foundation::TypedEventHandler<Telegram::Native::Calls::VoipVideoOutputSink, Telegram::Native::Calls::FrameReceivedEventArgs> const& handler)
    {
        throw hresult_not_implemented();
    }
    void VoipVideoOutputSink::FrameReceived(winrt::event_token const& token) noexcept
    {
        throw hresult_not_implemented();
    }
}
