#pragma once
#include "GroupNetworkStateChangedEventArgs.g.h"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

namespace winrt::Telegram::Native::Calls::implementation
{
    struct GroupNetworkStateChangedEventArgs : GroupNetworkStateChangedEventArgsT<GroupNetworkStateChangedEventArgs>
    {
        GroupNetworkStateChangedEventArgs() = default;

        bool IsConnected();
        bool IsTransitioningFromBroadcastToRtc();
    };
}
