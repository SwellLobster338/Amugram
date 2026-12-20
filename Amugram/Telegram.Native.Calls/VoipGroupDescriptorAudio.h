#pragma once

#include "VoipGroupDescriptor.g.h"

namespace winrt::Telegram::Native::Calls::implementation
{
    struct VoipGroupDescriptor : VoipGroupDescriptorT<VoipGroupDescriptor>
    {
        VoipGroupDescriptor() = default;

        hstring AudioInputId();
        void AudioInputId(hstring value);

        hstring AudioOutputId();
        void AudioOutputId(hstring value);

        bool IsConference();
        void IsConference(bool value);

        bool IsNoiseSuppressionEnabled();
        void IsNoiseSuppressionEnabled(bool value);

    private:
        hstring m_audioInputId{ L"" };
        hstring m_audioOutputId{ L"" };
        bool m_isConference{ false };
        bool m_isNoiseSuppressionEnabled{ true };
    };
}

namespace winrt::Telegram::Native::Calls::factory_implementation
{
    struct VoipGroupDescriptor :
        VoipGroupDescriptorT<VoipGroupDescriptor, implementation::VoipGroupDescriptor>
    {
    };
}
