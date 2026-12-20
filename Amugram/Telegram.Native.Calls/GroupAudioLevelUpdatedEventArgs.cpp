#include "pch.h"
#include "GroupAudioLevelUpdatedEventArgs.h"

namespace winrt::Telegram::Native::Calls::implementation
{
    GroupAudioLevelUpdatedEventArgs::GroupAudioLevelUpdatedEventArgs(
        int32_t audioSource,
        float level,
        bool isSpeaking,
        bool isMuted)
        : m_audioSource(audioSource)
        , m_level(level)
        , m_isSpeaking(isSpeaking)
        , m_isMuted(isMuted)
    {
    }

    int32_t GroupAudioLevelUpdatedEventArgs::AudioSource()
    {
        return m_audioSource;
    }

    float GroupAudioLevelUpdatedEventArgs::Level()
    {
        return m_level;
    }

    bool GroupAudioLevelUpdatedEventArgs::IsSpeaking()
    {
        return m_isSpeaking;
    }

    bool GroupAudioLevelUpdatedEventArgs::IsMuted()
    {
        return m_isMuted;
    }
}
