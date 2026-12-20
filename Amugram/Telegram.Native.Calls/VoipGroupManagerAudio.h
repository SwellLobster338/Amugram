#pragma once

#include "VoipGroupManager.g.h"
#include "group/GroupInstanceCustomImpl.h"
#include "VoipVideoCapture.h"
#include "VoipVideoOutputSink.h"
#include "VoipVideoChannelInfo.h"

using namespace winrt::Windows::Foundation::Collections;

namespace winrt::Telegram::Native::Calls::implementation
{
    struct VoipGroupManager : VoipGroupManagerT<VoipGroupManager>
    {
        VoipGroupManager(VoipGroupDescriptor descriptor);
        ~VoipGroupManager();

        void Stop();

        void SetConnectionMode(
            VoipGroupConnectionMode connectionMode,
            bool keepBroadcastIfWasEnabled,
            bool isUnifiedBroadcast);

        void EmitJoinPayload(EmitJsonPayloadDelegate completion);
        void SetJoinResponsePayload(hstring payload);
        void RemoveSsrcs(IVector<int32_t> ssrcs);

        bool IsMuted();
        void IsMuted(bool value);

        bool IsNoiseSuppressionEnabled();
        void IsNoiseSuppressionEnabled(bool value);

        void SetAudioOutputDevice(hstring id);
        void SetAudioInputDevice(hstring id);
        void SetVideoCapture(Telegram::Native::Calls::VoipCaptureBase videoCapture);
        void AddIncomingVideoOutput(hstring endpointId, winrt::Telegram::Native::Calls::VoipVideoOutputSink sink);
        void SetRequestedVideoChannels(IVector<winrt::Telegram::Native::Calls::VoipVideoChannelInfo> descriptions);
        void SetVolume(int32_t ssrc, double volume);

        winrt::event_token NetworkStateUpdated(
            Windows::Foundation::TypedEventHandler<
                winrt::Telegram::Native::Calls::VoipGroupManager,
                winrt::Telegram::Native::Calls::GroupNetworkStateChangedEventArgs> const& value);
        void NetworkStateUpdated(winrt::event_token const& token);

        winrt::event_token AudioLevelUpdated(
            Windows::Foundation::TypedEventHandler<
                winrt::Telegram::Native::Calls::VoipGroupManager,
                winrt::Telegram::Native::Calls::GroupAudioLevelUpdatedEventArgs> const& value);
        void AudioLevelUpdated(winrt::event_token const& token);

    private:
        std::unique_ptr<tgcalls::GroupInstanceCustomImpl> m_impl = nullptr;
        bool m_isMuted = true;
        bool m_isNoiseSuppressionEnabled = true;

        void OnNetworkStateUpdated(tgcalls::GroupNetworkState state);
        void OnAudioLevelsUpdated(tgcalls::GroupLevelsUpdate const& levels);

        winrt::event<Windows::Foundation::TypedEventHandler<
            winrt::Telegram::Native::Calls::VoipGroupManager,
            winrt::Telegram::Native::Calls::GroupNetworkStateChangedEventArgs>>
            m_networkStateUpdated;

        winrt::event<Windows::Foundation::TypedEventHandler<
            winrt::Telegram::Native::Calls::VoipGroupManager,
            winrt::Telegram::Native::Calls::GroupAudioLevelUpdatedEventArgs>>
            m_audioLevelUpdated;

    };
}

namespace winrt::Telegram::Native::Calls::factory_implementation
{
    struct VoipGroupManager :
        VoipGroupManagerT<VoipGroupManager, implementation::VoipGroupManager>
    {
    };
}
