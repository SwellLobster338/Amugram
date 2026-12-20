#pragma once
#include "VoipCallServer.g.h"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

namespace winrt::Telegram::Native::Calls::implementation
{
    struct VoipCallServer : VoipCallServerT<VoipCallServer>
    {
        VoipCallServer() = default;

        VoipCallServer(int64_t id, hstring const& ipAddress, hstring const& ipv6Address, int32_t port, Telegram::Native::Calls::VoipCallServerType const& type);
        int64_t Id();
        hstring IpAddress();
        hstring Ipv6Address();
        int32_t Port();
        Telegram::Native::Calls::VoipCallServerType Type();
    };
}
namespace winrt::Telegram::Native::Calls::factory_implementation
{
    struct VoipCallServer : VoipCallServerT<VoipCallServer, implementation::VoipCallServer>
    {
    };
}
