#pragma once
#include "GroupAudioLevelUpdatedEventArgs.g.h"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

namespace winrt::Telegram::Native::Calls::implementation
{
    struct GroupAudioLevelUpdatedEventArgs : GroupAudioLevelUpdatedEventArgsT<GroupAudioLevelUpdatedEventArgs>
    {
        GroupAudioLevelUpdatedEventArgs() = default;

        int32_t AudioSource();
        float Level();
        bool IsSpeaking();
        bool IsMuted();
    };
}
