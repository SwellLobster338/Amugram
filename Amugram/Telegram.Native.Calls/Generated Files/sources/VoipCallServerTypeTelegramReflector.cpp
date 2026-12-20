#include "pch.h"
#include "VoipCallServerTypeTelegramReflector.h"
#include "VoipCallServerTypeTelegramReflector.g.cpp"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

namespace winrt::Telegram::Native::Calls::implementation
{
    VoipCallServerTypeTelegramReflector::VoipCallServerTypeTelegramReflector(hstring const& peerTag, bool isTcp)
    {
        throw hresult_not_implemented();
    }
    hstring VoipCallServerTypeTelegramReflector::PeerTag()
    {
        throw hresult_not_implemented();
    }
    bool VoipCallServerTypeTelegramReflector::IsTcp()
    {
        throw hresult_not_implemented();
    }
}
