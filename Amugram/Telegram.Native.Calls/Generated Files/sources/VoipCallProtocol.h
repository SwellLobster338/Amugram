#pragma once
#include "VoipCallProtocol.g.h"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

namespace winrt::Telegram::Native::Calls::implementation
{
    struct VoipCallProtocol : VoipCallProtocolT<VoipCallProtocol>
    {
        VoipCallProtocol() = default;

        VoipCallProtocol(bool udpP2p, bool udpReflector, int32_t minLayer, int32_t maxLayer, Windows::Foundation::Collections::IVector<hstring> const& libraryVersions);
        bool UdpP2p();
        bool UdpReflector();
        int32_t MinLayer();
        int32_t MaxLayer();
        Windows::Foundation::Collections::IVector<hstring> LibraryVersions();
    };
}
namespace winrt::Telegram::Native::Calls::factory_implementation
{
    struct VoipCallProtocol : VoipCallProtocolT<VoipCallProtocol, implementation::VoipCallProtocol>
    {
    };
}
