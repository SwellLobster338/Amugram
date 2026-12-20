#pragma once
#include "VoipGroupManager.g.h"

// Note: Remove this static_assert after copying these generated source files to your project.
// This assertion exists to avoid compiling these generated source files directly.
static_assert(false, "Do not compile generated C++/WinRT source files directly");

namespace winrt::Telegram::Native::Calls::implementation
{
    struct VoipGroupManager : VoipGroupManagerT<VoipGroupManager>
    {
        VoipGroupManager() = default;

        VoipGroupManager(Telegram::Native::Calls::VoipGroupDescriptor const& descriptor);
        void Stop();
        void SetConnectionMode(Telegram::Native::Calls::VoipGroupConnectionMode const& connectionMode, bool keepBroadcastIfWasEnabled, bool isUnifiedBroadcast);
        void EmitJoinPayload(Telegram::Native::Calls::EmitJsonPayloadDelegate const& completion);
        void SetJoinResponsePayload(hstring const& payload);
        void RemoveSsrcs(Windows::Foundation::Collections::IVector<int32_t> const& ssrcs);
        bool IsMuted();
        void IsMuted(bool value);
        bool IsNoiseSuppressionEnabled();
        void IsNoiseSuppressionEnabled(bool value);
        void SetAudioOutputDevice(hstring const& id);
        void SetAudioInputDevice(hstring const& id);
        void SetVideoCapture(Telegram::Native::Calls::VoipCaptureBase const& videoCapture);
        void AddIncomingVideoOutput(hstring const& endpointId, Telegram::Native::Calls::VoipVideoOutputSink const& sink);
        void SetRequestedVideoChannels(Windows::Foundation::Collections::IVector<Telegram::Native::Calls::VoipVideoChannelInfo> const& descriptions);
        void SetVolume(int32_t ssrc, double volume);
        winrt::event_token NetworkStateUpdated(Windows::Foundation::TypedEventHandler<Telegram::Native::Calls::VoipGroupManager, Telegram::Native::Calls::GroupNetworkStateChangedEventArgs> const& handler);
        void NetworkStateUpdated(winrt::event_token const& token) noexcept;
        winrt::event_token AudioLevelUpdated(Windows::Foundation::TypedEventHandler<Telegram::Native::Calls::VoipGroupManager, Telegram::Native::Calls::GroupAudioLevelUpdatedEventArgs> const& handler);
        void AudioLevelUpdated(winrt::event_token const& token) noexcept;
    };
}
namespace winrt::Telegram::Native::Calls::factory_implementation
{
    struct VoipGroupManager : VoipGroupManagerT<VoipGroupManager, implementation::VoipGroupManager>
    {
    };
}
