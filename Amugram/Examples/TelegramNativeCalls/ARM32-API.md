# Complete public ARM32 API

These are the actual ARM-selected IDL definitions. IVector<T> projects to IList<T>, IVectorView<T> to IReadOnlyList<T>, and UInt8[] to byte[] in C#. The Audio suffix identifies the ARM build's group API; that build also exposes RTC camera/video operations.

## Telegram.Native.Calls.idl

```text
namespace Telegram.Native.Calls
{
    enum VoipDataSaving
    {
        Never,
        Mobile,
        Always,
    };

    enum VoipReadyState
    {
        WaitInit = 0,
        WaitInitAck = 1,
        Established = 2,
        Failed = 3,
        Reconnecting = 4,
    };

    enum VoipAudioState
    {
        Muted = 0,
        Active = 1,
    };

    enum VoipVideoState
    {
        Inactive = 0,
        Paused = 1,
        Active = 2,
    };

    enum VoipGroupConnectionMode
    {
        None = 0,
        Rtc = 1,
        Broadcast = 2,
    };

    enum VoipVideoContentType
    {
        None = 0,
        Screencast = 1,
        Generic = 2
    };

    enum VoipVideoChannelQuality
    {
        Thumbnail = 0,
        Medium = 1,
        Full = 2
    };

    enum VoipDataChannel
    {
        Main = 0,
        ScreenSharing = 1
    };

    struct VoipGroupParticipant
    {
        Int32 AudioSource;
        Single Level;
        Boolean IsSpeaking;
        Boolean IsMuted;
    };

    struct VoipMediaChannelDescription
    {
        Int32 AudioSource;
        Int64 UserId;
    };

} // namespace Telegram.Native.Calls


```

## VoipManager.idl

```text
import "Telegram.Native.Calls.idl";
import "RemoteMediaStateUpdatedEventArgs.idl";
import "VoipVideoCaptureArm.idl";
import "VoipDescriptor.idl";
import "VoipCallProtocol.idl";

namespace Telegram.Native.Calls
{
    delegate void SignalingDataEmittedDelegate(UInt8[] data);

    runtimeclass VoipManager
    {
        static VoipCallProtocol Protocol{ get; };
        VoipManager();
        void Start(VoipDescriptor descriptor);
        void Stop();
        Boolean IsMuted;
        void SetAudioOutputGainControlEnabled(Boolean enabled);
        void SetEchoCancellationStrength(Int32 strength);
        Boolean SupportsVideo{ get; };
        void SetVideoCapture(VoipVideoCapture capture);
        void SetIncomingVideoOutput(VoipVideoOutputSink sink);
        void SetAudioInputDevice(String id);
        void SetAudioOutputDevice(String id);
        void SetAudioOutputDuckingEnabled(Boolean enabled);
        void SetIsLowBatteryLevel(Boolean isLowBatteryLevel);
        String GetDebugInfo();
        Int64 GetPreferredRelayId();
        void ReceiveSignalingData(UInt8[] data);
        event Windows.Foundation.TypedEventHandler<VoipManager, VoipReadyState> StateUpdated;
        event Windows.Foundation.TypedEventHandler<VoipManager, Int32> SignalBarsUpdated;
        event Windows.Foundation.TypedEventHandler<VoipManager, Single> AudioLevelUpdated;
        event Windows.Foundation.TypedEventHandler<VoipManager, Boolean> RemoteBatteryLevelIsLowUpdated;
        event Windows.Foundation.TypedEventHandler<VoipManager, RemoteMediaStateUpdatedEventArgs> RemoteMediaStateUpdated;
        void SetSignalingDataEmitted(SignalingDataEmittedDelegate handler);
    }
}

```

## VoipDescriptor.idl

```text
import "VoipCallServer.idl";

namespace Telegram.Native.Calls
{
    [default_interface]
    runtimeclass VoipDescriptor
    {
        VoipDescriptor();

        String Version;
        String CustomParameters;
        Double InitializationTimeout;
        Double ReceiveTimeout;
        Windows.Foundation.Collections.IVector<byte> PersistentState;
        Windows.Foundation.Collections.IVector<VoipCallServer> Servers;
        Windows.Foundation.Collections.IVector<byte> EncryptionKey;
        Boolean IsOutgoing;
        Boolean EnableP2p;
        String AudioInputId;
        String AudioOutputId;
    }
}

```

## VoipCallProtocol.idl

```text
namespace Telegram.Native.Calls
{
    [default_interface]
    runtimeclass VoipCallProtocol
    {
        VoipCallProtocol(Boolean udpP2p, Boolean udpReflector, Int32 minLayer, Int32 maxLayer, IVector<String> libraryVersions);
        Boolean UdpP2p{ get; };
        Boolean UdpReflector{ get; };
        Int32 MinLayer{ get; };
        Int32 MaxLayer{ get; };
        IVector<String> LibraryVersions{ get; };
    }
}

```

## VoipCallServer.idl

```text
namespace Telegram.Native.Calls
{
    [version(1.0)]
    [uuid(7825C870-2A9F-43BE-B1AB-4D8DE9F214CB)]
    interface VoipCallServerType
    {

    };

    runtimeclass VoipCallServerTypeTelegramReflector : VoipCallServerType
    {
        VoipCallServerTypeTelegramReflector(String peerTag, Boolean isTcp);

        String PeerTag{ get; };
        Boolean IsTcp{ get; };
    }

    runtimeclass VoipCallServerTypeWebrtc : VoipCallServerType
    {
        VoipCallServerTypeWebrtc(String username, String password, Boolean supportsTurn, Boolean supportsStun);

        String Username{ get; };
        String Password{ get; };
        Boolean SupportsTurn{ get; };
        Boolean SupportsStun{ get; };
    }


    [default_interface]
    runtimeclass VoipCallServer
    {
        VoipCallServer(Int64 id, String ipAddress, String ipv6Address, Int32 port, VoipCallServerType type);

        Int64 Id{ get; };
        String IpAddress{ get; };
        String Ipv6Address{ get; };
        Int32 Port{ get; };
        VoipCallServerType Type{ get; };
    }
}

```

## VoipGroupManagerAudio.idl

```text
import "Telegram.Native.Calls.idl";
import "VoipGroupDescriptorAudio.idl";
import "GroupNetworkStateChangedEventArgs.idl";
import "GroupAudioLevelUpdatedEventArgs.idl";
import "VoipVideoCaptureArm.idl";
import "VoipVideoChannelInfo.idl";
import "VoipVideoOutputSinkArm.idl";

namespace Telegram.Native.Calls
{
    delegate void EmitJsonPayloadDelegate(Int32 ssrc, String payload);

    [default_interface]
    runtimeclass VoipGroupManager
    {
        VoipGroupManager(VoipGroupDescriptor descriptor);

        void Stop();

        void SetConnectionMode(
            VoipGroupConnectionMode connectionMode,
            Boolean keepBroadcastIfWasEnabled,
            Boolean isUnifiedBroadcast);

        void EmitJoinPayload(EmitJsonPayloadDelegate completion);
        void SetJoinResponsePayload(String payload);
        void RemoveSsrcs(Windows.Foundation.Collections.IVector<Int32> ssrcs);

        Boolean IsMuted;
        Boolean IsNoiseSuppressionEnabled;

        void SetAudioOutputDevice(String id);
        void SetAudioInputDevice(String id);
        void SetVideoCapture(VoipCaptureBase videoCapture);
        void AddIncomingVideoOutput(String endpointId, VoipVideoOutputSink sink);
        void SetRequestedVideoChannels(Windows.Foundation.Collections.IVector<VoipVideoChannelInfo> descriptions);
        void SetVolume(Int32 ssrc, Double volume);

        event Windows.Foundation.TypedEventHandler<
            VoipGroupManager,
            GroupNetworkStateChangedEventArgs> NetworkStateUpdated;

        event Windows.Foundation.TypedEventHandler<
            VoipGroupManager,
            GroupAudioLevelUpdatedEventArgs> AudioLevelUpdated;

    }
}

```

## VoipGroupDescriptorAudio.idl

```text
import "Telegram.Native.Calls.idl";

namespace Telegram.Native.Calls
{
    [default_interface]
    runtimeclass VoipGroupDescriptor
    {
        VoipGroupDescriptor();

        String AudioInputId;
        String AudioOutputId;

        Boolean IsConference;
        Boolean IsNoiseSuppressionEnabled;
    }
}

```

## VoipVideoCaptureArm.idl

```text
import "Telegram.Native.Calls.idl";
import "VoipVideoOutputSinkArm.idl";

namespace Telegram.Native.Calls
{
    [default_interface]
    unsealed runtimeclass VoipCaptureBase
    {
        void SetState(VoipVideoState state);
        void Stop();

        event Windows.Foundation.TypedEventHandler<VoipCaptureBase, IInspectable> FatalErrorOccurred;
    }

    [default_interface]
    runtimeclass VoipVideoCapture : VoipCaptureBase
    {
        VoipVideoCapture(String id);

        void SwitchToDevice(String deviceId);
        void SetPreferredAspectRatio(Single aspectRatio);
        void SetRotation(Int32 degrees);
        void SetOutput(VoipVideoOutputSink sink);
        Boolean FocusAt(Single normalizedX, Single normalizedY);
        Int32 CapturedFrameCount{ get; };
        Int32 CapturedWidth{ get; };
        Int32 CapturedHeight{ get; };
    }
}

```

## VoipVideoOutputSinkArm.idl

```text
import "FrameReceivedEventArgs.idl";

namespace Telegram.Native.Calls
{
    [default_interface]
    runtimeclass VoipVideoOutputSink
    {
        VoipVideoOutputSink(Windows.UI.Composition.Compositor compositor, Windows.UI.Composition.SpriteVisual visual, Boolean mirrored, Boolean uniformToFill);

        void Stop();

        Boolean IsMirrored;

        Int32 PixelWidth{ get; };
        Int32 PixelHeight{ get; };

        event Windows.Foundation.TypedEventHandler<VoipVideoOutputSink, FrameReceivedEventArgs> FrameReceived;
    }
}

```

## VoipVideoChannelInfo.idl

```text
import "Telegram.Native.Calls.idl";
import "VoipVideoSourceGroup.idl";

namespace Telegram.Native.Calls
{
    [default_interface]
    runtimeclass VoipVideoChannelInfo
    {
        VoipVideoChannelInfo(Int32 audioSource, Int64 participantId, String endpointId, IVector<VoipVideoSourceGroup> sourceGroups, VoipVideoChannelQuality minQuality, VoipVideoChannelQuality maxQuality);

        Int32 AudioSource{ get; };
        Int64 ParticipantId{ get; };
        String EndpointId{ get; };
        IVector<VoipVideoSourceGroup> SourceGroups{ get; };
        VoipVideoChannelQuality MinQuality{ get; };
        VoipVideoChannelQuality MaxQuality{ get; };
    }
}

```

## VoipVideoSourceGroup.idl

```text
namespace Telegram.Native.Calls
{
    [default_interface]
    runtimeclass VoipVideoSourceGroup 
    {
        VoipVideoSourceGroup(String semantics, IVectorView<Int32> sourceIds);

        String Semantics;
        IVectorView<Int32> SourceIds;
    }
}

```

## RemoteMediaStateUpdatedEventArgs.idl

```text
import "Telegram.Native.Calls.idl";

namespace Telegram.Native.Calls
{
    [default_interface]
    runtimeclass RemoteMediaStateUpdatedEventArgs
    {
        VoipAudioState Audio{ get; };
        VoipVideoState Video{ get; };
    }
} // namespace Telegram.Native.Calls

```

## GroupNetworkStateChangedEventArgs.idl

```text
namespace Telegram.Native.Calls
{
    [default_interface]
    runtimeclass GroupNetworkStateChangedEventArgs
    {
        Boolean IsConnected{ get; };
        Boolean IsTransitioningFromBroadcastToRtc{ get; };
    }
}

```

## GroupAudioLevelUpdatedEventArgs.idl

```text
namespace Telegram.Native.Calls
{
    [default_interface]
    runtimeclass GroupAudioLevelUpdatedEventArgs
    {
        Int32 AudioSource{ get; };
        Single Level{ get; };
        Boolean IsSpeaking{ get; };
        Boolean IsMuted{ get; };
    }
}

```

## FrameReceivedEventArgs.idl

```text
namespace Telegram.Native.Calls
{
    [default_interface]
    runtimeclass FrameReceivedEventArgs 
    {
        Int32 PixelWidth { get; };
        Int32 PixelHeight{ get; };
    }
}

```
