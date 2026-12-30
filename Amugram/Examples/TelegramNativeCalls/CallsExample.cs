// C# 7.3, UWP, ARM32, Windows 10 Mobile 15063.
// The host supplies authenticated TDLib call/join parameters and permissions.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Numerics;
using Telegram.Native.Calls;
using Windows.Devices.Enumeration;
using Windows.UI.Composition;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Hosting;

namespace TelegramCallsExample
{
    public sealed class PrivateCall : IDisposable
    {
        public VoipManager Manager { get; private set; }
        private readonly Queue<byte[]> pending = new Queue<byte[]>();
        private readonly object gate = new object();
        private readonly Action<byte[]> sendSignaling;
        private readonly Action<string> log;
        private VoipVideoCapture camera;
        private bool stopped;

        public PrivateCall(Action<byte[]> sendSignaling, Action<string> log)
        {
            this.sendSignaling = sendSignaling ?? throw new ArgumentNullException(nameof(sendSignaling));
            this.log = log ?? (_ => { });
        }

        // Advertise these capabilities via TDLib CreateCall / AcceptCall.
        public static VoipCallProtocol Protocol => VoipManager.Protocol;

        public void Start(VoipDescriptor ready, VoipVideoOutputSink remoteVideo)
        {
            if (ready == null || ready.EncryptionKey == null || ready.EncryptionKey.Count != 256)
                throw new ArgumentException("Supply CallStateReady's real 256-byte encryption key.");
            lock (gate)
            {
                if (stopped || Manager != null) throw new InvalidOperationException("Create a new instance per call.");
                var manager = new VoipManager();
                manager.StateUpdated += OnState;
                manager.SignalBarsUpdated += OnBars;
                manager.AudioLevelUpdated += OnLevel;
                manager.RemoteBatteryLevelIsLowUpdated += OnBattery;
                manager.RemoteMediaStateUpdated += OnMedia;
                manager.SetSignalingDataEmitted(data => sendSignaling(data));
                try
                {
                    manager.Start(ready);
                    manager.SetIncomingVideoOutput(remoteVideo);
                    Manager = manager;
                    while (pending.Count != 0) manager.ReceiveSignalingData(pending.Dequeue());
                }
                catch { Unsubscribe(manager); manager.Stop(); throw; }
            }
        }

        // Route only UpdateCallSignalingData for THIS call ID here.
        public void ReceiveSignaling(byte[] data)
        {
            if (data == null) return;
            lock (gate)
            {
                if (stopped) return;
                if (Manager == null) pending.Enqueue((byte[])data.Clone());
                else Manager.ReceiveSignalingData(data);
            }
        }

        public void ConfigureAudio(bool muted, string inputId, string outputId,
            bool gainControl, int echoStrength, bool duckOtherAudio, bool lowBattery)
        {
            Manager.IsMuted = muted;
            Manager.SetAudioInputDevice(inputId ?? "");
            Manager.SetAudioOutputDevice(outputId ?? "");
            Manager.SetAudioOutputGainControlEnabled(gainControl);
            Manager.SetEchoCancellationStrength(echoStrength);
            Manager.SetAudioOutputDuckingEnabled(duckOtherAudio);
            Manager.SetIsLowBatteryLevel(lowBattery);
        }

        public void EnableCamera(string actualDeviceId, VoipVideoOutputSink preview)
        {
            if (!Manager.SupportsVideo) throw new NotSupportedException("Negotiated engine has no video support.");
            DisableCamera();
            var capture = new VoipVideoCapture(actualDeviceId);
            capture.FatalErrorOccurred += OnCameraError;
            try
            {
                Manager.SetVideoCapture(capture);
                capture.SetOutput(preview); // Reattach AFTER attaching to the manager.
                capture.SetPreferredAspectRatio(3f / 4f);
                capture.SetRotation(0); // Host updates 0/90/180/270 on orientation changes.
                capture.SetState(VoipVideoState.Active);
                camera = capture;
            }
            catch { capture.FatalErrorOccurred -= OnCameraError; capture.Stop(); Manager.SetVideoCapture(null); throw; }
        }

        public void SwitchCamera(string deviceId, bool frontCamera, VoipVideoOutputSink preview)
        {
            camera.SwitchToDevice(deviceId);
            preview.IsMirrored = frontCamera;
        }
        public void PauseCamera(bool paused) => camera.SetState(paused ? VoipVideoState.Paused : VoipVideoState.Active);
        public void RotateCamera(int degrees) => camera.SetRotation(degrees);
        public bool Focus(float x, float y) => camera.FocusAt(x, y); // Normalized 0..1; false = unsupported/failed.
        public string CameraInfo() => camera == null ? "Camera off" :
            $"{camera.CapturedWidth}x{camera.CapturedHeight}, frames={camera.CapturedFrameCount}";
        public string DebugInfo() => Manager.GetDebugInfo();
        public long PreferredRelay() => Manager.GetPreferredRelayId();
        public void AttachRemoteVideo(VoipVideoOutputSink output) => Manager.SetIncomingVideoOutput(output);

        public void DisableCamera()
        {
            var capture = camera;
            camera = null;
            Manager?.SetVideoCapture(null);
            if (capture == null) return;
            capture.FatalErrorOccurred -= OnCameraError;
            capture.SetOutput(null);
            capture.SetState(VoipVideoState.Inactive);
            capture.Stop();
        }

        private void OnState(VoipManager sender, VoipReadyState state) => log("State: " + state);
        private void OnBars(VoipManager sender, int bars) => log("Signal bars: " + bars);
        private void OnLevel(VoipManager sender, float level) { /* Meter; throttle UI updates. */ }
        private void OnBattery(VoipManager sender, bool low) => log("Remote low battery: " + low);
        private void OnMedia(VoipManager sender, RemoteMediaStateUpdatedEventArgs args) => log($"Remote audio={args.Audio}, video={args.Video}");
        private void OnCameraError(VoipCaptureBase sender, object error) => log("Camera fatal error: " + error);
        private void Unsubscribe(VoipManager manager)
        {
            manager.StateUpdated -= OnState;
            manager.SignalBarsUpdated -= OnBars;
            manager.AudioLevelUpdated -= OnLevel;
            manager.RemoteBatteryLevelIsLowUpdated -= OnBattery;
            manager.RemoteMediaStateUpdated -= OnMedia;
            manager.SetSignalingDataEmitted(null);
        }
        public void Dispose()
        {
            lock (gate)
            {
                if (stopped) return;
                stopped = true;
                DisableCamera();
                if (Manager != null) { Unsubscribe(Manager); Manager.SetIncomingVideoOutput(null); Manager.Stop(); Manager = null; }
                pending.Clear();
            }
            // The host must separately send TDLib DiscardCall.
        }
    }

    public sealed class GroupCall : IDisposable
    {
        public VoipGroupManager Manager { get; }
        private readonly Action<string> log;
        private bool stopped;
        public GroupCall(string inputId, string outputId, bool conference, Action<string> log)
        {
            this.log = log ?? (_ => { });
            Manager = new VoipGroupManager(new VoipGroupDescriptor {
                AudioInputId = inputId ?? "", AudioOutputId = outputId ?? "",
                IsConference = conference, IsNoiseSuppressionEnabled = true
            });
            Manager.IsMuted = true;
            Manager.NetworkStateUpdated += OnNetwork;
            Manager.AudioLevelUpdated += OnLevel;
        }
        // Host sends SSRC + JSON to TDLib JoinVideoChat and supplies its returned JSON.
        public void CreateJoinPayload(Action<int, string> sendJoin) => Manager.EmitJoinPayload((ssrc, json) => {
            if (!stopped) sendJoin(ssrc, json);
        });
        public void ApplyJoinResponse(string json)
        {
            if (stopped) return;
            // Host must reject stream=true: broadcast/RTMP is not implemented in this ARM build.
            Manager.SetConnectionMode(VoipGroupConnectionMode.Rtc, false, false);
            Manager.SetJoinResponsePayload(json);
        }
        public void ConfigureAudio(bool muted, bool noiseSuppression, string inputId, string outputId)
        {
            Manager.IsMuted = muted;
            Manager.IsNoiseSuppressionEnabled = noiseSuppression;
            Manager.SetAudioInputDevice(inputId ?? "");
            Manager.SetAudioOutputDevice(outputId ?? "");
            // Also update mute state in TDLib; server-side restrictions still apply.
        }
        public void SetParticipantVolume(int ssrc, double gain) => Manager.SetVolume(ssrc, gain); // 1.0 = normal.
        public void RemoveParticipants(IList<int> ssrcs) => Manager.RemoveSsrcs(ssrcs);
        public void AttachCamera(VoipVideoCapture capture) => Manager.SetVideoCapture(capture);
        public void AttachParticipantVideo(string endpoint, VoipVideoOutputSink sink) => Manager.AddIncomingVideoOutput(endpoint, sink);
        public void RequestVideo(IList<VoipVideoChannelInfo> channels) => Manager.SetRequestedVideoChannels(channels);

        public static VoipVideoChannelInfo MakeChannel(int audioSsrc, long participantId, string endpoint,
            IList<VoipVideoSourceGroup> realSourceGroups)
        {
            // Get endpoint/SSRC/source groups from actual TDLib participant video metadata.
            return new VoipVideoChannelInfo(audioSsrc, participantId, endpoint, realSourceGroups,
                VoipVideoChannelQuality.Thumbnail, VoipVideoChannelQuality.Full);
        }
        public static VoipVideoSourceGroup MakeSourceGroup(string semantics, IReadOnlyList<int> realSsrcs)
            => new VoipVideoSourceGroup(semantics, realSsrcs);
        private void OnNetwork(VoipGroupManager sender, GroupNetworkStateChangedEventArgs args)
            => log($"Group connected={args.IsConnected}, switching={args.IsTransitioningFromBroadcastToRtc}");
        private void OnLevel(VoipGroupManager sender, GroupAudioLevelUpdatedEventArgs args)
        { /* args.AudioSource, args.Level, args.IsSpeaking, args.IsMuted. Throttle UI work. */ }
        public void Dispose()
        {
            if (stopped) return;
            stopped = true;
            Manager.NetworkStateUpdated -= OnNetwork;
            Manager.AudioLevelUpdated -= OnLevel;
            Manager.SetRequestedVideoChannels(new List<VoipVideoChannelInfo>());
            Manager.SetVideoCapture(null);
            Manager.SetConnectionMode(VoipGroupConnectionMode.None, false, false);
            Manager.Stop();
            // Stop host-owned capture/sinks; separately send TDLib LeaveGroupCall.
        }
    }

    // Construct/dispose on the UI thread. Host must have a nonzero layout size.
    public sealed class VideoView : IDisposable
    {
        private readonly FrameworkElement host;
        private readonly SpriteVisual visual;
        public VoipVideoOutputSink Sink { get; }
        public VideoView(FrameworkElement host, bool mirror, bool crop)
        {
            this.host = host;
            var compositor = ElementCompositionPreview.GetElementVisual(host).Compositor;
            visual = compositor.CreateSpriteVisual();
            Resize();
            ElementCompositionPreview.SetElementChildVisual(host, visual);
            Sink = new VoipVideoOutputSink(compositor, visual, mirror, crop);
            Sink.FrameReceived += OnFrame;
            host.SizeChanged += OnSize;
        }
        private void Resize() => visual.Size = new Vector2((float)Math.Max(1, host.ActualWidth), (float)Math.Max(1, host.ActualHeight));
        private void OnSize(object sender, SizeChangedEventArgs args) => Resize();
        private void OnFrame(VoipVideoOutputSink sender, FrameReceivedEventArgs args)
        { /* Render thread! args.PixelWidth/PixelHeight and Sink.PixelWidth/PixelHeight are diagnostics. */ }
        public void Dispose()
        {
            host.SizeChanged -= OnSize;
            Sink.FrameReceived -= OnFrame;
            Sink.Stop();
            ElementCompositionPreview.SetElementChildVisual(host, null);
            visual.Dispose();
        }
    }

    public static class Devices
    {
        public static async Task<DeviceInformationCollection> Cameras() => await DeviceInformation.FindAllAsync(DeviceClass.VideoCapture);
        public static async Task<DeviceInformationCollection> Microphones() => await DeviceInformation.FindAllAsync(DeviceClass.AudioCapture);
        public static async Task<DeviceInformationCollection> Speakers() => await DeviceInformation.FindAllAsync(DeviceClass.AudioRender);
    }
}
