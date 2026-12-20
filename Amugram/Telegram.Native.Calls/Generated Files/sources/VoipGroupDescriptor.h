#pragma once
#include "VoipGroupDescriptor.g.h"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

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
    };
}
namespace winrt::Telegram::Native::Calls::factory_implementation
{
    struct VoipGroupDescriptor : VoipGroupDescriptorT<VoipGroupDescriptor, implementation::VoipGroupDescriptor>
    {
    };
}
