#include "pch.h"
#include "VoipManager.h"
#include "VoipManager.g.cpp"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

namespace winrt::Telegram::Native::Calls::implementation
{
    Telegram::Native::Calls::VoipCallProtocol VoipManager::Protocol()
    {
        throw hresult_not_implemented();
    }
    void VoipManager::Start(Telegram::Native::Calls::VoipDescriptor const& descriptor)
    {
        throw hresult_not_implemented();
    }
    void VoipManager::Stop()
    {
        throw hresult_not_implemented();
    }
    bool VoipManager::IsMuted()
    {
        throw hresult_not_implemented();
    }
    void VoipManager::IsMuted(bool value)
    {
        throw hresult_not_implemented();
    }
    void VoipManager::SetAudioOutputGainControlEnabled(bool enabled)
    {
        throw hresult_not_implemented();
    }
    void VoipManager::SetEchoCancellationStrength(int32_t strength)
    {
        throw hresult_not_implemented();
    }
    bool VoipManager::SupportsVideo()
    {
        throw hresult_not_implemented();
    }
    void VoipManager::SetVideoCapture(Telegram::Native::Calls::VoipVideoCapture const& capture)
    {
        throw hresult_not_implemented();
    }
    void VoipManager::SetIncomingVideoOutput(Telegram::Native::Calls::VoipVideoOutputSink const& sink)
    {
        throw hresult_not_implemented();
    }
    void VoipManager::SetAudioInputDevice(hstring const& id)
    {
        throw hresult_not_implemented();
    }
    void VoipManager::SetAudioOutputDevice(hstring const& id)
    {
        throw hresult_not_implemented();
    }
    void VoipManager::SetAudioOutputDuckingEnabled(bool enabled)
    {
        throw hresult_not_implemented();
    }
    void VoipManager::SetIsLowBatteryLevel(bool isLowBatteryLevel)
    {
        throw hresult_not_implemented();
    }
    hstring VoipManager::GetDebugInfo()
    {
        throw hresult_not_implemented();
    }
    int64_t VoipManager::GetPreferredRelayId()
    {
        throw hresult_not_implemented();
    }
    void VoipManager::ReceiveSignalingData(array_view<uint8_t const> data)
    {
        throw hresult_not_implemented();
    }
    winrt::event_token VoipManager::StateUpdated(Windows::Foundation::TypedEventHandler<Telegram::Native::Calls::VoipManager, Telegram::Native::Calls::VoipReadyState> const& handler)
    {
        throw hresult_not_implemented();
    }
    void VoipManager::StateUpdated(winrt::event_token const& token) noexcept
    {
        throw hresult_not_implemented();
    }
    winrt::event_token VoipManager::SignalBarsUpdated(Windows::Foundation::TypedEventHandler<Telegram::Native::Calls::VoipManager, int32_t> const& handler)
    {
        throw hresult_not_implemented();
    }
    void VoipManager::SignalBarsUpdated(winrt::event_token const& token) noexcept
    {
        throw hresult_not_implemented();
    }
    winrt::event_token VoipManager::AudioLevelUpdated(Windows::Foundation::TypedEventHandler<Telegram::Native::Calls::VoipManager, float> const& handler)
    {
        throw hresult_not_implemented();
    }
    void VoipManager::AudioLevelUpdated(winrt::event_token const& token) noexcept
    {
        throw hresult_not_implemented();
    }
    winrt::event_token VoipManager::RemoteBatteryLevelIsLowUpdated(Windows::Foundation::TypedEventHandler<Telegram::Native::Calls::VoipManager, bool> const& handler)
    {
        throw hresult_not_implemented();
    }
    void VoipManager::RemoteBatteryLevelIsLowUpdated(winrt::event_token const& token) noexcept
    {
        throw hresult_not_implemented();
    }
    winrt::event_token VoipManager::RemoteMediaStateUpdated(Windows::Foundation::TypedEventHandler<Telegram::Native::Calls::VoipManager, Telegram::Native::Calls::RemoteMediaStateUpdatedEventArgs> const& handler)
    {
        throw hresult_not_implemented();
    }
    void VoipManager::RemoteMediaStateUpdated(winrt::event_token const& token) noexcept
    {
        throw hresult_not_implemented();
    }
    void VoipManager::SetSignalingDataEmitted(Telegram::Native::Calls::SignalingDataEmittedDelegate const& handler)
    {
        throw hresult_not_implemented();
    }
}
