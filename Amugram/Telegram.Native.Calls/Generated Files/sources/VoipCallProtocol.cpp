#include "pch.h"
#include "VoipCallProtocol.h"
#include "VoipCallProtocol.g.cpp"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

namespace winrt::Telegram::Native::Calls::implementation
{
    VoipCallProtocol::VoipCallProtocol(bool udpP2p, bool udpReflector, int32_t minLayer, int32_t maxLayer, Windows::Foundation::Collections::IVector<hstring> const& libraryVersions)
    {
        throw hresult_not_implemented();
    }
    bool VoipCallProtocol::UdpP2p()
    {
        throw hresult_not_implemented();
    }
    bool VoipCallProtocol::UdpReflector()
    {
        throw hresult_not_implemented();
    }
    int32_t VoipCallProtocol::MinLayer()
    {
        throw hresult_not_implemented();
    }
    int32_t VoipCallProtocol::MaxLayer()
    {
        throw hresult_not_implemented();
    }
    Windows::Foundation::Collections::IVector<hstring> VoipCallProtocol::LibraryVersions()
    {
        throw hresult_not_implemented();
    }
}
