#pragma once
#include "RemoteMediaStateUpdatedEventArgs.g.h"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

namespace winrt::Telegram::Native::Calls::implementation
{
    struct RemoteMediaStateUpdatedEventArgs : RemoteMediaStateUpdatedEventArgsT<RemoteMediaStateUpdatedEventArgs>
    {
        RemoteMediaStateUpdatedEventArgs() = default;

        Telegram::Native::Calls::VoipAudioState Audio();
        Telegram::Native::Calls::VoipVideoState Video();
    };
}
