#include "pch.h"
#include "RemoteMediaStateUpdatedEventArgs.h"
#include "RemoteMediaStateUpdatedEventArgs.g.cpp"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

namespace winrt::Telegram::Native::Calls::implementation
{
    Telegram::Native::Calls::VoipAudioState RemoteMediaStateUpdatedEventArgs::Audio()
    {
        throw hresult_not_implemented();
    }
    Telegram::Native::Calls::VoipVideoState RemoteMediaStateUpdatedEventArgs::Video()
    {
        throw hresult_not_implemented();
    }
}
