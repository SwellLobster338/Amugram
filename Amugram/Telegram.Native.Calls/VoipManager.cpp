#include "pch.h"
#include "VoipManager.h"
#include "VoipManager.g.cpp"
#include "../Libraries/tgcalls/tgcalls/AudioDeviceHelper.h"

#include <stddef.h>
#include <memory>

namespace winrt::Telegram::Native::Calls::implementation
{
    // Every version tgcalls::Meta::Create can build. These have internal linkage, so they
    // belong in exactly one translation unit: from a header, a second includer would
    // register the whole set again.
    const auto RegisterTag = tgcalls::Register<tgcalls::InstanceImpl>();
    const auto RegisterTagV2_4_0_1 = tgcalls::Register<tgcalls::InstanceV2Impl>();
    const auto RegisterTagV2_4_1_2 = tgcalls::Register<tgcalls::InstanceV2ReferenceImpl>();

    void VoipManager::Start(VoipDescriptor descriptor)
    {
        // Keep the call that is already running rather than replacing it: assigning over
        // m_impl would destroy the previous instance without tgcalls' own teardown, and
        // the second descriptor is for a call this one is already serving.
        if (m_impl)
        {
            return;
        }

        auto logPath = Windows::Storage::ApplicationData::Current().LocalFolder().Path();
        logPath = logPath + hstring(L"\\tgcalls.txt");

        tgcalls::Config config = tgcalls::Config
        {
            .initializationTimeout = descriptor.InitializationTimeout(),
            .receiveTimeout = descriptor.ReceiveTimeout(),
            .dataSaving = tgcalls::DataSaving::Never,
            .enableP2P = descriptor.EnableP2p(),
            .allowTCP = false,
            .enableStunMarking = false,
            .enableAEC = true,
            .enableNS = true,
            .enableAGC = true,
            .enableCallUpgrade = false,
            .enableVolumeControl = false,
            .logPath = logPath.data(),
            .statsLogPath = L"",
            .maxApiLayer = 92,
            .enableHighBitrateVideo = false,
            .preferredVideoCodecs = std::vector<std::string>(),
            .protocolVersion = tgcalls::ProtocolVersion::V1,
            .customParameters = winrt::to_string(descriptor.CustomParameters())
        };

        tgcalls::MediaDevicesConfig mediaConfig = {
            .audioInputId = winrt::to_string(descriptor.AudioInputId()),
            .audioOutputId = winrt::to_string(descriptor.AudioOutputId()),
            .inputVolume = 1.f,
            .outputVolume = 1.f
        };

        std::vector<uint8_t> persistentState;
        if (descriptor.PersistentState())
        {
            persistentState = vector_to_unmanaged<uint8_t, uint8_t>(descriptor.PersistentState());
        }

        std::shared_ptr<std::array<uint8_t, 256>> encryptionKeyPointer
            = std::make_shared<std::array<uint8_t, 256>>();

        if (auto encryptionKey = descriptor.EncryptionKey())
        {
            // One call rather than 256, and it clamps to what is there instead of
            // throwing hresult_out_of_bounds out of Start on a short key.
            encryptionKey.GetMany(0, *encryptionKeyPointer);
        }

        auto rtc = std::vector<tgcalls::RtcServer>();
        auto ids = std::vector<long>();

        for (const VoipCallServer& x : descriptor.Servers())
        {
            if (auto webRtc = x.Type().try_as<VoipCallServerTypeWebrtc>())
            {
                const auto host = winrt::to_string(x.IpAddress());
                const auto hostv6 = winrt::to_string(x.Ipv6Address());
                const auto port = uint16_t(x.Port());
                if (webRtc.SupportsStun())
                {
                    const auto pushStun = [&](const std::string& host) {
                        if (host.empty())
                        {
                            return;
                        }
                        tgcalls::RtcServer server;
                        server.host = host;
                        server.port = port;
                        server.isTurn = false;
                        rtc.push_back(server);
                        };
                    pushStun(host);
                    pushStun(hostv6);
                }
                const auto username = winrt::to_string(webRtc.Username());
                const auto password = winrt::to_string(webRtc.Password());
                if (webRtc.SupportsTurn() && !username.empty() && !password.empty())
                {
                    const auto pushTurn = [&](const std::string& host) {
                        if (host.empty())
                        {
                            return;
                        }
                        tgcalls::RtcServer server;
                        server.host = host;
                        server.port = port;
                        server.login = username;
                        server.password = password;
                        server.isTurn = true;
                        rtc.push_back(server);
                        };
                    pushTurn(host);
                    pushTurn(hostv6);
                }
            }
            else if (auto reflector = x.Type().try_as<VoipCallServerTypeTelegramReflector>())
            {
                ids.push_back(x.Id());
            }
        }

        std::sort(ids.begin(), ids.end());

        for (const VoipCallServer& x : descriptor.Servers())
        {
            if (auto reflector = x.Type().try_as<VoipCallServerTypeTelegramReflector>())
            {
                const auto reflectorId = std::find(ids.begin(), ids.end(), x.Id()) - ids.begin();
                const auto host = winrt::to_string(x.IpAddress());
                const auto port = uint16_t(x.Port());
                tgcalls::RtcServer server;
                server.id = reflectorId;
                server.host = host;
                server.port = port;
                server.login = "reflector";
                server.password = winrt::to_string(reflector.PeerTag());
                server.isTurn = true;
                server.isTcp = reflector.IsTcp();
                rtc.push_back(server);
            }
        }

        tgcalls::Descriptor descriptorImpl = tgcalls::Descriptor
        {
            .version = winrt::to_string(descriptor.Version()),
            .config = config,
            .persistentState = persistentState,
            .endpoints = std::vector<tgcalls::Endpoint>(),
            .proxy = NULL,
            .rtcServers = rtc,
            .initialNetworkType = tgcalls::NetworkType(),
            .encryptionKey = tgcalls::EncryptionKey(encryptionKeyPointer, descriptor.IsOutgoing()),
            .mediaDevicesConfig = mediaConfig,
            .videoCapture = nullptr,
            .stateUpdated = [weakThis{ get_weak() }](tgcalls::State state) {
                if (auto strongThis = weakThis.get())
                {
                    strongThis->OnStateUpdated(state);
                }
            },
            .signalBarsUpdated = [weakThis{ get_weak() }](int signalBars) {
                if (auto strongThis = weakThis.get())
                {
                    strongThis->OnSignalBarsUpdated(signalBars);
                }
            },
            .audioLevelUpdated = [weakThis{ get_weak() }](float level) {
                if (auto strongThis = weakThis.get())
                {
                    strongThis->OnAudioLevelUpdated(level);
                }
            },
            .remoteBatteryLevelIsLowUpdated = [weakThis{ get_weak() }](bool low) {
                if (auto strongThis = weakThis.get())
                {
                    strongThis->OnRemoteBatteryLevelIsLowUpdated(low);
                }
            },
            .remoteMediaStateUpdated = [weakThis{ get_weak() }](tgcalls::AudioState audio, tgcalls::VideoState video) {
                if (auto strongThis = weakThis.get())
                {
                    strongThis->OnRemoteMediaStateUpdated(audio, video);
                }
            },
            .signalingDataEmitted = [weakThis{ get_weak() }](std::vector<uint8_t> data) {
                if (auto strongThis = weakThis.get())
                {
                    strongThis->OnSignalingDataEmitted(data);
                }
            }
        };

        m_impl = tgcalls::Meta::Create(descriptorImpl.version, std::move(descriptorImpl));

        // W10M: do not poke the default microphone immediately after Create().
        // InstanceV2Impl applies mediaDevicesConfig during startup itself.
        // InstanceV2ReferenceImpl can use WebRTC's platform default directly.
        // Calling setAudioInputDevice("") here queues extra ADM work on the
        // media/signaling thread and was causing long "encryption key exchange"
        // stalls plus badly delayed/choppy audio.
        //
        // Keep explicit selection only for a real user-selected device.
        if (m_impl
            && !mediaConfig.audioInputId.empty()
            && mediaConfig.audioInputId != "default")
        {
            m_impl->setAudioInputDevice(mediaConfig.audioInputId);
        }
    }

    VoipManager::~VoipManager()
    {
        Stop();
    }

    void VoipManager::Stop()
    {
        if (m_impl)
        {
            m_impl->stop([](tgcalls::FinalState) {});
            m_impl.reset();
        }
    }

    bool VoipManager::IsMuted()
    {
        return m_isMuted;
    }

    void VoipManager::IsMuted(bool muteMicrophone)
    {
        if (m_impl)
        {
            m_impl->setMuteMicrophone(m_isMuted = muteMicrophone);
        }
        else
        {
            m_isMuted = muteMicrophone;
        }
    }

    void VoipManager::SetAudioOutputGainControlEnabled(bool enabled)
    {
        if (m_impl)
        {
            m_impl->setAudioOutputGainControlEnabled(enabled);
        }
    }

    void VoipManager::SetEchoCancellationStrength(int strength)
    {
        if (m_impl)
        {
            m_impl->setEchoCancellationStrength(strength);
        }
    }

    bool VoipManager::SupportsVideo()
    {
        return m_impl ? m_impl->supportsVideo() : false;
    }

    void VoipManager::SetVideoCapture(winrt::Telegram::Native::Calls::VoipVideoCapture capture)
    {
        if (!m_impl)
        {
            return;
        }

        if (capture)
        {
            auto implementation = winrt::get_self<VoipVideoCapture>(capture);
            m_impl->setVideoCapture(implementation->m_impl);
        }
        else
        {
            m_impl->setVideoCapture(nullptr);
        }
    }

    void VoipManager::SetIncomingVideoOutput(winrt::Telegram::Native::Calls::VoipVideoOutputSink sink)
    {
        if (!m_impl)
        {
            return;
        }

        if (sink)
        {
            auto implementation = winrt::get_self<VoipVideoOutputSink>(sink);
            m_impl->setIncomingVideoOutput(implementation->Sink());
        }
        else
        {
            m_impl->setIncomingVideoOutput(std::weak_ptr<rtc::VideoSinkInterface<webrtc::VideoFrame>>());
        }
    }

    void VoipManager::SetAudioInputDevice(hstring id)
    {
        if (m_impl)
        {
            m_impl->setAudioInputDevice(winrt::to_string(id));
        }
    }

    void VoipManager::SetAudioOutputDevice(hstring id)
    {
        if (m_impl)
        {
            m_impl->setAudioOutputDevice(winrt::to_string(id));
        }
    }

    void VoipManager::SetInputVolume(float level)
    {
        if (m_impl)
        {
            m_impl->setInputVolume(level);
        }
    }

    void VoipManager::SetOutputVolume(float level)
    {
        if (m_impl)
        {
            m_impl->setOutputVolume(level);
        }
    }

    void VoipManager::SetAudioOutputDuckingEnabled(bool enabled)
    {
        if (m_impl)
        {
            m_impl->setAudioOutputDuckingEnabled(enabled);
        }
    }

    void VoipManager::SetIsLowBatteryLevel(bool isLowBatteryLevel)
    {
        if (m_impl)
        {
            m_impl->setIsLowBatteryLevel(isLowBatteryLevel);
        }
    }



    //std::string getLastError();
    hstring VoipManager::GetDebugInfo()
    {
        // Keep a visible fingerprint so the managed UI can prove which native
        // component is actually packaged/loaded on the phone.
        std::string debug = "PHASE20.0_NATIVE_LOADED\n";

        if (m_impl)
        {
            debug += m_impl->getDebugInfo();
        }

        const auto mic = tgcalls::GetAudioInputDebugInfo();
        if (!mic.empty())
        {
            debug += "\n\n--- W10M audio device ---\n";
            debug += mic;
        }

        return winrt::to_hstring(debug);
    }

    int64_t VoipManager::GetPreferredRelayId()
    {
        if (m_impl)
        {
            return m_impl->getPreferredRelayId();
        }

        return -1;
    }
    //TrafficStats getTrafficStats();
    //PersistentState getPersistentState();



    void VoipManager::ReceiveSignalingData(array_view<uint8_t const> data)
    {
        if (m_impl)
        {
            m_impl->receiveSignalingData(std::vector<uint8_t>(data.begin(), data.end()));
        }
    }




    void VoipManager::OnStateUpdated(tgcalls::State state)
    {
        m_stateUpdatedEventSource(*this, (VoipReadyState)state);
    }

    void VoipManager::OnSignalBarsUpdated(int signalBars)
    {
        m_signalBarsUpdatedEventSource(*this, signalBars);
    }

    void VoipManager::OnAudioLevelUpdated(float level)
    {
        m_audioLevelUpdatedEventSource(*this, level);
    }

    void VoipManager::OnRemoteBatteryLevelIsLowUpdated(bool low)
    {
        m_remoteBatteryLevelIsLowUpdatedEventSource(*this, low);
    }

    void VoipManager::OnRemoteMediaStateUpdated(tgcalls::AudioState audio, tgcalls::VideoState video)
    {
        auto args = winrt::make_self<RemoteMediaStateUpdatedEventArgs>((VoipAudioState)audio, (VoipVideoState)video);
        m_remoteMediaStateUpdatedEventSource(*this, *args);
    }


    void VoipManager::SetSignalingDataEmitted(SignalingDataEmittedDelegate handler)
    {
        std::lock_guard const guard(m_signalingLock);
        m_signalingDataEmitted = handler;
    }

    void VoipManager::OnSignalingDataEmitted(std::vector<uint8_t> data)
    {
        SignalingDataEmittedDelegate handler{ nullptr };

        {
            std::lock_guard const guard(m_signalingLock);
            handler = m_signalingDataEmitted;
        }

        if (handler)
        {
            // The view is over tgcalls' own buffer; the projection copies it into the
            // managed array once and nothing is allocated on this side.
            handler(array_view<uint8_t const>(data.data(), data.data() + data.size()));
        }
    }




    winrt::event_token VoipManager::StateUpdated(Windows::Foundation::TypedEventHandler<
        winrt::Telegram::Native::Calls::VoipManager,
        VoipReadyState> const& value)
    {
        return m_stateUpdatedEventSource.add(value);
    }

    void VoipManager::StateUpdated(winrt::event_token const& token)
    {
        m_stateUpdatedEventSource.remove(token);
    }



    winrt::event_token VoipManager::SignalBarsUpdated(Windows::Foundation::TypedEventHandler<
        winrt::Telegram::Native::Calls::VoipManager,
        int> const& value)
    {
        return m_signalBarsUpdatedEventSource.add(value);
    }

    void VoipManager::SignalBarsUpdated(winrt::event_token const& token)
    {
        m_signalBarsUpdatedEventSource.remove(token);
    }



    winrt::event_token VoipManager::AudioLevelUpdated(Windows::Foundation::TypedEventHandler<
        winrt::Telegram::Native::Calls::VoipManager,
        float> const& value)
    {
        return m_audioLevelUpdatedEventSource.add(value);
    }

    void VoipManager::AudioLevelUpdated(winrt::event_token const& token)
    {
        m_audioLevelUpdatedEventSource.remove(token);
    }



    winrt::event_token VoipManager::RemoteBatteryLevelIsLowUpdated(Windows::Foundation::TypedEventHandler<
        winrt::Telegram::Native::Calls::VoipManager,
        bool> const& value)
    {
        return m_remoteBatteryLevelIsLowUpdatedEventSource.add(value);
    }

    void VoipManager::RemoteBatteryLevelIsLowUpdated(winrt::event_token const& token)
    {
        m_remoteBatteryLevelIsLowUpdatedEventSource.remove(token);
    }



    winrt::event_token VoipManager::RemoteMediaStateUpdated(Windows::Foundation::TypedEventHandler<
        winrt::Telegram::Native::Calls::VoipManager,
        winrt::Telegram::Native::Calls::RemoteMediaStateUpdatedEventArgs> const& value)
    {
        return m_remoteMediaStateUpdatedEventSource.add(value);
    }

    void VoipManager::RemoteMediaStateUpdated(winrt::event_token const& token)
    {
        m_remoteMediaStateUpdatedEventSource.remove(token);
    }

} // namespace winrt::Telegram::Native::Calls::implementation
