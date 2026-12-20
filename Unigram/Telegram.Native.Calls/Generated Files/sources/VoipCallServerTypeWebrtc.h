#pragma once
#include "VoipCallServerTypeWebrtc.g.h"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

namespace winrt::Telegram::Native::Calls::implementation
{
    struct VoipCallServerTypeWebrtc : VoipCallServerTypeWebrtcT<VoipCallServerTypeWebrtc>
    {
        VoipCallServerTypeWebrtc() = default;

        VoipCallServerTypeWebrtc(hstring const& username, hstring const& password, bool supportsTurn, bool supportsStun);
        hstring Username();
        hstring Password();
        bool SupportsTurn();
        bool SupportsStun();
    };
}
namespace winrt::Telegram::Native::Calls::factory_implementation
{
    struct VoipCallServerTypeWebrtc : VoipCallServerTypeWebrtcT<VoipCallServerTypeWebrtc, implementation::VoipCallServerTypeWebrtc>
    {
    };
}
