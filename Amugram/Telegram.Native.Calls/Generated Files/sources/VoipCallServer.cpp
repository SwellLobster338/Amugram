#include "pch.h"
#include "VoipCallServer.h"
#include "VoipCallServer.g.cpp"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

namespace winrt::Telegram::Native::Calls::implementation
{
    VoipCallServer::VoipCallServer(int64_t id, hstring const& ipAddress, hstring const& ipv6Address, int32_t port, Telegram::Native::Calls::VoipCallServerType const& type)
    {
        throw hresult_not_implemented();
    }
    int64_t VoipCallServer::Id()
    {
        throw hresult_not_implemented();
    }
    hstring VoipCallServer::IpAddress()
    {
        throw hresult_not_implemented();
    }
    hstring VoipCallServer::Ipv6Address()
    {
        throw hresult_not_implemented();
    }
    int32_t VoipCallServer::Port()
    {
        throw hresult_not_implemented();
    }
    Telegram::Native::Calls::VoipCallServerType VoipCallServer::Type()
    {
        throw hresult_not_implemented();
    }
}
