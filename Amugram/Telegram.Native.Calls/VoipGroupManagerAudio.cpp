#include "pch.h"
#include "VoipGroupManagerAudio.h"

#if __has_include("VoipGroupManager.g.cpp")
#include "VoipGroupManager.g.cpp"
#endif

#include "GroupNetworkStateChangedEventArgs.h"
#include "GroupAudioLevelUpdatedEventArgs.h"
#include "VoipVideoOutputSink.h"
#include "VoipVideoChannelInfo.h"
#include "VoipVideoSourceGroup.h"
#include "StaticThreads.h"

namespace winrt::Telegram::Native::Calls::implementation
{
    VoipGroupManager::VoipGroupManager(VoipGroupDescriptor descriptor)
    {
        auto logPath =
            Windows::Storage::ApplicationData::Current().LocalFolder().Path()
            + hstring(L"\\tgcalls_group.txt");

        tgcalls::GroupConfig config = tgcalls::GroupConfig
        {
            true,
            logPath.data()
        };

        tgcalls::GroupInstanceDescriptor impl = tgcalls::GroupInstanceDescriptor
        {
            .threads = tgcalls::StaticThreads::getThreads(),
            .config = config,
            .networkStateUpdated = [weakThis{ get_weak() }](tgcalls::GroupNetworkState state)
            {
                if (auto strongThis = weakThis.get())
                {
                    strongThis->OnNetworkStateUpdated(state);
                }
            },
            .initialInputDeviceId = winrt::to_string(descriptor.AudioInputId()),
            .initialOutputDeviceId = winrt::to_string(descriptor.AudioOutputId()),
            .videoContentType = tgcalls::VideoContentType::Generic,
            .initialEnableNoiseSuppression =
                m_isNoiseSuppressionEnabled = descriptor.IsNoiseSuppressionEnabled(),
        };

        impl.audioLevelsUpdated =
            [weakThis{ get_weak() }](tgcalls::GroupLevelsUpdate const& levels)
        {
            if (auto strongThis = weakThis.get())
            {
                strongThis->OnAudioLevelsUpdated(levels);
            }
        };

        impl.videoCapture = nullptr;
        impl.isConference = false;

        m_impl = std::make_unique<tgcalls::GroupInstanceCustomImpl>(std::move(impl));
    }

    VoipGroupManager::~VoipGroupManager()
    {
        Stop();
    }

    void VoipGroupManager::Stop()
    {
        if (m_impl)
        {
            m_impl->stop([]() {});
            m_impl.reset();
        }
    }

    void VoipGroupManager::SetConnectionMode(
        VoipGroupConnectionMode connectionMode,
        bool keepBroadcastIfWasEnabled,
        bool isUnifiedBroadcast)
    {
        if (m_impl)
        {
            m_impl->setConnectionMode(
                static_cast<tgcalls::GroupConnectionMode>(connectionMode),
                keepBroadcastIfWasEnabled,
                isUnifiedBroadcast);
        }
    }

    void VoipGroupManager::EmitJoinPayload(EmitJsonPayloadDelegate completion)
    {
        if (m_impl)
        {
            m_impl->emitJoinPayload([completion](auto const& payload)
            {
                completion(payload.audioSsrc, winrt::to_hstring(payload.json));
            });
        }
    }

    void VoipGroupManager::SetJoinResponsePayload(hstring payload)
    {
        if (m_impl)
        {
            m_impl->setJoinResponsePayload(winrt::to_string(payload));
        }
    }

    void VoipGroupManager::RemoveSsrcs(IVector<int32_t> ssrcs)
    {
        if (!m_impl)
        {
            return;
        }

        std::vector<uint32_t> values;
        values.reserve(ssrcs.Size());

        for (uint32_t i = 0; i < ssrcs.Size(); ++i)
        {
            values.push_back(static_cast<uint32_t>(ssrcs.GetAt(i)));
        }

        m_impl->removeSsrcs(std::move(values));
    }

    bool VoipGroupManager::IsMuted()
    {
        return m_isMuted;
    }

    void VoipGroupManager::IsMuted(bool value)
    {
        m_isMuted = value;

        if (m_impl)
        {
            m_impl->setIsMuted(value);
        }
    }

    bool VoipGroupManager::IsNoiseSuppressionEnabled()
    {
        return m_isNoiseSuppressionEnabled;
    }

    void VoipGroupManager::IsNoiseSuppressionEnabled(bool value)
    {
        m_isNoiseSuppressionEnabled = value;

        if (m_impl)
        {
            m_impl->setIsNoiseSuppressionEnabled(value);
        }
    }

    void VoipGroupManager::SetAudioOutputDevice(hstring id)
    {
        if (m_impl)
        {
            m_impl->setAudioOutputDevice(winrt::to_string(id));
        }
    }

    void VoipGroupManager::SetAudioInputDevice(hstring id)
    {
        if (m_impl)
        {
            m_impl->setAudioInputDevice(winrt::to_string(id));
        }
    }

    void VoipGroupManager::SetVideoCapture(Telegram::Native::Calls::VoipCaptureBase videoCapture)
    {
        if (!m_impl)
        {
            return;
        }

        if (videoCapture == nullptr)
        {
            m_impl->setVideoCapture(nullptr);
            return;
        }

        // W10M ARM32 Phase22.6: camera-only capture. The screen-capture
        // projection intentionally remains outside the ARM build.
        if (auto video = videoCapture.try_as<winrt::default_interface<VoipVideoCapture>>())
        {
            m_impl->setVideoCapture(winrt::get_self<VoipVideoCapture>(video)->m_impl);
        }
    }

    void VoipGroupManager::AddIncomingVideoOutput(
        hstring endpointId,
        winrt::Telegram::Native::Calls::VoipVideoOutputSink sink)
    {
        if (m_impl && sink)
        {
            auto implementation = winrt::get_self<VoipVideoOutputSink>(sink);
            auto output = implementation->Sink();
            if (output)
            {
                m_impl->addIncomingVideoOutput(winrt::to_string(endpointId), output);
            }
        }
    }

    void VoipGroupManager::SetRequestedVideoChannels(
        IVector<winrt::Telegram::Native::Calls::VoipVideoChannelInfo> descriptions)
    {
        if (!m_impl)
        {
            return;
        }

        std::vector<tgcalls::VideoChannelDescription> impl;
        if (descriptions)
        {
            impl.reserve(descriptions.Size());

            for (const auto& x : descriptions)
            {
                tgcalls::VideoChannelDescription item;
                item.audioSsrc = x.AudioSource();
                item.endpointId = winrt::to_string(x.EndpointId());
                item.userId = x.ParticipantId();
                item.minQuality =
                    static_cast<tgcalls::VideoChannelDescription::Quality>(x.MinQuality());
                item.maxQuality =
                    static_cast<tgcalls::VideoChannelDescription::Quality>(x.MaxQuality());

                auto groups = x.SourceGroups();
                if (groups)
                {
                    for (const auto& group : groups)
                    {
                        tgcalls::MediaSsrcGroup groupImpl;
                        groupImpl.semantics = winrt::to_string(group.Semantics());

                        auto ids = group.SourceIds();
                        if (ids)
                        {
                            groupImpl.ssrcs.reserve(ids.Size());
                            for (uint32_t i = 0; i < ids.Size(); ++i)
                            {
                                groupImpl.ssrcs.push_back(
                                    static_cast<uint32_t>(ids.GetAt(i)));
                            }
                        }

                        item.ssrcGroups.push_back(std::move(groupImpl));
                    }
                }

                impl.push_back(std::move(item));
            }
        }

        m_impl->setRequestedVideoChannels(std::move(impl));
    }

    void VoipGroupManager::SetVolume(int32_t ssrc, double volume)
    {
        if (m_impl && ssrc != 0)
        {
            m_impl->setVolume(ssrc, volume);
        }
    }

    winrt::event_token VoipGroupManager::NetworkStateUpdated(
        Windows::Foundation::TypedEventHandler<
            winrt::Telegram::Native::Calls::VoipGroupManager,
            winrt::Telegram::Native::Calls::GroupNetworkStateChangedEventArgs> const& value)
    {
        return m_networkStateUpdated.add(value);
    }

    void VoipGroupManager::NetworkStateUpdated(winrt::event_token const& token)
    {
        m_networkStateUpdated.remove(token);
    }

    void VoipGroupManager::OnNetworkStateUpdated(tgcalls::GroupNetworkState state)
    {
        auto args = winrt::make_self<GroupNetworkStateChangedEventArgs>(
            state.isConnected,
            state.isTransitioningFromBroadcastToRtc);

        m_networkStateUpdated(*this, *args);
    }

    winrt::event_token VoipGroupManager::AudioLevelUpdated(
        Windows::Foundation::TypedEventHandler<
            winrt::Telegram::Native::Calls::VoipGroupManager,
            winrt::Telegram::Native::Calls::GroupAudioLevelUpdatedEventArgs> const& value)
    {
        return m_audioLevelUpdated.add(value);
    }

    void VoipGroupManager::AudioLevelUpdated(winrt::event_token const& token)
    {
        m_audioLevelUpdated.remove(token);
    }

    void VoipGroupManager::OnAudioLevelsUpdated(
        tgcalls::GroupLevelsUpdate const& levels)
    {
        for (const auto& update : levels.updates)
        {
            if (update.ssrc == 0)
            {
                continue;
            }

            auto args = winrt::make_self<GroupAudioLevelUpdatedEventArgs>(
                static_cast<int32_t>(update.ssrc),
                update.value.level,
                update.value.voice,
                update.value.isMuted);

            m_audioLevelUpdated(*this, *args);
        }
    }

}
