#include "pch.h"
#include "GroupNetworkStateChangedEventArgs.h"
#include "GroupNetworkStateChangedEventArgs.g.cpp"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

namespace winrt::Telegram::Native::Calls::implementation
{
    bool GroupNetworkStateChangedEventArgs::IsConnected()
    {
        throw hresult_not_implemented();
    }
    bool GroupNetworkStateChangedEventArgs::IsTransitioningFromBroadcastToRtc()
    {
        throw hresult_not_implemented();
    }
}
