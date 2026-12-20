#include "pch.h"
#include "VoipGroupManager.h"
#include "VoipGroupManager.g.cpp"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

namespace winrt::Telegram::Native::Calls::implementation
{
    VoipGroupManager::VoipGroupManager(Telegram::Native::Calls::VoipGroupDescriptor const& descriptor)
    {
        throw hresult_not_implemented();
    }
    void VoipGroupManager::Stop()
    {
        throw hresult_not_implemented();
    }
    void VoipGroupManager::SetConnectionMode(Telegram::Native::Calls::VoipGroupConnectionMode const& connectionMode, bool keepBroadcastIfWasEnabled, bool isUnifiedBroadcast)
    {
        throw hresult_not_implemented();
    }
    void VoipGroupManager::EmitJoinPayload(Telegram::Native::Calls::EmitJsonPayloadDelegate const& completion)
    {
        throw hresult_not_implemented();
    }
    void VoipGroupManager::SetJoinResponsePayload(hstring const& payload)
    {
        throw hresult_not_implemented();
    }
    void VoipGroupManager::RemoveSsrcs(Windows::Foundation::Collections::IVector<int32_t> const& ssrcs)
    {
        throw hresult_not_implemented();
    }
    bool VoipGroupManager::IsMuted()
    {
        throw hresult_not_implemented();
    }
    void VoipGroupManager::IsMuted(bool value)
    {
        throw hresult_not_implemented();
    }
    bool VoipGroupManager::IsNoiseSuppressionEnabled()
    {
        throw hresult_not_implemented();
    }
    void VoipGroupManager::IsNoiseSuppressionEnabled(bool value)
    {
        throw hresult_not_implemented();
    }
    void VoipGroupManager::SetAudioOutputDevice(hstring const& id)
    {
        throw hresult_not_implemented();
    }
    void VoipGroupManager::SetAudioInputDevice(hstring const& id)
    {
        throw hresult_not_implemented();
    }
    void VoipGroupManager::SetVideoCapture(Telegram::Native::Calls::VoipCaptureBase const& videoCapture)
    {
        throw hresult_not_implemented();
    }
    void VoipGroupManager::AddIncomingVideoOutput(hstring const& endpointId, Telegram::Native::Calls::VoipVideoOutputSink const& sink)
    {
        throw hresult_not_implemented();
    }
    void VoipGroupManager::SetRequestedVideoChannels(Windows::Foundation::Collections::IVector<Telegram::Native::Calls::VoipVideoChannelInfo> const& descriptions)
    {
        throw hresult_not_implemented();
    }
    void VoipGroupManager::SetVolume(int32_t ssrc, double volume)
    {
        throw hresult_not_implemented();
    }
    winrt::event_token VoipGroupManager::NetworkStateUpdated(Windows::Foundation::TypedEventHandler<Telegram::Native::Calls::VoipGroupManager, Telegram::Native::Calls::GroupNetworkStateChangedEventArgs> const& handler)
    {
        throw hresult_not_implemented();
    }
    void VoipGroupManager::NetworkStateUpdated(winrt::event_token const& token) noexcept
    {
        throw hresult_not_implemented();
    }
    winrt::event_token VoipGroupManager::AudioLevelUpdated(Windows::Foundation::TypedEventHandler<Telegram::Native::Calls::VoipGroupManager, Telegram::Native::Calls::GroupAudioLevelUpdatedEventArgs> const& handler)
    {
        throw hresult_not_implemented();
    }
    void VoipGroupManager::AudioLevelUpdated(winrt::event_token const& token) noexcept
    {
        throw hresult_not_implemented();
    }
}
