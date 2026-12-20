#pragma once
#include "VoipVideoOutputSink.g.h"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

namespace winrt::Telegram::Native::Calls::implementation
{
    struct VoipVideoOutputSink : VoipVideoOutputSinkT<VoipVideoOutputSink>
    {
        VoipVideoOutputSink() = default;

        VoipVideoOutputSink(Windows::UI::Composition::Compositor const& compositor, Windows::UI::Composition::SpriteVisual const& visual, bool mirrored, bool uniformToFill);
        void Stop();
        bool IsMirrored();
        void IsMirrored(bool value);
        int32_t PixelWidth();
        int32_t PixelHeight();
        winrt::event_token FrameReceived(Windows::Foundation::TypedEventHandler<Telegram::Native::Calls::VoipVideoOutputSink, Telegram::Native::Calls::FrameReceivedEventArgs> const& handler);
        void FrameReceived(winrt::event_token const& token) noexcept;
    };
}
namespace winrt::Telegram::Native::Calls::factory_implementation
{
    struct VoipVideoOutputSink : VoipVideoOutputSinkT<VoipVideoOutputSink, implementation::VoipVideoOutputSink>
    {
    };
}
