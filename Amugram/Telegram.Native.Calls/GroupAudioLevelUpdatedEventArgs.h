#pragma once

#include "GroupAudioLevelUpdatedEventArgs.g.h"

namespace winrt::Telegram::Native::Calls::implementation
{
    struct GroupAudioLevelUpdatedEventArgs :
        GroupAudioLevelUpdatedEventArgsT<GroupAudioLevelUpdatedEventArgs>
    {
        GroupAudioLevelUpdatedEventArgs(
            int32_t audioSource,
            float level,
            bool isSpeaking,
            bool isMuted);

        int32_t AudioSource();
        float Level();
        bool IsSpeaking();
        bool IsMuted();

    private:
        int32_t m_audioSource;
        float m_level;
        bool m_isSpeaking;
        bool m_isMuted;
    };
}
