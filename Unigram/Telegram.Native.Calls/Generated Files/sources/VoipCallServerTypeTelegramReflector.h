#pragma once
#include "VoipCallServerTypeTelegramReflector.g.h"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

namespace winrt::Telegram::Native::Calls::implementation
{
    struct VoipCallServerTypeTelegramReflector : VoipCallServerTypeTelegramReflectorT<VoipCallServerTypeTelegramReflector>
    {
        VoipCallServerTypeTelegramReflector() = default;

        VoipCallServerTypeTelegramReflector(hstring const& peerTag, bool isTcp);
        hstring PeerTag();
        bool IsTcp();
    };
}
namespace winrt::Telegram::Native::Calls::factory_implementation
{
    struct VoipCallServerTypeTelegramReflector : VoipCallServerTypeTelegramReflectorT<VoipCallServerTypeTelegramReflector, implementation::VoipCallServerTypeTelegramReflector>
    {
    };
}
