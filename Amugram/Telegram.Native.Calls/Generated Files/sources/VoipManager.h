#pragma once
#include "VoipManager.g.h"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

namespace winrt::Telegram::Native::Calls::implementation
{
    struct VoipManager : VoipManagerT<VoipManager>
    {
        VoipManager() = default;

        static Telegram::Native::Calls::VoipCallProtocol Protocol();
        void Start(Telegram::Native::Calls::VoipDescriptor const& descriptor);
        void Stop();
        bool IsMuted();
        void IsMuted(bool value);
        void SetAudioOutputGainControlEnabled(bool enabled);
        void SetEchoCancellationStrength(int32_t strength);
        bool SupportsVideo();
        void SetVideoCapture(Telegram::Native::Calls::VoipVideoCapture const& capture);
        void SetIncomingVideoOutput(Telegram::Native::Calls::VoipVideoOutputSink const& sink);
        void SetAudioInputDevice(hstring const& id);
        void SetAudioOutputDevice(hstring const& id);
        void SetAudioOutputDuckingEnabled(bool enabled);
        void SetIsLowBatteryLevel(bool isLowBatteryLevel);
        hstring GetDebugInfo();
        int64_t GetPreferredRelayId();
        void ReceiveSignalingData(array_view<uint8_t const> data);
        winrt::event_token StateUpdated(Windows::Foundation::TypedEventHandler<Telegram::Native::Calls::VoipManager, Telegram::Native::Calls::VoipReadyState> const& handler);
        void StateUpdated(winrt::event_token const& token) noexcept;
        winrt::event_token SignalBarsUpdated(Windows::Foundation::TypedEventHandler<Telegram::Native::Calls::VoipManager, int32_t> const& handler);
        void SignalBarsUpdated(winrt::event_token const& token) noexcept;
        winrt::event_token AudioLevelUpdated(Windows::Foundation::TypedEventHandler<Telegram::Native::Calls::VoipManager, float> const& handler);
        void AudioLevelUpdated(winrt::event_token const& token) noexcept;
        winrt::event_token RemoteBatteryLevelIsLowUpdated(Windows::Foundation::TypedEventHandler<Telegram::Native::Calls::VoipManager, bool> const& handler);
        void RemoteBatteryLevelIsLowUpdated(winrt::event_token const& token) noexcept;
        winrt::event_token RemoteMediaStateUpdated(Windows::Foundation::TypedEventHandler<Telegram::Native::Calls::VoipManager, Telegram::Native::Calls::RemoteMediaStateUpdatedEventArgs> const& handler);
        void RemoteMediaStateUpdated(winrt::event_token const& token) noexcept;
        void SetSignalingDataEmitted(Telegram::Native::Calls::SignalingDataEmittedDelegate const& handler);
    };
}
namespace winrt::Telegram::Native::Calls::factory_implementation
{
    struct VoipManager : VoipManagerT<VoipManager, implementation::VoipManager>
    {
    };
}
