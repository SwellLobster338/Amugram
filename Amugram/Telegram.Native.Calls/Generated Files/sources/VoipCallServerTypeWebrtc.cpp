#include "pch.h"
#include "VoipCallServerTypeWebrtc.h"
#include "VoipCallServerTypeWebrtc.g.cpp"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

namespace winrt::Telegram::Native::Calls::implementation
{
    VoipCallServerTypeWebrtc::VoipCallServerTypeWebrtc(hstring const& username, hstring const& password, bool supportsTurn, bool supportsStun)
    {
        throw hresult_not_implemented();
    }
    hstring VoipCallServerTypeWebrtc::Username()
    {
        throw hresult_not_implemented();
    }
    hstring VoipCallServerTypeWebrtc::Password()
    {
        throw hresult_not_implemented();
    }
    bool VoipCallServerTypeWebrtc::SupportsTurn()
    {
        throw hresult_not_implemented();
    }
    bool VoipCallServerTypeWebrtc::SupportsStun()
    {
        throw hresult_not_implemented();
    }
}
