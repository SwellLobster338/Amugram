#pragma once
#include "VoipVideoChannelInfo.g.h"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

namespace winrt::Telegram::Native::Calls::implementation
{
    struct VoipVideoChannelInfo : VoipVideoChannelInfoT<VoipVideoChannelInfo>
    {
        VoipVideoChannelInfo() = default;

        VoipVideoChannelInfo(int32_t audioSource, int64_t participantId, hstring const& endpointId, Windows::Foundation::Collections::IVector<Telegram::Native::Calls::VoipVideoSourceGroup> const& sourceGroups, Telegram::Native::Calls::VoipVideoChannelQuality const& minQuality, Telegram::Native::Calls::VoipVideoChannelQuality const& maxQuality);
        int32_t AudioSource();
        int64_t ParticipantId();
        hstring EndpointId();
        Windows::Foundation::Collections::IVector<Telegram::Native::Calls::VoipVideoSourceGroup> SourceGroups();
        Telegram::Native::Calls::VoipVideoChannelQuality MinQuality();
        Telegram::Native::Calls::VoipVideoChannelQuality MaxQuality();
    };
}
namespace winrt::Telegram::Native::Calls::factory_implementation
{
    struct VoipVideoChannelInfo : VoipVideoChannelInfoT<VoipVideoChannelInfo, implementation::VoipVideoChannelInfo>
    {
    };
}
