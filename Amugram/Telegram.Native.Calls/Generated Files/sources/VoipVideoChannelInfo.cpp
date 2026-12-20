#include "pch.h"
#include "VoipVideoChannelInfo.h"
#include "VoipVideoChannelInfo.g.cpp"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

namespace winrt::Telegram::Native::Calls::implementation
{
    VoipVideoChannelInfo::VoipVideoChannelInfo(int32_t audioSource, int64_t participantId, hstring const& endpointId, Windows::Foundation::Collections::IVector<Telegram::Native::Calls::VoipVideoSourceGroup> const& sourceGroups, Telegram::Native::Calls::VoipVideoChannelQuality const& minQuality, Telegram::Native::Calls::VoipVideoChannelQuality const& maxQuality)
    {
        throw hresult_not_implemented();
    }
    int32_t VoipVideoChannelInfo::AudioSource()
    {
        throw hresult_not_implemented();
    }
    int64_t VoipVideoChannelInfo::ParticipantId()
    {
        throw hresult_not_implemented();
    }
    hstring VoipVideoChannelInfo::EndpointId()
    {
        throw hresult_not_implemented();
    }
    Windows::Foundation::Collections::IVector<Telegram::Native::Calls::VoipVideoSourceGroup> VoipVideoChannelInfo::SourceGroups()
    {
        throw hresult_not_implemented();
    }
    Telegram::Native::Calls::VoipVideoChannelQuality VoipVideoChannelInfo::MinQuality()
    {
        throw hresult_not_implemented();
    }
    Telegram::Native::Calls::VoipVideoChannelQuality VoipVideoChannelInfo::MaxQuality()
    {
        throw hresult_not_implemented();
    }
}
