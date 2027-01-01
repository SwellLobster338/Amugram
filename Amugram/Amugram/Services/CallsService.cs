using Telegram.Native.Calls;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services.Updates;
using Amugram.Services.ViewService;
using Amugram.ViewModels;
using Amugram.Views;
using Amugram.Views.Popups;
using Windows.Media.Capture;
using Windows.Media.Devices;
using Windows.Phone.Media.Devices;
using Windows.Devices.Enumeration;
using Windows.Graphics.Display;
using Windows.Data.Json;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage;
using Windows.UI.ViewManagement;
using Windows.System.Display;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Services
{
    public interface IVoIPService : IHandle<UpdateCall>, IHandle<UpdateNewCallSignalingData>, IHandle<UpdateGroupCall>, IHandle<UpdateGroupCallParticipant>
    {
        string CurrentAudioInput { get; set; }
        float CurrentVolumeInput { get; set; }

        string CurrentAudioOutput { get; set; }
        void ShowCallAudioOutputMenu(FrameworkElement anchor, bool toggleWhenNoHeadset = false);
        bool IsCallSpeakerphone { get; }
        string CallAudioOutputGlyph { get; }
        event EventHandler CallAudioOutputChanged;
        Task RefreshCallAudioOutputsAsync();
        float CurrentVolumeOutput { get; set; }

        Call ActiveCall { get; }
        int ActiveGroupCallId { get; }
        long ActiveGroupChatId { get; }
        bool IsGroupCallMuted { get; }
        bool IsGroupCallVideoEnabled { get; }
        bool CanSwitchGroupCallCamera { get; }
        bool IsGroupCallUsingFrontCamera { get; }
        bool IsPrivateCallVideoEnabled { get; }
        bool CanSwitchPrivateCallCamera { get; }
        bool IsPrivateCallUsingFrontCamera { get; }
        GroupCall ActiveGroupCall { get; }
        GroupCallParticipant ActiveGroupSpeaker { get; }
        IReadOnlyList<GroupCallParticipant> ActiveGroupParticipants { get; }

        event EventHandler GroupCallStateChanged;

        Task<bool> EnsureMicrophonePermissionAsync();
        Task HandleIncomingCallActionAsync(int callId, bool answer);
        Task JoinGroupCallAsync(Chat chat);
        Task<bool> SetGroupCallMutedAsync(bool muted);
        Task<bool> SetGroupCallVideoEnabledAsync(bool enabled);
        Task<bool> SwitchGroupCallCameraAsync();
        Task<bool> SetPrivateCallVideoEnabledAsync(bool enabled);
        Task<bool> SwitchPrivateCallCameraAsync();
        void SetPrivateCallLocalVideoOutput(VoipVideoOutputSink sink);
        void SetPrivateCallRemoteVideoOutput(VoipVideoOutputSink sink);
        bool FocusPrivateCallCamera(double normalizedX, double normalizedY);
        void SetGroupCallLocalVideoOutput(VoipVideoOutputSink sink);
        bool SetGroupCallRemoteVideoOutput(GroupCallParticipant participant, VoipVideoOutputSink sink);
        void ClearGroupCallRemoteVideoOutput();
        bool FocusGroupCallCamera(double normalizedX, double normalizedY);
        void LeaveGroupCall();
        void Show();
    }

    public class VoIPService : TLViewModelBase, IVoIPService, IHandle<UpdateWindowActivated>
    {
        private readonly IViewService _viewService;

        private MediaPlayer _mediaPlayer;

        private Call _call;
        private readonly TaskCompletionSource<bool> _firstCallUpdate =
            new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _incomingToastCallId;
        private bool _windowIsActive;
        private DateTime _callStarted;
        private DeviceWatcher _callAudioDeviceWatcher;
        private readonly object _callAudioWatcherLock = new object();
        private VoipManager _controller;
        private VoipVideoCapture _privateVideoCapture;
        private readonly DisposableMutex _privateVideoOperationLock = new DisposableMutex();
        private bool _privateVideoFailed;
        private bool _privateCameraSourcesTraced;
        private VoipVideoOutputSink _privateLocalVideoSink;
        private VoipVideoOutputSink _privateRemoteVideoSink;
        private bool _privateVideoUsingFront = true;
        private bool _privateVideoSwitchInProgress;
        private DisplayInformation _privateVideoDisplayInformation;

        // Phase 19.5: visible, rootless result of the WinRT microphone permission
        // warm-up. MediaCapture.InitializeAsync is the supported UWP path that
        // requests/validates microphone consent on the UI thread.
        public static string MicrophonePermissionStatus { get; private set; } = "NOT_CHECKED";
        public static string CameraPermissionStatus { get; private set; } = "NOT_CHECKED";
        private string _groupVideoDeviceId = string.Empty;
        private string _groupVideoFrontDeviceId = string.Empty;
        private string _groupVideoBackDeviceId = string.Empty;
        private readonly List<string> _groupVideoDeviceIds = new List<string>();
        private bool _groupVideoUsingFront = true;
        private DisplayInformation _groupVideoDisplayInformation;
        private bool _groupVideoSwitchInProgress;

        // Phase22.6s: keep the phone awake for the lifetime of an active call,
        // not merely while the call overlay happens to be visible. DisplayRequest
        // blocks inactivity timeout; the existing proximity controller can still
        // intentionally blank the screen at the ear during a 1:1 call.
        private readonly object _displayRequestLock = new object();
        private DisplayRequest _callDisplayRequest;
        private bool _displayRequestActive;
        private bool _privateCallNeedsDisplay;
        private bool _groupCallNeedsDisplay;

        private readonly object _controllerLock = new object();
        private readonly Queue<byte[]> _signalingData = new Queue<byte[]>();

        private VoIPPage _callPage;
        private OverlayPage _callDialog;
        private ViewLifetimeControl _callLifetime;

        // Phase 22.0: first managed W10M group-call bridge.
        private readonly object _groupControllerLock = new object();
        private VoipGroupManager _groupController;
        private VoipVideoCapture _groupVideoCapture;
        private VoipVideoOutputSink _groupLocalVideoSink;
        private int _groupCallId;
        private long _groupChatId;
        private ContentDialog _groupCallDialog;
        private TextBlock _groupCallStatus;
        private ToggleSwitch _groupMuteToggle;

        private GroupCall _activeGroupCall;
        private readonly Dictionary<string, GroupCallParticipant> _activeGroupParticipants =
            new Dictionary<string, GroupCallParticipant>();
        private GroupCallParticipant _activeGroupSpeaker;
        private bool _groupParticipantLoadInProgress;
        private DateTime _activeGroupSpeakerLastActivityUtc;
        private const int ActiveGroupSpeakerHoldMilliseconds = 1400;

        // Phase22.6h: TDLib can request a rejoin after camera state changes.
        // Modern Amugram honors GroupCall.NeedRejoin and emits a fresh tgcalls
        // join payload whose GroupCallJoinParameters carries IsMyVideoEnabled.
        // Without this, the phone can capture frames locally while Telegram never
        // publishes the camera endpoint to the rest of the voice chat.
        private bool _groupRejoinInProgress;
        private bool _groupJoinedVideoEnabled;

        public event EventHandler GroupCallStateChanged;

        public VoIPService(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator, IViewService viewService)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            StartupDiagnostics.Stage("VoIPService.constructor.begin");
            _viewService = viewService;

            try { _windowIsActive = Window.Current != null && Window.Current.Visible; }
            catch { _windowIsActive = false; }

            aggregator.Subscribe(this);
            StartupDiagnostics.Stage("VoIPService.constructor.done");
        }

        private void EnsureCallAudioDeviceWatcher()
        {
            if (!ApiInfo.IsPhoneContractPresent) return;
            lock (_callAudioWatcherLock)
            {
                if (_callAudioDeviceWatcher != null) return;
                try
                {
                    var watcher = DeviceInformation.CreateWatcher(MediaDevice.GetAudioRenderSelector());
                    watcher.Added += OnCallAudioDeviceChanged;
                    watcher.Removed += OnCallAudioDeviceRemoved;
                    watcher.Updated += OnCallAudioDeviceUpdated;
                    watcher.EnumerationCompleted += OnCallAudioDeviceEnumerationCompleted;
                    watcher.Start();
                    _callAudioDeviceWatcher = watcher;
                }
                catch (Exception error) { StartupDiagnostics.Trace("call.audioRoute.watcherError=" + error.Message); }
            }
        }

        private void OnCallAudioDeviceChanged(DeviceWatcher sender, DeviceInformation device) => QueueCallAudioDeviceRefresh("added");
        private void OnCallAudioDeviceRemoved(DeviceWatcher sender, DeviceInformationUpdate device) => QueueCallAudioDeviceRefresh("removed");
        private void OnCallAudioDeviceUpdated(DeviceWatcher sender, DeviceInformationUpdate device) => QueueCallAudioDeviceRefresh("updated");
        private void OnCallAudioDeviceEnumerationCompleted(DeviceWatcher sender, object args) => QueueCallAudioDeviceRefresh("enumerated");

        private void QueueCallAudioDeviceRefresh(string reason)
        {
            if (_call == null && _groupController == null) return;
            StartupDiagnostics.Trace("call.audioRoute.deviceChanged=" + reason);
            BeginOnUIThread(async () => await RefreshCallAudioOutputsAsync());
        }

        private MediaPlayer EnsureMediaPlayer()
        {
            if (_mediaPlayer != null || !ApiInfo.IsMediaSupported)
                return _mediaPlayer;

            _mediaPlayer = new MediaPlayer();
            _mediaPlayer.CommandManager.IsEnabled = false;
            _mediaPlayer.AudioDeviceType = MediaPlayerAudioDeviceType.Communications;
            _mediaPlayer.AudioCategory = MediaPlayerAudioCategory.Communications;
            StartupDiagnostics.Stage("VoIPService.mediaPlayer.lazyCreated");
            return _mediaPlayer;
        }

        private void PlayCallCue(string asset, bool looping)
        {
            var player = EnsureMediaPlayer();
            if (player == null) return;

            player.Source = MediaSource.CreateFromUri(new Uri("ms-appx:///Assets/Audio/" + asset));
            player.IsLoopingEnabled = looping;
            player.Play();
        }

        private void StopCallCue()
        {
            if (_mediaPlayer != null)
                _mediaPlayer.Source = null;
        }

        #region Proximity

        private Windows.Devices.Sensors.ProximitySensor _sensor;
        private Windows.Devices.Sensors.ProximitySensorDisplayOnOffController _displayController;
        private volatile Windows.Devices.Enumeration.DeviceWatcher _watcher;
        private readonly object _proximityWatcherLock = new object();
        private volatile bool _displayControllerRequested;

        private void EnsureProximityWatcher()
        {
            if (_watcher != null) return;

            lock (_proximityWatcherLock)
            {
                if (_watcher != null) return;

                var startupTimer = System.Diagnostics.Stopwatch.StartNew();
                var watcher = Windows.Devices.Enumeration.DeviceInformation.CreateWatcher(
                    Windows.Devices.Sensors.ProximitySensor.GetDeviceSelector());
                watcher.Added += OnProximitySensorAdded;
                _watcher = watcher;
                watcher.Start();
                StartupDiagnostics.Stage("VoIPService.proximityWatcher.started.elapsed=" + startupTimer.ElapsedMilliseconds);
            }
        }

        /// <summary>
        /// Invoked when the device watcher finds a proximity sensor
        /// </summary>
        /// <param name="sender">The device watcher</param>
        /// <param name="device">Device information for the proximity sensor that was found</param>
        private void OnProximitySensorAdded(Windows.Devices.Enumeration.DeviceWatcher sender, Windows.Devices.Enumeration.DeviceInformation device)
        {
            if (_sensor == null && Windows.Devices.Sensors.ProximitySensor.FromId(device.Id) is Windows.Devices.Sensors.ProximitySensor foundSensor)
            {
                _sensor = foundSensor;
                if (_displayControllerRequested)
                {
                    BeginOnUIThread(EnableDisplayOnOffController);
                }
            }
        }

        private void EnableDisplayOnOffController()
        {
            _displayControllerRequested = true;
            if (_sensor != null && _displayController == null)
            {
                // Acquires the display on/off controller for this proximity sensor.
                // This tells the system to use the sensor's IsDetected state to
                // turn the screen on or off.  If the display does not support this
                // feature, this code will do nothing.
                _displayController = _sensor.CreateDisplayOnOffController();
            }
        }

        private void DisableDisplayOnOffController()
        {
            _displayControllerRequested = false;
            if (_displayController != null)
            {
                _displayController.Dispose(); // closes the controller
                _displayController = null;
            }
        }

        private void SetPrivateCallDisplayAwake(bool active)
        {
            lock (_displayRequestLock)
            {
                _privateCallNeedsDisplay = active;
            }
            UpdateCallDisplayRequest();
        }

        private void SetGroupCallDisplayAwake(bool active)
        {
            lock (_displayRequestLock)
            {
                _groupCallNeedsDisplay = active;
            }
            UpdateCallDisplayRequest();
        }

        private void UpdateCallDisplayRequest()
        {
            // DisplayRequest belongs to the foreground UI context on old W10M.
            // Queue every transition there and re-check the latest aggregate state
            // so overlapping private/group-call transitions cannot over-release it.
            BeginOnUIThread(() =>
            {
                bool shouldStayAwake;
                lock (_displayRequestLock)
                {
                    shouldStayAwake = _privateCallNeedsDisplay || _groupCallNeedsDisplay;
                }

                try
                {
                    if (shouldStayAwake && !_displayRequestActive)
                    {
                        if (_callDisplayRequest == null)
                        {
                            _callDisplayRequest = new DisplayRequest();
                        }
                        _callDisplayRequest.RequestActive();
                        _displayRequestActive = true;
                        TraceCall("display request acquired for active call");
                    }
                    else if (!shouldStayAwake && _displayRequestActive)
                    {
                        _callDisplayRequest.RequestRelease();
                        _displayRequestActive = false;
                        _callDisplayRequest = null;
                        TraceCall("display request released after call");
                    }
                }
                catch (Exception ex)
                {
                    // Never let a power-management API failure affect call audio/video.
                    TraceCall("display request error: " + ex.Message);
                    if (!shouldStayAwake)
                    {
                        _displayRequestActive = false;
                        _callDisplayRequest = null;
                    }
                }
            });
        }

        #endregion

        public string CurrentAudioInput
        {
            get
            {
                return SettingsService.Current.VoIP.InputDevice;
            }
            set
            {
                SettingsService.Current.VoIP.InputDevice = value;

                lock (_controllerLock)
                {
                    if (_controller != null)
                    {
                        _controller.SetAudioInputDevice(value ?? string.Empty);
                    }
                }
            }
        }

        public float CurrentVolumeInput
        {
            get
            {
                return SettingsService.Current.VoIP.InputVolume;
            }
            set
            {
                // The phase19 audio-only WinRT surface does not expose per-device
                // software gain yet. Keep the setting so the UI remains compatible.
                SettingsService.Current.VoIP.InputVolume = value;
            }
        }

        public string CurrentAudioOutput
        {
            get
            {
                return SettingsService.Current.VoIP.OutputDevice;
            }
            set
            {
                SettingsService.Current.VoIP.OutputDevice = value;

                lock (_controllerLock)
                {
                    if (_controller != null)
                    {
                        _controller.SetAudioOutputDevice(value ?? string.Empty);
                    }
                }
                lock (_groupControllerLock)
                {
                    _groupController?.SetAudioOutputDevice(value ?? string.Empty);
                }
            }
        }

        private readonly System.Threading.SemaphoreSlim _audioRouteGate = new System.Threading.SemaphoreSlim(1, 1);
        private AudioRoutingEndpoint _callAudioRoute = AudioRoutingEndpoint.Earpiece;
        private bool _openingCallAudioMenu;
        public event EventHandler CallAudioOutputChanged;
        public bool IsCallSpeakerphone => _callAudioRoute == AudioRoutingEndpoint.Speakerphone;
        public string CallAudioOutputGlyph => _callAudioRoute == AudioRoutingEndpoint.Bluetooth ? "\uE702"
            : _callAudioRoute == AudioRoutingEndpoint.Default ? "\uE7F6"
            : IsCallSpeakerphone ? "\uE767" : "\uE717";

        private sealed class CallAudioOutput
        {
            public string Id;
            public AudioRoutingEndpoint Route;
            public string Key;
        }

        // Classify friendly names rather than hardcoding Lumia endpoint GUIDs or
        // ordering. The default Communications role points at Speakers on some
        // Qualcomm drivers, so it cannot distinguish the receiver from speaker.
        private static AudioRoutingEndpoint? ClassifyCallAudioDevice(string name)
        {
            var value = (name ?? string.Empty).ToLowerInvariant();
            if (value.Contains("bluetooth") || value.Contains("блютуз")) return AudioRoutingEndpoint.Bluetooth;
            if (value.Contains("handset") || value.Contains("earpiece") || value.Contains("receiver")
                || value.Contains("разговорн")) return AudioRoutingEndpoint.Earpiece;
            if (value.Contains("headphone") || value.Contains("headset") || value.Contains("гарнитур")
                || value.Contains("наушник")) return AudioRoutingEndpoint.Default;
            if (value.Contains("speaker") || value.Contains("динамик")) return AudioRoutingEndpoint.Speakerphone;
            return null;
        }

        private async Task<List<CallAudioOutput>> GetCallAudioOutputsAsync()
        {
            var devices = await DeviceInformation.FindAllAsync(MediaDevice.GetAudioRenderSelector());
            var outputs = new List<CallAudioOutput>();
            var defaultId = MediaDevice.GetDefaultAudioRenderId(AudioDeviceRole.Communications);
            foreach (var device in devices.Where(x => x.IsEnabled))
            {
                var route = ClassifyCallAudioDevice(device.Name);
                StartupDiagnostics.Trace("call.audioRoute.deviceClass=" + route);
                // Only expose endpoints whose role is known. In particular,
                // never turn an arbitrary OEM output into the visible Headset
                // option; that option is reserved for an enabled headphone
                // endpoint, while Bluetooth is listed separately.
                if (!route.HasValue) continue;
                var kind = route.Value;
                var output = new CallAudioOutput { Id = device.Id, Route = kind,
                    Key = kind == AudioRoutingEndpoint.Earpiece ? "CallAudioEarpiece"
                        : kind == AudioRoutingEndpoint.Speakerphone ? "CallAudioSpeaker"
                        : kind == AudioRoutingEndpoint.Bluetooth ? "CallAudioBluetooth" : "CallAudioHeadset" };
                var duplicate = outputs.FirstOrDefault(x => x.Route == kind);
                if (duplicate == null) outputs.Add(output);
                else if (device.Id == defaultId) { outputs.Remove(duplicate); outputs.Add(output); }
            }
            var selected = outputs.FirstOrDefault(x => x.Id == CurrentAudioOutput);
            if (selected == null && (string.IsNullOrEmpty(CurrentAudioOutput) || CurrentAudioOutput == "default"))
                selected = outputs.FirstOrDefault(x => x.Route == AudioRoutingEndpoint.Earpiece)
                    ?? outputs.FirstOrDefault(x => x.Route != AudioRoutingEndpoint.Speakerphone)
                    ?? outputs.FirstOrDefault();
            if (selected != null) _callAudioRoute = selected.Route;
            CallAudioOutputChanged?.Invoke(this, EventArgs.Empty);
            return outputs.OrderBy(x => x.Route == AudioRoutingEndpoint.Earpiece ? 0
                : x.Route == AudioRoutingEndpoint.Speakerphone ? 1 : 2).ToList();
        }

        public async void ShowCallAudioOutputMenu(FrameworkElement anchor, bool toggleWhenNoHeadset = false)
        {
            if (anchor == null || !ApiInfo.IsPhoneContractPresent || _openingCallAudioMenu) return;
            _openingCallAudioMenu = true;
            try
            {
                var manager = AudioRoutingManager.GetDefault();
                // Re-enumerate outputs every time the route picker opens so a
                // disconnected headset disappears immediately and an active
                // stale route falls back to the phone receiver.
                await RefreshCallAudioOutputsAsync();
                var outputs = await GetCallAudioOutputsAsync();
                if (outputs.Count == 0) return;
                if (toggleWhenNoHeadset && outputs.Count == 2
                    && outputs.Any(x => x.Route == AudioRoutingEndpoint.Earpiece)
                    && outputs.Any(x => x.Route == AudioRoutingEndpoint.Speakerphone))
                {
                    var next = outputs.First(x => x.Route == (IsCallSpeakerphone
                        ? AudioRoutingEndpoint.Earpiece : AudioRoutingEndpoint.Speakerphone));
                    await SelectCallAudioOutputAsync(manager, next.Route, next.Id);
                    return;
                }
                var menu = new MenuFlyout();
                foreach (var output in outputs)
                {
                    var item = new ToggleMenuFlyoutItem { Text = LocaleService.Current.GetString("Additional." + output.Key),
                        IsChecked = CurrentAudioOutput == output.Id || ((string.IsNullOrEmpty(CurrentAudioOutput)
                            || CurrentAudioOutput == "default") && output.Route == _callAudioRoute) };
                    item.Click += async (sender, args) => await SelectCallAudioOutputAsync(manager, output.Route, output.Id);
                    menu.Items.Add(item);
                }
                menu.ShowAt(anchor);
            }
            catch (Exception error) { StartupDiagnostics.Trace("call.audioRoute.error=" + error.Message); }
            finally { _openingCallAudioMenu = false; }
        }

        public async Task RefreshCallAudioOutputsAsync()
        {
            if (!ApiInfo.IsPhoneContractPresent) return;
            try
            {
                var outputs = await GetCallAudioOutputsAsync();
                if (outputs.Count > 0 && !string.IsNullOrEmpty(CurrentAudioOutput) && CurrentAudioOutput != "default"
                    && !outputs.Any(x => x.Id == CurrentAudioOutput))
                {
                    // The chosen headset was disconnected: return to the phone
                    // instead of leaving WebRTC pinned to a removed endpoint.
                    var fallback = outputs.FirstOrDefault(x => x.Route == AudioRoutingEndpoint.Earpiece) ?? outputs[0];
                    await SelectCallAudioOutputAsync(AudioRoutingManager.GetDefault(), fallback.Route, fallback.Id);
                }
                else if (outputs.Count > 0 && (string.IsNullOrEmpty(CurrentAudioOutput) || CurrentAudioOutput == "default"))
                {
                    // Apply the earpiece as a real endpoint selection, not just
                    // a UI glyph. The system communications default can be the
                    // loudspeaker on some Lumia drivers.
                    var fallback = outputs.FirstOrDefault(x => x.Route == AudioRoutingEndpoint.Earpiece)
                        ?? outputs.FirstOrDefault(x => x.Route != AudioRoutingEndpoint.Speakerphone)
                        ?? outputs[0];
                    await SelectCallAudioOutputAsync(AudioRoutingManager.GetDefault(), fallback.Route, fallback.Id);
                }
            }
            catch (Exception error) { StartupDiagnostics.Trace("call.audioRoute.refreshError=" + error.Message); }
        }

        public void Handle(UpdateWindowActivated update)
        {
            if (update == null) return;
            _windowIsActive = update.IsActive;

            var call = _call;
            if (call == null || call.IsOutgoing || !(call.State is CallStatePending)) return;

            if (_windowIsActive)
            {
                ClearIncomingCallNotification(call.Id);
                if (SessionId == SettingsService.Current.ActiveSession)
                {
                    BeginOnUIThread(() => Show(call, null, _callStarted));
                }
            }
            else if (SessionId == SettingsService.Current.ActiveSession)
            {
                try
                {
                    Toast.ShowIncomingCall(SessionId, call, CacheService.GetUser(call.UserId));
                    _incomingToastCallId = call.Id;
                    TraceCall("incoming call system notification shown after backgrounding");
                }
                catch (Exception ex) { TraceCall("incoming call notification failed: " + ex.Message); }
            }
        }

        private async Task SelectCallAudioOutputAsync(AudioRoutingManager manager, AudioRoutingEndpoint? endpoint, string deviceId)
        {
            await _audioRouteGate.WaitAsync();
            try
            {
                // Pass a real endpoint ID through to WebRTC, never the helper's
                // empty-ID fallback. The existing binary supports GUID selection.
                if (string.IsNullOrEmpty(deviceId)) throw new InvalidOperationException("No audio render endpoint available.");
                CurrentAudioOutput = deviceId;
                if (endpoint.HasValue) _callAudioRoute = endpoint.Value;
                // Phone routing state can disagree with the physical endpoint.
                // The UI follows the ID passed to the working native selector.
                CallAudioOutputChanged?.Invoke(this, EventArgs.Empty);
                StartupDiagnostics.Trace("call.audioRoute.selected=" + _callAudioRoute + " system=" + manager.GetAudioEndpoint());
            }
            catch (Exception error) { StartupDiagnostics.Trace("call.audioRoute.error=" + error.HResult.ToString("X8") + " " + error.Message); }
            finally { _audioRouteGate.Release(); }
        }

        public float CurrentVolumeOutput
        {
            get
            {
                return SettingsService.Current.VoIP.OutputVolume;
            }
            set
            {
                SettingsService.Current.VoIP.OutputVolume = value;
            }
        }

        private async Task<string> PrimeMicrophonePermissionAsync()
        {
            var completion = new TaskCompletionSource<string>();

            // MediaCapture's first InitializeAsync must run on the STA/UI thread.
            BeginOnUIThread(async () =>
            {
                try
                {
                    using (var capture = new MediaCapture())
                    {
                        var settings = new MediaCaptureInitializationSettings
                        {
                            StreamingCaptureMode = StreamingCaptureMode.Audio,
                            MediaCategory = MediaCategory.Communications
                        };

                        await capture.InitializeAsync(settings);
                    }

                    completion.TrySetResult("OK");
                }
                catch (Exception ex)
                {
                    completion.TrySetResult(
                        "ERR 0x" + ex.HResult.ToString("X8") + " " + ex.GetType().Name);
                }
            });

            return await completion.Task;
        }

        private async Task ShowMicrophonePermissionPopupAsync()
        {
            var completion = new TaskCompletionSource<bool>();

            BeginOnUIThread(async () =>
            {
                try
                {
                    var dialog = new ContentDialog
                    {
                        Title = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText383"),
                        Content = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText384"),
                        PrimaryButtonText = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText385"),
                        SecondaryButtonText = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText386")
                    };

                    var result = await dialog.ShowAsync();
                    if (result == ContentDialogResult.Primary)
                    {
                        await Windows.System.Launcher.LaunchUriAsync(
                            new Uri("ms-settings:privacy-microphone"));
                    }
                }
                catch
                {
                    // The call entry point will simply stay where it is if the
                    // settings dialog cannot be opened.
                }
                finally
                {
                    completion.TrySetResult(true);
                }
            });

            await completion.Task;
        }

        public async Task<bool> EnsureMicrophonePermissionAsync()
        {
            // Once access has been granted in this app process, don't repeatedly
            // create/dispose MediaCapture for every call. W10M audio devices are
            // sensitive to rapid capture-session churn.
            if (MicrophonePermissionStatus == "OK")
            {
                return true;
            }

            MicrophonePermissionStatus = await PrimeMicrophonePermissionAsync();
            TraceCall("microphone permission check=" + MicrophonePermissionStatus);

            if (MicrophonePermissionStatus == "OK")
            {
                return true;
            }

            if (MicrophonePermissionStatus.IndexOf("0x80070005", StringComparison.OrdinalIgnoreCase) >= 0
                || MicrophonePermissionStatus.IndexOf("UnauthorizedAccessException", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                await ShowMicrophonePermissionPopupAsync();
            }

            return false;
        }

        private static bool CameraNameLooksFront(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return false;
            }

            name = name.ToLowerInvariant();
            return name.Contains("front") || name.Contains("user") ||
                name.Contains("перед") || name.Contains("фронт");
        }

        private static bool CameraNameLooksBack(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return false;
            }

            name = name.ToLowerInvariant();
            return name.Contains("back") || name.Contains("rear") ||
                name.Contains("world") || name.Contains("зад") || name.Contains("основ");
        }

        private static int GetDisplayCameraRotationDegrees(
            DisplayOrientations orientation, bool usingFrontCamera)
        {
            int displayRotation;
            switch (orientation)
            {
                case DisplayOrientations.Portrait:
                    displayRotation = 90;
                    break;
                case DisplayOrientations.LandscapeFlipped:
                    displayRotation = 180;
                    break;
                case DisplayOrientations.PortraitFlipped:
                    displayRotation = 270;
                    break;
                case DisplayOrientations.Landscape:
                default:
                    displayRotation = 0;
                    break;
            }

            // Rear and front sensors need opposite rotation direction. 22.6p added
            // a flat +180 correction which fixed portrait on the selfie camera but
            // made landscape upside-down. Mirror the display rotation for the front
            // camera instead: 0->0, 90->270, 180->180, 270->90.
            if (usingFrontCamera)
            {
                return (360 - displayRotation) % 360;
            }

            return displayRotation;
        }

        private static int GetDisplayCameraRotationDegrees(bool usingFrontCamera)
        {
            try
            {
                return GetDisplayCameraRotationDegrees(
                    DisplayInformation.GetForCurrentView().CurrentOrientation,
                    usingFrontCamera);
            }
            catch
            {
                // Phones are normally used portrait; the old WinRT WebRTC backend
                // reports raw landscape sensor frames with rotation=0 on W10M.
                var rotation = 90;
                return usingFrontCamera ? (360 - rotation) % 360 : rotation;
            }
        }

        private void AttachGroupVideoOrientationTracking(VoipVideoCapture capture)
        {
            // Camera UI actions arrive on the app UI thread. Subscribe synchronously so a
            // failed/disabled camera cannot race a queued BeginOnUIThread callback and leave
            // a stale OrientationChanged handler behind.
            try
            {
                if (_groupVideoDisplayInformation != null)
                {
                    _groupVideoDisplayInformation.OrientationChanged -= OnGroupVideoOrientationChanged;
                }

                var display = DisplayInformation.GetForCurrentView();
                _groupVideoDisplayInformation = display;
                display.OrientationChanged += OnGroupVideoOrientationChanged;

                if (capture != null)
                {
                    bool usingFront;
                    lock (_groupControllerLock)
                    {
                        usingFront = _groupVideoUsingFront;
                    }

                    capture.SetRotation(GetDisplayCameraRotationDegrees(
                        display.CurrentOrientation, usingFront));
                }
            }
            catch (Exception ex)
            {
                TraceCall("group camera orientation subscribe failed: " + ex.Message);
            }
        }

        private void DetachGroupVideoOrientationTracking()
        {
            var display = _groupVideoDisplayInformation;
            _groupVideoDisplayInformation = null;
            if (display == null)
            {
                return;
            }

            try
            {
                display.OrientationChanged -= OnGroupVideoOrientationChanged;
            }
            catch
            {
            }
        }

        private void OnGroupVideoOrientationChanged(DisplayInformation sender, object args)
        {
            VoipVideoCapture capture;
            bool usingFront;
            lock (_groupControllerLock)
            {
                capture = _groupVideoCapture;
                usingFront = _groupVideoUsingFront;
            }

            if (capture == null || sender == null)
            {
                return;
            }

            try
            {
                var rotation = GetDisplayCameraRotationDegrees(
                    sender.CurrentOrientation, usingFront);
                capture.SetRotation(rotation);
                TraceCall("group camera orientation=" + sender.CurrentOrientation +
                    " rotation=" + rotation);
            }
            catch (Exception ex)
            {
                TraceCall("group camera orientation update failed: " + ex.Message);
            }
        }

        private async Task<string> PrimeCameraPermissionAsync()
        {
            var completion = new TaskCompletionSource<string>();

            // Do not initialize MediaCapture here. WebRTC must remain the only owner
            // of the camera while group-call audio already owns the microphone.
            BeginOnUIThread(async () =>
            {
                try
                {
                    var devices = await DeviceInformation.FindAllAsync(DeviceClass.VideoCapture);
                    if (devices == null || devices.Count == 0)
                    {
                        completion.TrySetResult("ERR NO_CAMERA");
                        return;
                    }

                    var front = devices.FirstOrDefault(x =>
                        x.EnclosureLocation != null &&
                        x.EnclosureLocation.Panel == Windows.Devices.Enumeration.Panel.Front)
                        ?? devices.FirstOrDefault(x => CameraNameLooksFront(x.Name));

                    var back = devices.FirstOrDefault(x =>
                        x.EnclosureLocation != null &&
                        x.EnclosureLocation.Panel == Windows.Devices.Enumeration.Panel.Back)
                        ?? devices.FirstOrDefault(x => CameraNameLooksBack(x.Name));

                    // Some Lumia firmware exposes no EnclosureLocation at all. In that
                    // case DeviceInformation normally enumerates the main camera first
                    // and the selfie camera second. Keep both so the UI can swap them.
                    if (devices.Count > 1)
                    {
                        back = back ?? devices.FirstOrDefault(x => x.Id != front?.Id) ?? devices[0];
                        front = front ?? devices.FirstOrDefault(x => x.Id != back.Id);
                    }
                    else
                    {
                        // An unlabelled single camera is the rear camera on models
                        // such as Lumia 520. Do not invent a front camera alias.
                        back = back ?? (front == null ? devices[0] : null);
                    }

                    // Keep every distinct camera id. Lumia firmware is inconsistent about
                    // EnclosureLocation, so switching must not depend on front/back labels.
                    var ids = devices
                        .Select(x => x?.Id ?? string.Empty)
                        .Where(x => !string.IsNullOrEmpty(x))
                        .Distinct(StringComparer.Ordinal)
                        .ToList();
                    bool hasFront;
                    bool hasBack;
                    bool usingFront;
                    lock (_groupControllerLock)
                    {
                        _groupVideoFrontDeviceId = front?.Id ?? string.Empty;
                        _groupVideoBackDeviceId = back?.Id ?? string.Empty;
                        _groupVideoDeviceIds.Clear();
                        _groupVideoDeviceIds.AddRange(ids);
                        // Telegram-style default: selfie/front camera first when firmware tells us.
                        _groupVideoDeviceId = !string.IsNullOrEmpty(_groupVideoFrontDeviceId)
                            ? _groupVideoFrontDeviceId
                            : devices[0].Id ?? string.Empty;
                        _groupVideoUsingFront = string.Equals(
                            _groupVideoDeviceId,
                            _groupVideoFrontDeviceId,
                            StringComparison.Ordinal);
                        hasFront = !string.IsNullOrEmpty(_groupVideoFrontDeviceId);
                        hasBack = !string.IsNullOrEmpty(_groupVideoBackDeviceId);
                        usingFront = _groupVideoUsingFront;
                    }

                    TraceCall("camera devices=" + devices.Count +
                        " front=" + hasFront +
                        " back=" + hasBack +
                        " usingFront=" + usingFront);

                    completion.TrySetResult("OK");
                }
                catch (Exception ex)
                {
                    completion.TrySetResult(
                        "ERR 0x" + ex.HResult.ToString("X8") + " " + ex.GetType().Name);
                }
            });

            return await completion.Task;
        }

        private async Task<bool> EnsureCameraPermissionAsync()
        {
            if (CameraPermissionStatus == "OK")
            {
                return true;
            }

            CameraPermissionStatus = await PrimeCameraPermissionAsync();
            TraceCall("camera enumeration check=" + CameraPermissionStatus);

            if (CameraPermissionStatus == "OK")
            {
                return true;
            }

            if (CameraPermissionStatus.IndexOf("0x80070005", StringComparison.OrdinalIgnoreCase) >= 0
                || CameraPermissionStatus.IndexOf("UnauthorizedAccessException", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                BeginOnUIThread(async () =>
                {
                    try
                    {
                        var dialog = new ContentDialog
                        {
                            Title = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText391"),
                            Content = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText392"),
                            PrimaryButtonText = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText385"),
                            SecondaryButtonText = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText386")
                        };

                        var result = await dialog.ShowAsync();
                        if (result == ContentDialogResult.Primary)
                        {
                            await Windows.System.Launcher.LaunchUriAsync(
                                new Uri("ms-settings:privacy-webcam"));
                        }
                    }
                    catch
                    {
                    }
                });
            }

            return false;
        }

        public async void Handle(UpdateCall update)
        {
            if (update == null || update.Call == null) return;

            // TDLib services are session-scoped, but multiple sessions can emit
            // call updates in this process. Never surface a call UI/notification
            // for a session other than the account currently selected by the user.
            var isSelectedSession = SessionId == SettingsService.Current.ActiveSession;

            // Proximity enumeration is only needed for a private call. Keep the
            // TDLib subscription eager for incoming-call delivery, but start the
            // hardware watcher on TDLib's callback instead of blocking MainPage
            // construction on the UI thread during every cold launch.
            if (update.Call.State is CallStatePending || update.Call.State is CallStateReady)
            {
                if (isSelectedSession) EnsureCallAudioDeviceWatcher();
                EnsureProximityWatcher();
            }

            if (_call == null || _call.Id != update.Call.Id)
            {
                _callStarted = DateTime.MinValue;

                lock (_controllerLock)
                {
                    _signalingData.Clear();
                }
            }

            _call = update.Call;
            _firstCallUpdate.TrySetResult(true);
            TraceCall("TDLib call id=" + update.Call.Id + " outgoing=" + update.Call.IsOutgoing + " state=" + update.Call.State.GetType().Name);

            // Send through the OS immediately, before queuing any foreground UI.
            // The app's overlay cannot alert the user while the phone is on Start.
            if (!update.Call.IsOutgoing && update.Call.State is CallStatePending && isSelectedSession && !_windowIsActive)
            {
                if (_incomingToastCallId != update.Call.Id)
                {
                    if (_incomingToastCallId != 0) ClearIncomingCallNotification(_incomingToastCallId);
                    try
                    {
                        Toast.ShowIncomingCall(SessionId, update.Call, CacheService.GetUser(update.Call.UserId));
                        _incomingToastCallId = update.Call.Id;
                        TraceCall("incoming call system notification shown");
                    }
                    catch (Exception ex) { TraceCall("incoming call notification failed: " + ex.Message); }
                }
            }
            else if (!update.Call.IsOutgoing && update.Call.State is CallStatePending && isSelectedSession && _windowIsActive)
            {
                // The activation event may have arrived before TDLib delivered
                // the pending call. Present it in the already-open client now.
                ClearIncomingCallNotification(update.Call.Id);
                BeginOnUIThread(() => Show(update.Call, null, _callStarted));
            }
            else if (_incomingToastCallId == update.Call.Id)
            {
                ClearIncomingCallNotification(update.Call.Id);
            }

            // Keep the display from timing out for the whole call lifecycle.
            // Proximity-driven blanking during an earpiece call remains independent.
            SetPrivateCallDisplayAwake(
                !(update.Call.State is CallStateDiscarded) &&
                !(update.Call.State is CallStateError));

            if (update.Call.State is CallStatePending pending)
            {
                if (update.Call.IsOutgoing && pending.IsCreated && pending.IsReceived)
                {
                    if (pending.IsCreated && pending.IsReceived)
                    {
                        BeginOnUIThread(() => PlayCallCue("voip_ringback.mp3", true));
                    }
                }
            }
            if (update.Call.State is CallStateReady ready)
            {
                if (!isSelectedSession)
                {
                    TraceCall("call UI/native start skipped for inactive session=" + SessionId);
                    return;
                }

                // Persist an explicit receiver route before tgcalls receives its
                // descriptor. An unset communications default can map to the
                // loudspeaker on Lumia audio drivers.
                await RefreshCallAudioOutputsAsync();

                var user = CacheService.GetUser(update.Call.UserId);
                if (user == null)
                {
                    return;
                }

                var call_packet_timeout_ms = CacheService.Options.CallPacketTimeoutMs;
                var call_connect_timeout_ms = CacheService.Options.CallConnectTimeoutMs;

                VoipManager oldController = null;
                lock (_controllerLock)
                {
                    oldController = _controller;
                    _controller = null;
                }

                if (oldController != null)
                {
                    oldController.SetSignalingDataEmitted(null);
                    oldController.Stop();
                }

                var selectedVersion = ready.Protocol.LibraryVersions != null
                    ? ready.Protocol.LibraryVersions.FirstOrDefault()
                    : null;

                if (string.IsNullOrEmpty(selectedVersion))
                {
                    selectedVersion = CallProtocolFactory.GetPreferredLibraryVersion();
                }

                var descriptor = new VoipDescriptor
                {
                    Version = selectedVersion ?? string.Empty,
                    CustomParameters = ready.CustomParameters ?? string.Empty,
                    InitializationTimeout = call_packet_timeout_ms / 1000.0,
                    ReceiveTimeout = call_connect_timeout_ms / 1000.0,
                    Servers = CallProtocolFactory.CreateServers(ready.Servers),
                    EncryptionKey = ready.EncryptionKey,
                    IsOutgoing = update.Call.IsOutgoing,
                    EnableP2p = ready.Protocol.UdpP2p && ready.AllowP2p,
                    AudioInputId = SettingsService.Current.VoIP.InputDevice ?? string.Empty,
                    AudioOutputId = SettingsService.Current.VoIP.OutputDevice ?? string.Empty
                };

                var manager = new VoipManager();

                manager.StateUpdated += (sender, state) =>
                {
                    TraceCall("native state=" + state);

                    BeginOnUIThread(() =>
                    {
                        if (state == VoipReadyState.WaitInit || state == VoipReadyState.WaitInitAck)
                        {
                            PlayCallCue("voip_connecting.mp3", false);
                        }
                        else if (state == VoipReadyState.Established)
                        {
                            _callStarted = DateTime.Now;
                            StopCallCue();
                        }
                    });
                };

                manager.SetSignalingDataEmitted(data =>
                {
                    TraceCall("signaling tx bytes=" + (data == null ? 0 : data.Length));
                    ProtoService.Send(new SendCallSignalingData(update.Call.Id, data));
                });

                // Permission was already checked before CreateCall / AcceptCall.
                // Do NOT open a temporary MediaCapture again here: on W10M the
                // extra open/close right before WebRTC startup can keep Core Audio
                // busy and delays native signaling/audio initialization.
                TraceCall("starting tgcalls version=" + descriptor.Version + " servers=" + descriptor.Servers.Count);
                manager.Start(descriptor);

                VoipVideoOutputSink pendingRemoteVideoSink;
                lock (_controllerLock)
                {
                    pendingRemoteVideoSink = _privateRemoteVideoSink;
                }
                try
                {
                    manager.SetIncomingVideoOutput(pendingRemoteVideoSink);
                }
                catch (Exception ex)
                {
                    TraceCall("private remote video initial attach failed: " + ex.Message);
                }

                lock (_controllerLock)
                {
                    _controller = manager;

                    while (_signalingData.Count > 0)
                    {
                        var queuedSignalingData = _signalingData.Dequeue();
                        _controller.ReceiveSignalingData(queuedSignalingData);
                    }
                }

                BeginOnUIThread(() =>
                {
                    if (SessionId == SettingsService.Current.ActiveSession)
                    {
                        Show(update.Call, manager, _callStarted);
                    }
                    else
                    {
                        TraceCall("call UI skipped after account changed during setup");
                    }
                    if (update.Call.IsVideo)
                    {
                        _ = SetPrivateCallVideoEnabledAsync(true);
                    }
                });
            }
            else if (update.Call.State is CallStateDiscarded discarded)
            {
                VoipManager controller = null;
                lock (_controllerLock)
                {
                    controller = _controller;
                    _signalingData.Clear();
                }

                if (controller != null)
                {
                    // Keep end-of-call native microphone/transport state locally for one-way audio reports.
                    try { TraceCall("private native final diagnostics: " + controller.GetDebugInfo()); }
                    catch (Exception ex) { TraceCall("private final diagnostics failed: " + ex.GetType().Name); }
                }

                if (discarded.NeedDebugInformation && controller != null)
                {
                    ProtoService.Send(new SendCallDebugInformation(new InputCallDiscarded(update.Call.Id), controller.GetDebugInfo()));
                }

                if (discarded.NeedRating)
                {
                    BeginOnUIThread(async () => await SendRatingAsync(update.Call.Id));
                }

                if (controller != null)
                {
                    await SetPrivateCallVideoEnabledAsync(false);
                    try { controller.SetIncomingVideoOutput(null); } catch { }
                    controller.SetSignalingDataEmitted(null);
                    controller.Stop();
                }

                lock (_controllerLock)
                {
                    if (_controller == controller)
                    {
                        _controller = null;
                    }
                }

                _call = null;
            }

            await Dispatcher.DispatchAsync(() =>
            {
                switch (update.Call.State)
                {
                    case CallStateDiscarded discarded:
                        if (update.Call.IsOutgoing && discarded.Reason is CallDiscardReasonDeclined)
                        {
                            PlayCallCue("voip_busy.mp3", true);

                            Show(update.Call, null, _callStarted);
                        }
                        else
                        {
                            StopCallCue();

                            Hide();
                        }
                        break;
                    case CallStateError error:
                        Hide();
                        break;
                    default:
                        Show(update.Call, null, _callStarted);
                        break;
                }
            });
        }

        public void Handle(UpdateNewCallSignalingData update)
        {
            var call = _call;
            if (call == null || call.Id != update.CallId)
            {
                return;
            }

            // TDLib projects UpdateNewCallSignalingData.Data as IList<byte>, while
            // the WinRT tgcalls surface takes a byte[]. Normalize once here so
            // ReceiveSignalingData and the pending queue always use the native shape.
            var data = update.Data == null ? null : update.Data.ToArray();
            TraceCall("signaling rx bytes=" + (data == null ? 0 : data.Length));

            lock (_controllerLock)
            {
                if (_controller != null)
                {
                    _controller.ReceiveSignalingData(data);
                }
                else if (data != null)
                {
                    _signalingData.Enqueue(data);
                }
            }
        }

        private void ClearIncomingCallNotification(int callId)
        {
            try { Toast.RemoveIncomingCall(SessionId, callId); }
            catch (Exception ex) { TraceCall("incoming call notification removal failed: " + ex.Message); }
            if (_incomingToastCallId == callId) _incomingToastCallId = 0;
        }

        public async Task HandleIncomingCallActionAsync(int callId, bool answer)
        {
            // A toast can cold-start the session before TDLib delivers its call.
            // Wait for that update, but never discard an unverified call ID.
            if (callId <= 0) return;
            if (_call == null && !_firstCallUpdate.Task.IsCompleted)
            {
                await Task.WhenAny(_firstCallUpdate.Task, Task.Delay(5000));
            }
            var call = _call;
            // Old notification actions must never affect a different or connected call.
            if (call == null || call.Id != callId || call.IsOutgoing || !(call.State is CallStatePending)) return;
            if (answer && !await EnsureMicrophonePermissionAsync()) return;
            call = _call;
            if (call == null || call.Id != callId || call.IsOutgoing || !(call.State is CallStatePending)) return;
            var result = answer
                ? await ProtoService.SendAsync(new AcceptCall(callId, CallProtocolFactory.CreateModern()))
                : await ProtoService.SendAsync(new DiscardCall(callId, false, string.Empty, 0, false, 0));
            if (result is Ok) ClearIncomingCallNotification(callId);
            else if (result is Error error) TraceCall("incoming call action failed: " + error.Code + " " + error.Message);
        }

        [System.Diagnostics.Conditional("DEBUG"), System.Diagnostics.Conditional("AMUGRAM_DIAGNOSTICS")]
        private void TraceCall(string message)
        {
#if DEBUG || AMUGRAM_DIAGNOSTICS
            try
            {
                var folder = Path.Combine(ApplicationData.Current.LocalFolder.Path, $"{SessionId}");
                Directory.CreateDirectory(folder);
                System.IO.File.AppendAllText(
                    Path.Combine(folder, "tgcalls-managed.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " " + message + Environment.NewLine);
            }
            catch
            {
            }
#endif
        }

        private async Task SendRatingAsync(int callId)
        {
            var dialog = new CallRatingPopup();

            var confirm = await dialog.ShowQueuedAsync();
            if (confirm == ContentDialogResult.Primary)
            {
                // We need updates here
                //await ProtoService.SendAsync(new SendCallRating(callId, dialog.Rating, dialog.Rating >= 1 && dialog.Rating <= 4 ? dialog.Comment : string.Empty));

                if (dialog.IncludeDebugLogs && dialog.Rating <= 3)
                {
                    var file = await ApplicationData.Current.LocalFolder.TryGetItemAsync(Path.Combine($"{SessionId}", $"voip{callId}.txt")) as StorageFile;
                    if (file == null)
                    {
                        return;
                    }

                    var chat = await ProtoService.SendAsync(new CreatePrivateChat(4244000, false)) as Chat;
                    if (chat == null)
                    {
                        return;
                    }

                    ProtoService.Send(new SendMessage(chat.Id, null, null, Amugram.Common.TdExtensions.CreateLegacyMessageSendOptions(false, false, null), null, new InputMessageDocument(new InputDocument(new InputFileLocal(file.Path), null, false), null)));
                }
            }
        }

        public Call ActiveCall
        {
            get
            {
                return _call;
            }
        }

        public int ActiveGroupCallId
        {
            get
            {
                lock (_groupControllerLock)
                {
                    return _groupController != null ? _groupCallId : 0;
                }
            }
        }

        public long ActiveGroupChatId
        {
            get
            {
                lock (_groupControllerLock)
                {
                    return _groupController != null ? _groupChatId : 0;
                }
            }
        }

        public GroupCall ActiveGroupCall
        {
            get
            {
                lock (_groupControllerLock)
                {
                    return _activeGroupCall;
                }
            }
        }

        public GroupCallParticipant ActiveGroupSpeaker
        {
            get
            {
                lock (_groupControllerLock)
                {
                    // Prefer the held native/TDLib speaker, but never ignore TDLib's
                    // own IsSpeaking flag. Modern Amugram renders that flag directly.
                    return _activeGroupSpeaker ?? _activeGroupParticipants.Values.FirstOrDefault(x =>
                        x != null &&
                        x.IsSpeaking &&
                        !x.IsMutedForAllUsers &&
                        !x.IsMutedForCurrentUser);
                }
            }
        }

        public IReadOnlyList<GroupCallParticipant> ActiveGroupParticipants
        {
            get
            {
                lock (_groupControllerLock)
                {
                    return _activeGroupParticipants.Values
                        .Where(x => x != null && !string.IsNullOrEmpty(x.Order))
                        .OrderByDescending(x => x.Order, StringComparer.Ordinal)
                        .ToList();
                }
            }
        }

        public bool IsGroupCallMuted
        {
            get
            {
                lock (_groupControllerLock)
                {
                    return _groupController?.IsMuted ?? true;
                }
            }
        }

        public bool IsPrivateCallVideoEnabled
        {
            get
            {
                lock (_controllerLock)
                {
                    return _controller != null && _privateVideoCapture != null && !_privateVideoFailed
                        && (ApiInfo.IsFullExperience || _privateVideoCapture.CapturedFrameCount > 0);
                }
            }
        }

        public bool CanSwitchPrivateCallCamera
        {
            get
            {
                bool hasCapture;
                lock (_controllerLock)
                {
                    hasCapture = _privateVideoCapture != null;
                }

                if (!hasCapture) return false;
                lock (_groupControllerLock)
                {
                    return _groupVideoDeviceIds.Count > 1;
                }
            }
        }

        public bool IsPrivateCallUsingFrontCamera
        {
            get
            {
                lock (_controllerLock)
                {
                    return _privateVideoUsingFront;
                }
            }
        }

        public void SetPrivateCallLocalVideoOutput(VoipVideoOutputSink sink)
        {
            VoipVideoCapture capture;
            lock (_controllerLock)
            {
                _privateLocalVideoSink = sink;
                capture = _privateVideoCapture;
            }

            try
            {
                capture?.SetOutput(sink);
            }
            catch (Exception ex)
            {
                TraceCall("private local preview attach failed: " + ex.Message);
            }
        }

        public void SetPrivateCallRemoteVideoOutput(VoipVideoOutputSink sink)
        {
            VoipManager controller;
            lock (_controllerLock)
            {
                _privateRemoteVideoSink = sink;
                controller = _controller;
            }

            try
            {
                controller?.SetIncomingVideoOutput(sink);
            }
            catch (Exception ex)
            {
                TraceCall("private remote video attach failed: " + ex.Message);
            }
        }

        private void AttachPrivateVideoOrientationTracking(VoipVideoCapture capture)
        {
            try
            {
                if (_privateVideoDisplayInformation != null)
                {
                    _privateVideoDisplayInformation.OrientationChanged -= OnPrivateVideoOrientationChanged;
                }

                var display = DisplayInformation.GetForCurrentView();
                _privateVideoDisplayInformation = display;
                display.OrientationChanged += OnPrivateVideoOrientationChanged;
                capture?.SetRotation(GetDisplayCameraRotationDegrees(display.CurrentOrientation, _privateVideoUsingFront));
            }
            catch (Exception ex)
            {
                TraceCall("private camera orientation subscribe failed: " + ex.Message);
            }
        }

        private void DetachPrivateVideoOrientationTracking()
        {
            var display = _privateVideoDisplayInformation;
            _privateVideoDisplayInformation = null;
            if (display == null)
            {
                return;
            }

            try
            {
                display.OrientationChanged -= OnPrivateVideoOrientationChanged;
            }
            catch
            {
            }
        }

        private void OnPrivateVideoOrientationChanged(DisplayInformation sender, object args)
        {
            VoipVideoCapture capture;
            bool usingFront;
            lock (_controllerLock)
            {
                capture = _privateVideoCapture;
                usingFront = _privateVideoUsingFront;
            }

            if (capture == null || sender == null)
            {
                return;
            }

            try
            {
                capture.SetRotation(GetDisplayCameraRotationDegrees(sender.CurrentOrientation, usingFront));
            }
            catch (Exception ex)
            {
                TraceCall("private camera orientation update failed: " + ex.Message);
            }
        }

        public async Task<bool> SetPrivateCallVideoEnabledAsync(bool enabled)
        {
            // Automatic start and a quick tap can otherwise open two camera owners.
            using (await _privateVideoOperationLock.WaitAsync())
            {
                return await SetPrivateCallVideoEnabledCoreAsync(enabled);
            }
        }

        private async Task<bool> SetPrivateCallVideoEnabledCoreAsync(bool enabled)
        {
            VoipManager controller;
            VoipVideoCapture oldCapture;

            lock (_controllerLock)
            {
                controller = _controller;
                oldCapture = _privateVideoCapture;
            }

            if (controller == null)
            {
                return false;
            }

            if (!enabled)
            {
                lock (_controllerLock)
                {
                    oldCapture = _privateVideoCapture;
                    _privateVideoCapture = null;
                }

                try { controller.SetVideoCapture(null); } catch { }
                DetachPrivateVideoOrientationTracking();

                if (oldCapture != null)
                {
                    try { oldCapture.SetOutput(null); } catch { }
                    try { oldCapture.FatalErrorOccurred -= OnPrivateVideoFatalError; } catch { }
                    try { oldCapture.SetState(VoipVideoState.Inactive); } catch { }
                    try { oldCapture.Stop(); } catch { }
                }

                TraceCall("private camera disabled");
                return true;
            }

            if (oldCapture != null)
            {
                return true;
            }

            if (!controller.SupportsVideo)
            {
                TraceCall("private camera rejected: tgcalls reports video unsupported");
                return false;
            }

            if (!await EnsureCameraPermissionAsync())
            {
                return false;
            }

            string deviceId;
            bool usingFront;
            lock (_groupControllerLock)
            {
                deviceId = !string.IsNullOrEmpty(_groupVideoFrontDeviceId)
                    ? _groupVideoFrontDeviceId
                    : _groupVideoDeviceIds.FirstOrDefault() ?? string.Empty;
                usingFront = !string.IsNullOrEmpty(_groupVideoFrontDeviceId) &&
                    string.Equals(deviceId, _groupVideoFrontDeviceId, StringComparison.Ordinal);
            }

            VoipVideoCapture capture = null;
            try
            {
                capture = new VoipVideoCapture(deviceId ?? string.Empty);
                capture.FatalErrorOccurred += OnPrivateVideoFatalError;
                capture.SetPreferredAspectRatio(0.0f);
                capture.SetRotation(GetDisplayCameraRotationDegrees(usingFront));

                VoipVideoOutputSink localSink;
                lock (_controllerLock)
                {
                    if (_controller != controller || _privateVideoCapture != null)
                    {
                        capture.FatalErrorOccurred -= OnPrivateVideoFatalError;
                        capture.Stop();
                        return _privateVideoCapture != null;
                    }

                    _privateVideoUsingFront = usingFront;
                    _privateVideoFailed = false;
                    _privateVideoCapture = capture;
                    localSink = _privateLocalVideoSink;
                }

                controller.SetVideoCapture(capture);
                capture.SetOutput(localSink);
                AttachPrivateVideoOrientationTracking(capture);
                capture.SetState(VoipVideoState.Active);
                if (!ApiInfo.IsFullExperience && !await CameraStartProbe.WaitAsync(
                    () => capture.CapturedFrameCount,
                    () =>
                    {
                        lock (_controllerLock)
                        {
                            return _controller == controller && _privateVideoCapture == capture && !_privateVideoFailed;
                        }
                    }, TimeSpan.FromSeconds(5)))
                {
                    TraceCall("private camera no frames: count=" + capture.CapturedFrameCount
                        + " size=" + capture.CapturedWidth + "x" + capture.CapturedHeight);
                    throw new InvalidOperationException("Camera did not produce frames.");
                }
                TraceCall("private camera enabled front=" + usingFront + " device=" + (!string.IsNullOrEmpty(deviceId))
                    + " frames=" + capture.CapturedFrameCount + " size=" + capture.CapturedWidth + "x" + capture.CapturedHeight);
                return true;
            }
            catch (Exception ex)
            {
                TraceCall("private camera enable failed: 0x" + ex.HResult.ToString("X8") + " " + ex.Message);
                if (!_privateCameraSourcesTraced)
                {
                    _privateCameraSourcesTraced = true;
                    _ = TraceCameraSourcesAsync();
                }
                lock (_controllerLock)
                {
                    if (_privateVideoCapture == capture)
                    {
                        try { controller.SetVideoCapture(null); } catch { }
                    }
                }
                DetachPrivateVideoOrientationTracking();
                if (capture != null)
                {
                    try { capture.FatalErrorOccurred -= OnPrivateVideoFatalError; } catch { }
                    try { capture.Stop(); } catch { }
                }
                lock (_controllerLock)
                {
                    if (_privateVideoCapture == capture)
                    {
                        _privateVideoCapture = null;
                    }
                }
                return false;
            }
        }

        public async Task<bool> SwitchPrivateCallCameraAsync()
        {
            using (await _privateVideoOperationLock.WaitAsync())
            {
                return await SwitchPrivateCallCameraCoreAsync();
            }
        }

        private async Task<bool> SwitchPrivateCallCameraCoreAsync()
        {
            VoipVideoCapture capture;
            string currentId;
            string targetId;
            bool targetUsingFront;
            bool currentUsingFront;

            lock (_controllerLock)
            {
                if (_privateVideoSwitchInProgress || _privateVideoCapture == null)
                {
                    return false;
                }

                capture = _privateVideoCapture;
                currentUsingFront = _privateVideoUsingFront;
                currentId = null;
            }

            lock (_groupControllerLock)
            {
                if (_groupVideoDeviceIds.Count < 2)
                {
                    return false;
                }

                currentId = currentUsingFront ? _groupVideoFrontDeviceId : _groupVideoBackDeviceId;

                if (currentUsingFront && !string.IsNullOrEmpty(_groupVideoBackDeviceId))
                {
                    targetId = _groupVideoBackDeviceId;
                    targetUsingFront = false;
                }
                else if (!currentUsingFront && !string.IsNullOrEmpty(_groupVideoFrontDeviceId))
                {
                    targetId = _groupVideoFrontDeviceId;
                    targetUsingFront = true;
                }
                else
                {
                    targetId = _groupVideoDeviceIds.FirstOrDefault(x => !string.Equals(x, currentId, StringComparison.Ordinal));
                    targetUsingFront = string.Equals(targetId, _groupVideoFrontDeviceId, StringComparison.Ordinal);
                }

                if (string.IsNullOrEmpty(targetId))
                {
                    return false;
                }
            }

            lock (_controllerLock)
            {
                if (_privateVideoCapture != capture || _privateVideoSwitchInProgress)
                {
                    return false;
                }
                _privateVideoSwitchInProgress = true;
            }

            try
            {
                var beforeFrames = capture.CapturedFrameCount;
                TraceCall("private camera switch begin front=" + currentUsingFront + "->" + targetUsingFront
                    + " frames=" + beforeFrames);
                DetachPrivateVideoOrientationTracking();
                capture.SetRotation(GetDisplayCameraRotationDegrees(targetUsingFront));
                capture.SwitchToDevice(targetId);
                await Task.Delay(1500);

                lock (_controllerLock)
                {
                    if (_controller == null || _privateVideoCapture != capture || _privateVideoFailed)
                    {
                        return false;
                    }
                }

                var targetFrames = capture.CapturedFrameCount;
                if (targetFrames < beforeFrames + 4)
                {
                    TraceCall("private camera switch no frames target=" + targetUsingFront
                        + " before=" + beforeFrames + " after=" + targetFrames + "; rollback");

                    var rollbackBeforeFrames = capture.CapturedFrameCount;
                    capture.SetRotation(GetDisplayCameraRotationDegrees(currentUsingFront));
                    capture.SwitchToDevice(currentId ?? string.Empty);
                    await Task.Delay(1500);

                    var rollbackFrames = capture.CapturedFrameCount;
                    lock (_controllerLock)
                    {
                        if (_privateVideoCapture != capture || _privateVideoFailed)
                        {
                            return false;
                        }
                    }

                    if (rollbackFrames >= rollbackBeforeFrames + 4)
                    {
                        AttachPrivateVideoOrientationTracking(capture);
                        TraceCall("private camera switch rolled back frames=" + rollbackBeforeFrames + "->" + rollbackFrames);
                        return false;
                    }

                    TraceCall("private camera rollback failed frames=" + rollbackBeforeFrames + "->" + rollbackFrames
                        + "; disabling local video");
                    await SetPrivateCallVideoEnabledCoreAsync(false);
                    return false;
                }

                lock (_controllerLock)
                {
                    if (_privateVideoCapture != capture || _privateVideoFailed)
                    {
                        return false;
                    }
                    _privateVideoUsingFront = targetUsingFront;
                }

                AttachPrivateVideoOrientationTracking(capture);
                TraceCall("private camera switched front=" + targetUsingFront
                    + " frames=" + beforeFrames + "->" + targetFrames
                    + " size=" + capture.CapturedWidth + "x" + capture.CapturedHeight);
                return true;
            }
            catch (Exception ex)
            {
                TraceCall("private camera switch failed: " + ex.Message);
                return false;
            }
            finally
            {
                lock (_controllerLock)
                {
                    _privateVideoSwitchInProgress = false;
                }
            }
        }

        public bool FocusPrivateCallCamera(double normalizedX, double normalizedY)
        {
            VoipVideoCapture capture;
            bool usingFront;
            lock (_controllerLock)
            {
                capture = _privateVideoCapture;
                usingFront = _privateVideoUsingFront;
            }

            if (capture == null)
            {
                return false;
            }

            var x = Math.Max(0.0, Math.Min(1.0, normalizedX));
            var y = Math.Max(0.0, Math.Min(1.0, normalizedY));
            if (usingFront)
            {
                x = 1.0 - x;
            }

            var rotation = GetDisplayCameraRotationDegrees(usingFront);
            double rawX;
            double rawY;
            switch (rotation)
            {
                case 90: rawX = y; rawY = 1.0 - x; break;
                case 180: rawX = 1.0 - x; rawY = 1.0 - y; break;
                case 270: rawX = 1.0 - y; rawY = x; break;
                default: rawX = x; rawY = y; break;
            }

            try
            {
                return capture.FocusAt((float)rawX, (float)rawY);
            }
            catch (Exception ex)
            {
                TraceCall("private tap focus failed: " + ex.Message);
                return false;
            }
        }

        private async Task TraceCameraSourcesAsync()
        {
            // Read metadata only: opening a second MediaCapture would compete
            // with the existing WebRTC camera/microphone owner on W10M.
            try
            {
                var access = DeviceAccessInformation.CreateFromDeviceClass(DeviceClass.VideoCapture);
                TraceCall("camera access status=" + access.CurrentStatus);
                var query = Windows.Media.Capture.Frames.MediaFrameSourceGroup.FindAllAsync().AsTask();
                if (await Task.WhenAny(query, Task.Delay(5000)) != query)
                {
                    _ = query.ContinueWith(t => { var ignored = t.Exception; },
                        TaskContinuationOptions.OnlyOnFaulted);
                    TraceCall("camera source metadata query timed out");
                    return;
                }
                var groups = await query;
                TraceCall("camera source groups=" + groups.Count);
                var groupIndex = 0;
                foreach (var group in groups)
                {
                    foreach (var info in group.SourceInfos)
                    {
                        TraceCall("camera source group=" + groupIndex
                            + " kind=" + info.SourceKind + " stream=" + info.MediaStreamType);
                    }
                    groupIndex++;
                }
            }
            catch (Exception ex)
            {
                TraceCall("camera source metadata failed: 0x" + ex.HResult.ToString("X8") + " " + ex.GetType().Name);
            }
        }

        private void OnPrivateVideoFatalError(VoipCaptureBase sender, object args)
        {
            lock (_controllerLock)
            {
                // Late events from a stopped owner must not disable the new camera.
                if (_privateVideoCapture != sender) return;
                _privateVideoFailed = true;
            }
            BeginOnUIThread(async () =>
            {
                using (await _privateVideoOperationLock.WaitAsync())
                {
                    lock (_controllerLock)
                    {
                        if (_privateVideoCapture != sender) return;
                    }
                    TraceCall("private camera fatal error");
                    await SetPrivateCallVideoEnabledCoreAsync(false);
                }
            });
        }

        public bool IsGroupCallVideoEnabled
        {
            get
            {
                lock (_groupControllerLock)
                {
                    return _groupController != null && _groupVideoCapture != null;
                }
            }
        }

        public bool CanSwitchGroupCallCamera
        {
            get
            {
                lock (_groupControllerLock)
                {
                    return _groupVideoCapture != null && _groupVideoDeviceIds.Count > 1;
                }
            }
        }

        public bool IsGroupCallUsingFrontCamera
        {
            get
            {
                lock (_groupControllerLock)
                {
                    return _groupVideoUsingFront;
                }
            }
        }

        // Phase22.6u: local camera preview reuses the exact frames already captured
        // for tgcalls. The native capture wrapper keeps its diagnostics probe installed
        // and fans frames out to this optional sink.
        public void SetGroupCallLocalVideoOutput(VoipVideoOutputSink sink)
        {
            VoipVideoCapture capture;
            lock (_groupControllerLock)
            {
                _groupLocalVideoSink = sink;
                capture = _groupVideoCapture;
            }

            try
            {
                capture?.SetOutput(sink);
            }
            catch (Exception ex)
            {
                TraceCall("group local preview attach failed: " + ex.Message);
            }
        }

        public bool SetGroupCallRemoteVideoOutput(
            GroupCallParticipant participant,
            VoipVideoOutputSink sink)
        {
            if (participant == null || participant.VideoInfo == null ||
                sink == null || string.IsNullOrEmpty(participant.VideoInfo.EndpointId))
            {
                ClearGroupCallRemoteVideoOutput();
                return false;
            }

            VoipGroupManager controller;
            lock (_groupControllerLock)
            {
                controller = _groupController;
            }
            if (controller == null)
            {
                return false;
            }

            try
            {
                var sourceGroups = new List<VoipVideoSourceGroup>();
                if (participant.VideoInfo.SourceGroups != null)
                {
                    foreach (var group in participant.VideoInfo.SourceGroups)
                    {
                        sourceGroups.Add(new VoipVideoSourceGroup(
                            group.Semantics,
                            group.SourceIds != null
                                ? group.SourceIds.ToList()
                                : new List<int>()));
                    }
                }

                long participantId = 0;
                if (participant.ParticipantId is MessageSenderUser user)
                {
                    participantId = user.UserId;
                }
                else if (participant.ParticipantId is MessageSenderChat chat)
                {
                    participantId = chat.ChatId;
                }

                var channel = new VoipVideoChannelInfo(
                    participant.AudioSourceId,
                    participantId,
                    participant.VideoInfo.EndpointId,
                    sourceGroups,
                    VoipVideoChannelQuality.Medium,
                    VoipVideoChannelQuality.Full);

                // Request first, then connect the visual. GroupInstanceCustomImpl keeps
                // the output as a weak sink, so destroying the UI sink cleanly detaches.
                controller.SetRequestedVideoChannels(
                    new List<VoipVideoChannelInfo> { channel });
                controller.AddIncomingVideoOutput(
                    participant.VideoInfo.EndpointId, sink);

                TraceCall("group remote video requested endpoint=" +
                    participant.VideoInfo.EndpointId);
                return true;
            }
            catch (Exception ex)
            {
                TraceCall("group remote video attach failed: " + ex.Message);
                return false;
            }
        }

        public void ClearGroupCallRemoteVideoOutput()
        {
            VoipGroupManager controller;
            lock (_groupControllerLock)
            {
                controller = _groupController;
            }

            if (controller == null)
            {
                return;
            }

            try
            {
                controller.SetRequestedVideoChannels(new List<VoipVideoChannelInfo>());
            }
            catch (Exception ex)
            {
                TraceCall("group remote video clear failed: " + ex.Message);
            }
        }

        public bool FocusGroupCallCamera(double normalizedX, double normalizedY)
        {
            VoipVideoCapture capture;
            bool usingFront;
            lock (_groupControllerLock)
            {
                capture = _groupVideoCapture;
                usingFront = _groupVideoUsingFront;
            }

            if (capture == null)
            {
                return false;
            }

            var x = Math.Max(0.0, Math.Min(1.0, normalizedX));
            var y = Math.Max(0.0, Math.Min(1.0, normalizedY));

            // The selfie preview is mirrored for the user, while ROI coordinates
            // address the physical sensor. Undo the visual mirror first.
            if (usingFront)
            {
                x = 1.0 - x;
            }

            var rotation = GetDisplayCameraRotationDegrees(usingFront);
            double rawX;
            double rawY;
            switch (rotation)
            {
                case 90:
                    rawX = y;
                    rawY = 1.0 - x;
                    break;
                case 180:
                    rawX = 1.0 - x;
                    rawY = 1.0 - y;
                    break;
                case 270:
                    rawX = 1.0 - y;
                    rawY = x;
                    break;
                default:
                    rawX = x;
                    rawY = y;
                    break;
            }

            try
            {
                return capture.FocusAt((float)rawX, (float)rawY);
            }
            catch (Exception ex)
            {
                TraceCall("group tap focus failed: " + ex.Message);
                return false;
            }
        }

        private static string GetGroupCallParticipantKey(MessageSender sender)
        {
            if (sender is MessageSenderUser user)
            {
                return "u:" + user.UserId;
            }

            if (sender is MessageSenderChat chat)
            {
                return "c:" + chat.ChatId;
            }

            return sender?.ToString() ?? string.Empty;
        }

        private void RaiseGroupCallStateChanged()
        {
            GroupCallStateChanged?.Invoke(this, EventArgs.Empty);
        }

        private void MarkActiveGroupSpeaker(GroupCallParticipant participant, VoipGroupManager expectedController = null)
        {
            if (participant == null)
            {
                return;
            }

            var key = GetGroupCallParticipantKey(participant.ParticipantId);
            if (string.IsNullOrEmpty(key))
            {
                return;
            }

            var timestamp = DateTime.UtcNow;
            bool changed = false;

            lock (_groupControllerLock)
            {
                if (_groupController == null ||
                    (expectedController != null && _groupController != expectedController))
                {
                    return;
                }

                var oldKey = GetGroupCallParticipantKey(_activeGroupSpeaker?.ParticipantId);
                _activeGroupSpeaker = participant;
                _activeGroupSpeakerLastActivityUtc = timestamp;
                changed = !string.Equals(oldKey, key, StringComparison.Ordinal);
            }

            if (changed)
            {
                BeginOnUIThread(() => RaiseGroupCallStateChanged());
            }

            _ = ClearActiveGroupSpeakerAfterHoldAsync(key, timestamp, expectedController);
        }

        private async Task ClearActiveGroupSpeakerAfterHoldAsync(
            string participantKey,
            DateTime activityTimestamp,
            VoipGroupManager expectedController)
        {
            await Task.Delay(ActiveGroupSpeakerHoldMilliseconds);

            bool changed = false;

            lock (_groupControllerLock)
            {
                if (_groupController == null ||
                    (expectedController != null && _groupController != expectedController) ||
                    _activeGroupSpeaker == null ||
                    !string.Equals(
                        GetGroupCallParticipantKey(_activeGroupSpeaker.ParticipantId),
                        participantKey,
                        StringComparison.Ordinal) ||
                    _activeGroupSpeakerLastActivityUtc != activityTimestamp)
                {
                    return;
                }

                _activeGroupSpeaker = null;
                changed = true;
            }

            if (changed)
            {
                BeginOnUIThread(() => RaiseGroupCallStateChanged());
            }
        }

        public async Task<bool> SetGroupCallMutedAsync(bool muted)
        {
            VoipGroupManager controller;
            int groupCallId;

            lock (_groupControllerLock)
            {
                controller = _groupController;
                groupCallId = _groupCallId;
            }

            if (controller == null || groupCallId == 0)
            {
                return false;
            }

            var previous = controller.IsMuted;

            try
            {
                // Apply locally first so the microphone state changes immediately.
                controller.IsMuted = muted;

                // Our Phase22 join path currently always joins as the account itself,
                // so the TDLib participant id is the same MessageSenderUser alias.
                var participant = new MessageSenderUser(CacheService.Options.MyId);
                var response = await ProtoService.SendAsync(
                    new ToggleGroupCallParticipantIsMuted(
                        groupCallId,
                        participant,
                        muted));

                if (response is Error error)
                {
                    if (_groupController == controller)
                    {
                        controller.IsMuted = previous;
                    }

                    await MessagePopup.ShowAsync(
                        Amugram.Services.LocaleService.Current.GetString("Additional.BackportText393") + error.Message,
                        Strings.Resources.AppName,
                        Strings.Resources.OK);

                    return false;
                }

                RaiseGroupCallStateChanged();
                return true;
            }
            catch (Exception ex)
            {
                if (_groupController == controller)
                {
                    controller.IsMuted = previous;
                }

                await MessagePopup.ShowAsync(
                    Amugram.Services.LocaleService.Current.GetString("Additional.BackportText394") + ex.Message,
                    Strings.Resources.AppName,
                    Strings.Resources.OK);

                return false;
            }
        }

        public async Task<bool> SetGroupCallVideoEnabledAsync(bool enabled)
        {
            VoipGroupManager controller;
            VoipVideoCapture currentCapture;
            int groupCallId;

            lock (_groupControllerLock)
            {
                controller = _groupController;
                currentCapture = _groupVideoCapture;
                groupCallId = _groupCallId;
            }

            if (controller == null || groupCallId == 0)
            {
                return false;
            }

            if (enabled == (currentCapture != null))
            {
                return true;
            }

            if (enabled)
            {
                if (!await EnsureCameraPermissionAsync())
                {
                    await MessagePopup.ShowAsync(
                        Amugram.Services.LocaleService.Current.GetString("Additional.BackportText395"),
                        Strings.Resources.AppName,
                        Strings.Resources.OK);
                    return false;
                }

                VoipVideoCapture capture = null;
                try
                {
                    // Use the exact UWP camera id. Phase22.6g's ARM32 capturer bypasses
                    // WebRTC DeviceInfo capability probing because that path opens a second
                    // MediaCapture (and historically asks for AudioAndVideo while the group
                    // call already owns the microphone).
                    capture = new VoipVideoCapture(_groupVideoDeviceId ?? string.Empty);

                    lock (_groupControllerLock)
                    {
                        if (_groupController != controller || _groupCallId != groupCallId)
                        {
                            capture.Stop();
                            return false;
                        }

                        // Publish the wrapper before subscribing. Native capture can report
                        // a remembered fatal error synchronously as the event is attached.
                        _groupVideoCapture = capture;
                    }

                    capture.FatalErrorOccurred += OnGroupVideoFatalError;
                    // Do not crop camera frames on the Lumia. Phase22.6j forced 16:9, which
                    // turned a VGA fallback into an extra I420 CropAndScale on ARM32 and
                    // made an already constrained camera path softer and slower. Let the
                    // receiver crop/fit the native camera aspect instead.
                    capture.SetPreferredAspectRatio(0.0f);
                    capture.SetRotation(GetDisplayCameraRotationDegrees(_groupVideoUsingFront));
                    capture.SetState(VoipVideoState.Active);

                    VoipVideoOutputSink localSink;
                    lock (_groupControllerLock)
                    {
                        localSink = _groupLocalVideoSink;
                    }
                    if (localSink != null)
                    {
                        capture.SetOutput(localSink);
                    }

                    controller.SetVideoCapture(capture);
                    AttachGroupVideoOrientationTracking(capture);

                    var response = await ProtoService.SendAsync(
                        new ToggleGroupCallIsMyVideoEnabled(groupCallId, true));

                    if (response is Error error)
                    {
                        controller.SetVideoCapture(null);
                        DetachGroupVideoOrientationTracking();

                        lock (_groupControllerLock)
                        {
                            if (_groupVideoCapture == capture)
                            {
                                _groupVideoCapture = null;
                            }
                        }

                        capture.FatalErrorOccurred -= OnGroupVideoFatalError;
                        capture.SetState(VoipVideoState.Inactive);
                        capture.Stop();

                        await MessagePopup.ShowAsync(
                            Amugram.Services.LocaleService.Current.GetString("Additional.BackportText396") + error.Message,
                            Strings.Resources.AppName,
                            Strings.Resources.OK);
                        return false;
                    }

                    TraceCall("group camera TDLib toggle enabled; waiting for NeedRejoin");
                    _ = EnsureGroupVideoJoinStateAsync(controller, groupCallId, true);

                    // Give the WinRT MediaFrameReader enough time to deliver actual frames.
                    // If StartCapture returned success but W10M never produces a frame, fail
                    // here with a useful diagnosis instead of pretending video is published.
                    await Task.Delay(2800);

                    var frameCount = capture.CapturedFrameCount;
                    var capturedWidth = capture.CapturedWidth;
                    var capturedHeight = capture.CapturedHeight;
                    var approximateFps = Math.Round(frameCount / 2.8, 1);
                    TraceCall("group camera capture=" + capturedWidth + "x" + capturedHeight +
                        " frames=" + frameCount + " fps~" + approximateFps);

                    lock (_groupControllerLock)
                    {
                        if (_groupController != controller || _groupVideoCapture != capture)
                        {
                            return false;
                        }
                    }

                    if (frameCount <= 0)
                    {
                        try
                        {
                            controller.SetVideoCapture(null);
                        }
                        catch
                        {
                        }
                        DetachGroupVideoOrientationTracking();

                        lock (_groupControllerLock)
                        {
                            if (_groupVideoCapture == capture)
                            {
                                _groupVideoCapture = null;
                            }
                        }

                        try
                        {
                            capture.FatalErrorOccurred -= OnGroupVideoFatalError;
                            capture.SetState(VoipVideoState.Inactive);
                            capture.Stop();
                        }
                        catch
                        {
                        }

                        await ProtoService.SendAsync(
                            new ToggleGroupCallIsMyVideoEnabled(groupCallId, false));

                        await MessagePopup.ShowAsync(
                            Amugram.Services.LocaleService.Current.GetString("Additional.BackportText397") +
                            Amugram.Services.LocaleService.Current.GetString("Additional.BackportText398"),
                            Strings.Resources.AppName,
                            Strings.Resources.OK);
                        RaiseGroupCallStateChanged();
                        return false;
                    }

                    RaiseGroupCallStateChanged();
                    return true;
                }
                catch (Exception ex)
                {
                    try
                    {
                        controller.SetVideoCapture(null);
                    }
                    catch
                    {
                    }
                    DetachGroupVideoOrientationTracking();

                    lock (_groupControllerLock)
                    {
                        if (_groupVideoCapture == capture)
                        {
                            _groupVideoCapture = null;
                        }
                    }

                    if (capture != null)
                    {
                        try
                        {
                            capture.FatalErrorOccurred -= OnGroupVideoFatalError;
                            capture.Stop();
                        }
                        catch
                        {
                        }
                    }

                    await MessagePopup.ShowAsync(
                        Amugram.Services.LocaleService.Current.GetString("Additional.BackportText399") + ex.Message,
                        Strings.Resources.AppName,
                        Strings.Resources.OK);
                    return false;
                }
            }

            VoipVideoCapture oldCapture;
            lock (_groupControllerLock)
            {
                if (_groupController != controller || _groupCallId != groupCallId)
                {
                    return false;
                }

                oldCapture = _groupVideoCapture;
                _groupVideoCapture = null;
            }

            try
            {
                controller.SetVideoCapture(null);
            }
            catch
            {
            }
            DetachGroupVideoOrientationTracking();

            if (oldCapture != null)
            {
                try
                {
                    oldCapture.SetOutput(null);
                }
                catch
                {
                }

                try
                {
                    oldCapture.FatalErrorOccurred -= OnGroupVideoFatalError;
                    oldCapture.SetState(VoipVideoState.Inactive);
                    oldCapture.Stop();
                }
                catch
                {
                }
            }

            var disableResponse = await ProtoService.SendAsync(
                new ToggleGroupCallIsMyVideoEnabled(groupCallId, false));

            if (disableResponse is Error disableError)
            {
                await MessagePopup.ShowAsync(
                    Amugram.Services.LocaleService.Current.GetString("Additional.BackportText400") + disableError.Message,
                    Strings.Resources.AppName,
                    Strings.Resources.OK);
            }
            else
            {
                TraceCall("group camera TDLib toggle disabled; waiting for NeedRejoin");
                _ = EnsureGroupVideoJoinStateAsync(controller, groupCallId, false);
            }

            RaiseGroupCallStateChanged();
            return true;
        }

        public async Task<bool> SwitchGroupCallCameraAsync()
        {
            VoipGroupManager controller;
            VoipVideoCapture capture;
            int groupCallId;
            string currentId;
            string targetId;
            bool currentUsingFront;
            bool targetUsingFront;
            List<string> deviceIds;

            lock (_groupControllerLock)
            {
                controller = _groupController;
                capture = _groupVideoCapture;
                groupCallId = _groupCallId;
                currentId = _groupVideoDeviceId;
                currentUsingFront = _groupVideoUsingFront;
                deviceIds = _groupVideoDeviceIds
                    .Where(x => !string.IsNullOrEmpty(x))
                    .Distinct(StringComparer.Ordinal)
                    .ToList();

                // Camera switching is asynchronous inside tgcalls. A second tap while
                // the media-thread switch is still tearing down MediaCapture used to
                // race the first one and was an easy way to crash W10M. Serialize it.
                if (controller == null || capture == null || groupCallId == 0 ||
                    deviceIds.Count < 2 || _groupVideoSwitchInProgress)
                {
                    return false;
                }

                var currentIndex = deviceIds.FindIndex(x =>
                    string.Equals(x, currentId, StringComparison.Ordinal));
                targetId = deviceIds[(currentIndex >= 0 ? currentIndex + 1 : 0) % deviceIds.Count];
                if (string.IsNullOrEmpty(targetId) ||
                    string.Equals(targetId, currentId, StringComparison.Ordinal))
                {
                    return false;
                }

                targetUsingFront = string.Equals(
                    targetId, _groupVideoFrontDeviceId, StringComparison.Ordinal);
                _groupVideoSwitchInProgress = true;
            }

            try
            {
                // Phase22.6r: keep the SAME VideoCaptureInterface/video track and switch
                // its physical device on the tgcalls media thread. Recreating the whole
                // WinRT wrapper detached the sender, destroyed MediaCapture from another
                // lifetime and could crash after the second switch. The profile_id fix
                // in 22.6l means in-place SwitchToDevice now opens the requested camera.
                DetachGroupVideoOrientationTracking();

                var beforeFrames = capture.CapturedFrameCount;
                capture.SetRotation(GetDisplayCameraRotationDegrees(targetUsingFront));
                capture.SwitchToDevice(targetId);

                await Task.Delay(1500);

                lock (_groupControllerLock)
                {
                    if (_groupController != controller || _groupCallId != groupCallId ||
                        _groupVideoCapture != capture)
                    {
                        return false;
                    }
                }

                var targetFrames = capture.CapturedFrameCount;
                if (targetFrames >= beforeFrames + 4)
                {
                    lock (_groupControllerLock)
                    {
                        _groupVideoDeviceId = targetId;
                        _groupVideoUsingFront = targetUsingFront;
                    }

                    AttachGroupVideoOrientationTracking(capture);

                    // Re-setting the same capture does not recreate the track; on the
                    // W10M native path it only asks the sender for a fresh key frame.
                    controller.SetVideoCapture(capture);

                    TraceCall("group camera switched in-place target=" + targetId +
                        " front=" + targetUsingFront +
                        " capture=" + capture.CapturedWidth + "x" + capture.CapturedHeight +
                        " frames+=" + (targetFrames - beforeFrames));
                    RaiseGroupCallStateChanged();
                    return true;
                }

                TraceCall("group camera in-place switch produced no new frames; rolling back");

                var rollbackBeforeFrames = capture.CapturedFrameCount;
                capture.SetRotation(GetDisplayCameraRotationDegrees(currentUsingFront));
                capture.SwitchToDevice(currentId ?? string.Empty);
                await Task.Delay(1400);

                lock (_groupControllerLock)
                {
                    if (_groupController != controller || _groupCallId != groupCallId ||
                        _groupVideoCapture != capture)
                    {
                        return false;
                    }
                }

                if (capture.CapturedFrameCount >= rollbackBeforeFrames + 4)
                {
                    lock (_groupControllerLock)
                    {
                        _groupVideoDeviceId = currentId ?? string.Empty;
                        _groupVideoUsingFront = currentUsingFront;
                    }
                    AttachGroupVideoOrientationTracking(capture);
                    controller.SetVideoCapture(capture);
                    await MessagePopup.ShowAsync(
                        Amugram.Services.LocaleService.Current.GetString("Additional.BackportText401"),
                        Strings.Resources.AppName,
                        Strings.Resources.OK);
                    RaiseGroupCallStateChanged();
                    return false;
                }

                // Both the target and rollback failed. Only now tear the capture down.
                try
                {
                    controller.SetVideoCapture(null);
                }
                catch
                {
                }

                try
                {
                    capture.FatalErrorOccurred -= OnGroupVideoFatalError;
                    capture.SetState(VoipVideoState.Inactive);
                    capture.Stop();
                }
                catch
                {
                }

                lock (_groupControllerLock)
                {
                    if (_groupController == controller && _groupVideoCapture == capture)
                    {
                        _groupVideoCapture = null;
                    }
                }

                await ProtoService.SendAsync(
                    new ToggleGroupCallIsMyVideoEnabled(groupCallId, false));
                _ = EnsureGroupVideoJoinStateAsync(controller, groupCallId, false);
                RaiseGroupCallStateChanged();

                await MessagePopup.ShowAsync(
                    Amugram.Services.LocaleService.Current.GetString("Additional.BackportText402"),
                    Strings.Resources.AppName,
                    Strings.Resources.OK);
                return false;
            }
            catch (Exception ex)
            {
                TraceCall("group camera in-place switch failed: " + ex.Message);

                // Do not destroy a working camera just because the switch API threw.
                // Best effort: put the old device/rotation back on the same capture.
                try
                {
                    capture.SetRotation(GetDisplayCameraRotationDegrees(currentUsingFront));
                    capture.SwitchToDevice(currentId ?? string.Empty);
                    await Task.Delay(900);
                    lock (_groupControllerLock)
                    {
                        if (_groupController == controller && _groupVideoCapture == capture)
                        {
                            _groupVideoDeviceId = currentId ?? string.Empty;
                            _groupVideoUsingFront = currentUsingFront;
                        }
                    }
                    AttachGroupVideoOrientationTracking(capture);
                }
                catch
                {
                }

                return false;
            }
            finally
            {
                lock (_groupControllerLock)
                {
                    _groupVideoSwitchInProgress = false;
                }
            }
        }

        private void OnGroupVideoFatalError(VoipCaptureBase sender, object args)
        {
            BeginOnUIThread(async () =>
            {
                if (!IsGroupCallVideoEnabled)
                {
                    return;
                }

                await SetGroupCallVideoEnabledAsync(false);
                await MessagePopup.ShowAsync(
                    Amugram.Services.LocaleService.Current.GetString("Additional.BackportText403") +
                    Amugram.Services.LocaleService.Current.GetString("Additional.BackportText404"),
                    Strings.Resources.AppName,
                    Strings.Resources.OK);
            });
        }

        public async Task JoinGroupCallAsync(Chat chat)
        {
            if (chat == null || chat.VideoChat == null || chat.VideoChat.GroupCallId == 0)
            {
                await MessagePopup.ShowAsync(
                    Amugram.Services.LocaleService.Current.GetString("Additional.BackportText405"),
                    Strings.Resources.AppName,
                    Strings.Resources.OK);
                return;
            }

            try
            {
                if (!await EnsureMicrophonePermissionAsync())
                {
                    await MessagePopup.ShowAsync(
                        Amugram.Services.LocaleService.Current.GetString("Additional.BackportText406"),
                        Strings.Resources.AppName,
                        Strings.Resources.OK);
                    return;
                }

                if (_groupCallId == chat.VideoChat.GroupCallId && _groupController != null)
                {
                    return;
                }

                EnsureCallAudioDeviceWatcher();
                LeaveGroupCall();

                var response = await ProtoService.SendAsync(
                    new GetGroupCall(chat.VideoChat.GroupCallId));

                if (response is Error getError)
                {
                    await MessagePopup.ShowAsync(
                        Amugram.Services.LocaleService.Current.GetString("Additional.BackportText407") + getError.Message,
                        Strings.Resources.AppName,
                        Strings.Resources.OK);
                    return;
                }

                if (!(response is GroupCall groupCall))
                {
                    await MessagePopup.ShowAsync(
                        Amugram.Services.LocaleService.Current.GetString("Additional.BackportText408"),
                        Strings.Resources.AppName,
                        Strings.Resources.OK);
                    return;
                }

                var descriptor = new VoipGroupDescriptor
                {
                    AudioInputId = SettingsService.Current.VoIP.InputDevice ?? string.Empty,
                    AudioOutputId = SettingsService.Current.VoIP.OutputDevice ?? string.Empty,
                    IsConference = false,
                    IsNoiseSuppressionEnabled = true
                };

                var controller = new VoipGroupManager(descriptor)
                {
                    // Telegram voice chats normally start muted. Phase22.2 exposes
                    // an explicit W10M mute button which updates both tgcalls and TDLib.
                    IsMuted = true
                };

            lock (_groupControllerLock)
            {
                _groupController = controller;
                _groupVideoCapture = null;
                _groupCallId = groupCall.Id;
                _groupChatId = chat.Id;
                _activeGroupCall = groupCall;
                _activeGroupParticipants.Clear();
                _groupParticipantLoadInProgress = false;
                _activeGroupSpeaker = null;
                _activeGroupSpeakerLastActivityUtc = default(DateTime);
                _groupRejoinInProgress = false;
                _groupJoinedVideoEnabled = false;
            }

            SetGroupCallDisplayAwake(true);
            RaiseGroupCallStateChanged();

            _groupCallStatus = null;
            _groupMuteToggle = null;

            controller.NetworkStateUpdated += (sender, args) =>
            {
                BeginOnUIThread(() =>
                {
                    if (_groupCallStatus != null)
                    {
                        _groupCallStatus.Text = args.IsConnected
                            ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText409")
                            : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText410");
                    }
                });
            };

            controller.AudioLevelUpdated += (sender, args) =>
            {
                if (args == null || args.AudioSource == 0)
                {
                    return;
                }

                GroupCallParticipant speaker = null;

                lock (_groupControllerLock)
                {
                    if (_groupController != controller)
                    {
                        return;
                    }

                    foreach (var participant in _activeGroupParticipants.Values)
                    {
                        if (participant == null)
                        {
                            continue;
                        }

                        if (participant.AudioSourceId == args.AudioSource ||
                            participant.ScreenSharingAudioSourceId == args.AudioSource)
                        {
                            speaker = participant;
                            break;
                        }
                    }
                }

                // Native VAD can briefly toggle IsSpeaking between adjacent audio frames.
                // Treat a healthy level as speech too, then keep the speaker selected for
                // a short hold window. This matches modern Telegram much better and avoids
                // rows flickering between "говорит" and "слушает".
                if (speaker != null && !args.IsMuted && (args.IsSpeaking || args.Level >= 0.1f))
                {
                    MarkActiveGroupSpeaker(speaker, controller);
                }
            };

            controller.EmitJoinPayload(async (ssrc, payload) =>
            {
                var active = _groupController;
                if (active == null || active != controller)
                {
                    return;
                }

                try
                {
                    var parameters = new GroupCallJoinParameters(
                        ssrc,
                        payload,
                        controller.IsMuted,
                        false);

                    var alias = new MessageSenderUser(CacheService.Options.MyId);
                    var join = await ProtoService.SendAsync(new JoinVideoChat(
                        groupCall.Id,
                        alias,
                        parameters,
                        string.Empty));

                    if (_groupController != controller)
                    {
                        return;
                    }

                    if (join is Text json)
                    {
                        var broadcast = false;
                        if (JsonObject.TryParse(json.TextValue, out JsonObject data))
                        {
                            broadcast = data.GetNamedBoolean("stream", false);
                        }

                        if (broadcast)
                        {
                            BeginOnUIThread(async () =>
                            {
                                LeaveGroupCall();
                                await MessagePopup.ShowAsync(
                                    Amugram.Services.LocaleService.Current.GetString("Additional.BackportText411"),
                                    Strings.Resources.AppName,
                                    Strings.Resources.OK);
                            });
                            return;
                        }

                        controller.SetConnectionMode(
                            VoipGroupConnectionMode.Rtc,
                            false,
                            false);

                        controller.SetJoinResponsePayload(json.TextValue);

                        lock (_groupControllerLock)
                        {
                            if (_groupController == controller && _groupCallId == groupCall.Id)
                            {
                                _groupJoinedVideoEnabled = false;
                            }
                        }

                        // TDLib sends the loaded rows back through UpdateGroupCallParticipant.
                        _ = EnsureGroupCallParticipantsLoadedAsync(controller, groupCall.Id);

                        RaiseGroupCallStateChanged();

                        BeginOnUIThread(() =>
                        {
                            if (_groupCallStatus != null)
                            {
                                _groupCallStatus.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText409");
                            }
                        });
                    }
                    else if (join is Error error)
                    {
                        BeginOnUIThread(async () =>
                        {
                            LeaveGroupCall();
                            await MessagePopup.ShowAsync(
                                Amugram.Services.LocaleService.Current.GetString("Additional.BackportText412") + error.Message,
                                Strings.Resources.AppName,
                                Strings.Resources.OK);
                        });
                    }
                }
                catch (Exception ex)
                {
                    BeginOnUIThread(async () =>
                    {
                        LeaveGroupCall();
                        await MessagePopup.ShowAsync(
                            Amugram.Services.LocaleService.Current.GetString("Additional.BackportText413") + ex.Message,
                            Strings.Resources.AppName,
                            Strings.Resources.OK);
                    });
                }
            });

                // Phase22.1: the inline chat banner is the W10M group-call UI.
                // Do not depend on ContentDialog here; it was not visible on device.
            }
            catch (Exception ex)
            {
                LeaveGroupCall();

                await MessagePopup.ShowAsync(
                    Amugram.Services.LocaleService.Current.GetString("Additional.BackportText414") + ex.Message,
                    Strings.Resources.AppName,
                    Strings.Resources.OK);
            }
        }

        private async void ShowGroupCallDialog(Chat chat, GroupCall groupCall)
        {
            if (_groupCallDialog != null)
            {
                return;
            }

            var title = !string.IsNullOrWhiteSpace(groupCall?.Title)
                ? groupCall.Title
                : chat?.Title ?? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText415");

            var panel = new Amugram.Controls.MobileStackPanel
            {
                ItemSpacing = 12
            };

            panel.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 20,
                TextWrapping = TextWrapping.Wrap
            });

            _groupCallStatus = new TextBlock
            {
                Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText410"),
                Opacity = 0.75
            };
            panel.Children.Add(_groupCallStatus);

            if (groupCall != null)
            {
                panel.Children.Add(new TextBlock
                {
                    Text = groupCall.ParticipantCount > 0
                        ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText416") + groupCall.ParticipantCount
                        : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText417"),
                    Opacity = 0.75
                });
            }

            _groupMuteToggle = new ToggleSwitch
            {
                Header = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText418"),
                OnContent = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText419"),
                OffContent = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText420"),
                IsOn = _groupController?.IsMuted ?? false
            };

            _groupMuteToggle.Toggled += (sender, args) =>
            {
                lock (_groupControllerLock)
                {
                    if (_groupController != null)
                    {
                        _groupController.IsMuted = _groupMuteToggle.IsOn;
                    }
                }
            };
            panel.Children.Add(_groupMuteToggle);

            var dialog = new ContentDialog
            {
                Title = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText415"),
                Content = panel,
                PrimaryButtonText = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText421"),
                SecondaryButtonText = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText422")
            };

            _groupCallDialog = dialog;

            try
            {
                var result = await dialog.ShowAsync();
                if (result == ContentDialogResult.Secondary)
                {
                    LeaveGroupCall();
                }
            }
            finally
            {
                _groupCallDialog = null;
                _groupCallStatus = null;
                _groupMuteToggle = null;
            }
        }

        private async Task EnsureGroupCallParticipantsLoadedAsync(VoipGroupManager controller, int groupCallId)
        {
            // TDLib 1.8.67 can reject LoadGroupCallParticipants for a short window
            // after JoinVideoChat returns because its GroupCall state has not reached
            // the joined state yet. Camera enable/rejoin happened later and therefore
            // accidentally made the participant list appear. Retry the load in the
            // background while this exact controller is still active.
            lock (_groupControllerLock)
            {
                if (_groupController != controller || _groupCallId != groupCallId ||
                    _groupParticipantLoadInProgress)
                {
                    return;
                }
                _groupParticipantLoadInProgress = true;
            }

            try
            {
                var delays = new[] { 150, 450, 900, 1600, 2800 };
                foreach (var delay in delays)
                {
                    await Task.Delay(delay);

                    int expectedCount;
                    int loadedCount;
                    lock (_groupControllerLock)
                    {
                        if (_groupController != controller || _groupCallId != groupCallId)
                        {
                            return;
                        }

                        expectedCount = _activeGroupCall?.ParticipantCount ?? 0;
                        loadedCount = _activeGroupParticipants.Count;
                    }

                    if (expectedCount == 0 || loadedCount >= expectedCount)
                    {
                        return;
                    }

                    try
                    {
                        var response = await ProtoService.SendAsync(
                            new LoadGroupCallParticipants(groupCallId, 100));
                        if (response is Error error)
                        {
                            TraceCall("group participants load deferred id=" + groupCallId +
                                " loaded=" + loadedCount + "/" + expectedCount +
                                " error=" + error.Message);
                        }
                        else
                        {
                            TraceCall("group participants load requested id=" + groupCallId +
                                " loaded=" + loadedCount + "/" + expectedCount);
                        }
                    }
                    catch (Exception ex)
                    {
                        TraceCall("group participants load retry exception: " + ex.Message);
                    }
                }
            }
            finally
            {
                lock (_groupControllerLock)
                {
                    if (_groupController == controller && _groupCallId == groupCallId)
                    {
                        _groupParticipantLoadInProgress = false;
                    }
                }
            }
        }

        private async Task EnsureGroupVideoJoinStateAsync(VoipGroupManager controller, int groupCallId, bool videoEnabled)
        {
            // Modern TDLib normally raises GroupCall.NeedRejoin after toggling our camera.
            // Keep a fallback for the older 1.8.67/W10M update pipeline: if that update
            // is delayed or lost, force one fresh join payload instead of leaving the
            // camera physically active but unpublished. Check twice so a slow real
            // NeedRejoin is allowed to finish before the fallback gives up.
            var delays = new[] { 850, 1700 };
            foreach (var delay in delays)
            {
                await Task.Delay(delay);

                GroupCall call = null;
                bool needsFallback = false;
                bool alreadyJoined = false;

                lock (_groupControllerLock)
                {
                    if (_groupController != controller ||
                        _groupCallId != groupCallId ||
                        ((_groupVideoCapture != null) != videoEnabled))
                    {
                        return;
                    }

                    alreadyJoined = _groupJoinedVideoEnabled == videoEnabled;
                    if (!alreadyJoined && !_groupRejoinInProgress)
                    {
                        call = _activeGroupCall;
                        needsFallback = call != null;
                    }
                }

                if (alreadyJoined)
                {
                    return;
                }

                if (needsFallback)
                {
                    TraceCall("group video rejoin fallback id=" + groupCallId +
                        " video=" + videoEnabled);
                    RejoinActiveGroupCallIfNeeded(call, true);
                }
            }
        }

        private void RejoinActiveGroupCallIfNeeded(GroupCall call, bool force = false)
        {
            if (call == null || (!force && !call.NeedRejoin))
            {
                return;
            }

            VoipGroupManager controller;
            int groupCallId;
            bool videoEnabled;

            lock (_groupControllerLock)
            {
                if (_groupController == null ||
                    _groupCallId == 0 ||
                    _groupCallId != call.Id ||
                    _groupRejoinInProgress)
                {
                    return;
                }

                controller = _groupController;
                groupCallId = _groupCallId;
                videoEnabled = _groupVideoCapture != null;
                _groupRejoinInProgress = true;
            }

            TraceCall("group rejoin requested id=" + groupCallId +
                " video=" + videoEnabled + " muted=" + controller.IsMuted +
                " force=" + force);

            try
            {
                // Match modern Amugram: stop the old RTC transport while a fresh
                // join payload is negotiated, but keep the same manager/capturer.
                controller.SetConnectionMode(
                    VoipGroupConnectionMode.None,
                    false,
                    false);

                controller.EmitJoinPayload(async (ssrc, payload) =>
                {
                    try
                    {
                        lock (_groupControllerLock)
                        {
                            if (_groupController != controller || _groupCallId != groupCallId)
                            {
                                return;
                            }
                        }

                        // The fourth flag is the important part for group video:
                        // advertise the *current* camera state in the fresh join.
                        var parameters = new GroupCallJoinParameters(
                            ssrc,
                            payload,
                            controller.IsMuted,
                            videoEnabled);

                        var alias = new MessageSenderUser(CacheService.Options.MyId);
                        var join = await ProtoService.SendAsync(new JoinVideoChat(
                            groupCallId,
                            alias,
                            parameters,
                            string.Empty));

                        lock (_groupControllerLock)
                        {
                            if (_groupController != controller || _groupCallId != groupCallId)
                            {
                                return;
                            }
                        }

                        if (join is Text json)
                        {
                            var broadcast = false;
                            if (JsonObject.TryParse(json.TextValue, out JsonObject data))
                            {
                                broadcast = data.GetNamedBoolean("stream", false);
                            }

                            if (broadcast)
                            {
                                // This port deliberately has no broadcast/RTMP path.
                                controller.SetConnectionMode(
                                    VoipGroupConnectionMode.Rtc,
                                    true,
                                    false);
                                TraceCall("group rejoin returned broadcast payload; keeping RTC path");
                                return;
                            }

                            controller.SetConnectionMode(
                                VoipGroupConnectionMode.Rtc,
                                true,
                                false);
                            controller.SetJoinResponsePayload(json.TextValue);

                            lock (_groupControllerLock)
                            {
                                if (_groupController == controller && _groupCallId == groupCallId)
                                {
                                    _groupJoinedVideoEnabled = videoEnabled;
                                }
                            }

                            _ = EnsureGroupCallParticipantsLoadedAsync(controller, groupCallId);
                            TraceCall("group rejoin completed id=" + groupCallId +
                                " video=" + videoEnabled);
                            RaiseGroupCallStateChanged();
                        }
                        else if (join is Error error)
                        {
                            // Do not sacrifice working audio just because video rejoin failed.
                            controller.SetConnectionMode(
                                VoipGroupConnectionMode.Rtc,
                                true,
                                false);
                            TraceCall("group rejoin failed: " + error.Message);

                            BeginOnUIThread(async () =>
                            {
                                await MessagePopup.ShowAsync(
                                    Amugram.Services.LocaleService.Current.GetString("Additional.BackportText423") + error.Message,
                                    Strings.Resources.AppName,
                                    Strings.Resources.OK);
                            });
                        }
                    }
                    catch (Exception ex)
                    {
                        bool stillCurrent;
                        lock (_groupControllerLock)
                        {
                            stillCurrent = _groupController == controller && _groupCallId == groupCallId;
                        }

                        if (stillCurrent)
                        {
                            try
                            {
                                controller.SetConnectionMode(
                                    VoipGroupConnectionMode.Rtc,
                                    true,
                                    false);
                            }
                            catch
                            {
                            }
                        }

                        TraceCall("group rejoin exception: " + ex.Message);
                    }
                    finally
                    {
                        lock (_groupControllerLock)
                        {
                            if (_groupController == controller && _groupCallId == groupCallId)
                            {
                                _groupRejoinInProgress = false;
                            }
                        }
                    }
                });
            }
            catch (Exception ex)
            {
                lock (_groupControllerLock)
                {
                    if (_groupController == controller && _groupCallId == groupCallId)
                    {
                        _groupRejoinInProgress = false;
                    }
                }

                try
                {
                    controller.SetConnectionMode(
                        VoipGroupConnectionMode.Rtc,
                        true,
                        false);
                }
                catch
                {
                }

                TraceCall("group rejoin start exception: " + ex.Message);
            }
        }

        public void LeaveGroupCall()
        {
            VoipGroupManager controller;
            VoipVideoCapture videoCapture;
            int groupCallId;

            lock (_groupControllerLock)
            {
                controller = _groupController;
                videoCapture = _groupVideoCapture;
                groupCallId = _groupCallId;

                _groupController = null;
                _groupVideoCapture = null;
                _groupLocalVideoSink = null;
                _groupCallId = 0;
                _groupChatId = 0;
                _activeGroupCall = null;
                _activeGroupParticipants.Clear();
                _groupParticipantLoadInProgress = false;
                _activeGroupSpeaker = null;
                _activeGroupSpeakerLastActivityUtc = default(DateTime);
                _groupRejoinInProgress = false;
                _groupJoinedVideoEnabled = false;
            }

            SetGroupCallDisplayAwake(false);
            DetachGroupVideoOrientationTracking();
            RaiseGroupCallStateChanged();

            if (groupCallId != 0)
            {
                ProtoService.Send(new LeaveGroupCall(groupCallId));
            }

            if (videoCapture != null)
            {
                try
                {
                    videoCapture.FatalErrorOccurred -= OnGroupVideoFatalError;
                    videoCapture.SetState(VoipVideoState.Inactive);
                    videoCapture.Stop();
                }
                catch
                {
                }
            }

            if (controller != null)
            {
                try
                {
                    controller.SetRequestedVideoChannels(new List<VoipVideoChannelInfo>());
                }
                catch
                {
                }

                try
                {
                    controller.SetVideoCapture(null);
                }
                catch
                {
                }

                try
                {
                    controller.SetConnectionMode(
                        VoipGroupConnectionMode.None,
                        false,
                        false);
                }
                catch
                {
                }

                try
                {
                    controller.Stop();
                }
                catch
                {
                }
            }

            BeginOnUIThread(() =>
            {
                if (_groupCallDialog != null)
                {
                    _groupCallDialog.Hide();
                }
            });
        }

        public void Handle(UpdateGroupCall update)
        {
            if (update?.GroupCall == null)
            {
                return;
            }

            var activeId = ActiveGroupCallId;
            if (activeId == 0 || update.GroupCall.Id != activeId)
            {
                return;
            }

            if (!update.GroupCall.IsActive)
            {
                LeaveGroupCall();
                return;
            }

            lock (_groupControllerLock)
            {
                if (_groupCallId == update.GroupCall.Id)
                {
                    _activeGroupCall = update.GroupCall;
                }
            }

            // Camera/mute/alias changes may make the current TDLib join payload stale.
            // Modern Amugram explicitly rejoins whenever TDLib raises NeedRejoin.
            RejoinActiveGroupCallIfNeeded(update.GroupCall);

            VoipGroupManager participantsController = null;
            lock (_groupControllerLock)
            {
                if (_groupController != null &&
                    _groupCallId == update.GroupCall.Id &&
                    update.GroupCall.ParticipantCount > _activeGroupParticipants.Count)
                {
                    participantsController = _groupController;
                }
            }
            if (participantsController != null)
            {
                _ = EnsureGroupCallParticipantsLoadedAsync(
                    participantsController, update.GroupCall.Id);
            }

            BeginOnUIThread(() => RaiseGroupCallStateChanged());
        }

        public void Handle(UpdateGroupCallParticipant update)
        {
            if (update?.Participant == null || update.GroupCallId == 0)
            {
                return;
            }

            bool removed = false;

            lock (_groupControllerLock)
            {
                if (_groupController == null || _groupCallId != update.GroupCallId)
                {
                    return;
                }

                var key = GetGroupCallParticipantKey(update.Participant.ParticipantId);
                if (string.IsNullOrEmpty(key))
                {
                    return;
                }

                if (string.IsNullOrEmpty(update.Participant.Order))
                {
                    _activeGroupParticipants.Remove(key);
                    removed = true;

                    if (GetGroupCallParticipantKey(_activeGroupSpeaker?.ParticipantId) == key)
                    {
                        _activeGroupSpeaker = null;
                        _activeGroupSpeakerLastActivityUtc = default(DateTime);
                    }
                }
                else
                {
                    _activeGroupParticipants[key] = update.Participant;

                    if (GetGroupCallParticipantKey(_activeGroupSpeaker?.ParticipantId) == key)
                    {
                        // Keep the freshest TDLib participant object while the short
                        // native/TDLib speaking hold is active.
                        _activeGroupSpeaker = update.Participant;
                    }
                }
            }

            // Modern Amugram renders participant.IsSpeaking directly. Use the same TDLib
            // signal as an authoritative source and supplement it with native audio levels.
            // A short hold prevents transient false frames from immediately flipping back
            // to "слушает".
            if (!removed &&
                update.Participant.IsSpeaking &&
                !update.Participant.IsMutedForAllUsers &&
                !update.Participant.IsMutedForCurrentUser)
            {
                MarkActiveGroupSpeaker(update.Participant);
            }

            BeginOnUIThread(() => RaiseGroupCallStateChanged());
        }

        public async void Show()
        {
            if (_call == null)
            {
                return;
            }

            Show(_call, _controller, _callStarted);

            if (_callDialog != null)
            {
                _callDialog.IsOpen = true;
            }
            else if (_callLifetime != null)
            {
                _callLifetime = await _viewService.OpenAsync(() => _callPage = _callPage ?? new VoIPPage(ProtoService, CacheService, Aggregator, this, _call, _controller, _callStarted), _call.Id);
                _callLifetime.WindowWrapper.ApplicationView().Consolidated -= ApplicationView_Consolidated;
                _callLifetime.WindowWrapper.ApplicationView().Consolidated += ApplicationView_Consolidated;
            }

            Aggregator.Publish(new UpdateCallDialog(_call, true));
        }

        private async void Show(Call call, VoipManager controller, DateTime started)
        {
            if (call == null || SessionId != SettingsService.Current.ActiveSession)
            {
                TraceCall("call UI skipped for inactive session=" + SessionId);
                return;
            }

            if (_callPage == null)
            {
                if (ApplicationView.GetForCurrentView().IsViewModeSupported(ApplicationViewMode.CompactOverlay))
                {
                    _callLifetime = await _viewService.OpenAsync(() => _callPage = _callPage ?? new VoIPPage(ProtoService, CacheService, Aggregator, this, _call, _controller, _callStarted), call.Id);
                    _callLifetime.WindowWrapper.ApplicationView().Consolidated -= ApplicationView_Consolidated;
                    _callLifetime.WindowWrapper.ApplicationView().Consolidated += ApplicationView_Consolidated;
                }
                else
                {
                    _callPage = new VoIPPage(ProtoService, CacheService, Aggregator, this, _call, _controller, _callStarted);

                    _callDialog = new OverlayPage();
                    _callDialog.HorizontalAlignment = HorizontalAlignment.Stretch;
                    _callDialog.VerticalAlignment = VerticalAlignment.Stretch;
                    _callDialog.Content = _callPage;
                    _callDialog.IsOpen = true;
                }

                Aggregator.Publish(new UpdateCallDialog(call, true));
            }

            await _callPage.Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
            {
                if (controller != null)
                {
                    _callPage.Connect(controller);
                }

                _callPage.Update(call, started);
            });
            EnableDisplayOnOffController();
        }

        private async void Hide()
        {
            if (_callPage != null)
            {
                await _callPage.Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
                {
                    if (_callDialog != null)
                    {
                        _callDialog.IsOpen = false;
                        _callDialog = null;
                    }
                    else if (_callLifetime != null)
                    {
                        _callLifetime.StopViewInUse();
                        _callLifetime.WindowWrapper.Window.Close();
                        _callLifetime = null;
                    }

                    _callPage.Dispose();
                    _callPage = null;
                });

                Aggregator.Publish(new UpdateCallDialog(_call, true));
            }
            DisableDisplayOnOffController();
        }

        private void ApplicationView_Consolidated(ApplicationView sender, ApplicationViewConsolidatedEventArgs args)
        {
            if (_callLifetime != null)
            {
                _callLifetime.StopViewInUse();
                _callLifetime.WindowWrapper.Window.Close();
                _callLifetime = null;
            }

            if (_callPage != null)
            {
                _callPage.Dispose();
                _callPage = null;
            }

            Aggregator.Publish(new UpdateCallDialog(_call, false));
        }
    }
}
