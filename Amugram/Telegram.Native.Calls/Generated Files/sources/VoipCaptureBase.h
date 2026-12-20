#pragma once
#include "VoipCaptureBase.g.h"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

namespace winrt::Telegram::Native::Calls::implementation
{
    struct VoipCaptureBase : VoipCaptureBaseT<VoipCaptureBase>
    {
        VoipCaptureBase() = default;

        void SetState(Telegram::Native::Calls::VoipVideoState const& state);
        void Stop();
        winrt::event_token FatalErrorOccurred(Windows::Foundation::TypedEventHandler<Telegram::Native::Calls::VoipCaptureBase, Windows::Foundation::IInspectable> const& handler);
        void FatalErrorOccurred(winrt::event_token const& token) noexcept;
    };
}
