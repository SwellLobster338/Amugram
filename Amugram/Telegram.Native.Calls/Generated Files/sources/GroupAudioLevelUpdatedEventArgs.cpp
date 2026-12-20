#include "pch.h"
#include "GroupAudioLevelUpdatedEventArgs.h"
#include "GroupAudioLevelUpdatedEventArgs.g.cpp"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

namespace winrt::Telegram::Native::Calls::implementation
{
    int32_t GroupAudioLevelUpdatedEventArgs::AudioSource()
    {
        throw hresult_not_implemented();
    }
    float GroupAudioLevelUpdatedEventArgs::Level()
    {
        throw hresult_not_implemented();
    }
    bool GroupAudioLevelUpdatedEventArgs::IsSpeaking()
    {
        throw hresult_not_implemented();
    }
    bool GroupAudioLevelUpdatedEventArgs::IsMuted()
    {
        throw hresult_not_implemented();
    }
}
