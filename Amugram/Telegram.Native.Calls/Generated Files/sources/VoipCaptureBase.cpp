#include "pch.h"
#include "VoipCaptureBase.h"
#include "VoipCaptureBase.g.cpp"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

namespace winrt::Telegram::Native::Calls::implementation
{
    void VoipCaptureBase::SetState(Telegram::Native::Calls::VoipVideoState const& state)
    {
        throw hresult_not_implemented();
    }
    void VoipCaptureBase::Stop()
    {
        throw hresult_not_implemented();
    }
    winrt::event_token VoipCaptureBase::FatalErrorOccurred(Windows::Foundation::TypedEventHandler<Telegram::Native::Calls::VoipCaptureBase, Windows::Foundation::IInspectable> const& handler)
    {
        throw hresult_not_implemented();
    }
    void VoipCaptureBase::FatalErrorOccurred(winrt::event_token const& token) noexcept
    {
        throw hresult_not_implemented();
    }
}
