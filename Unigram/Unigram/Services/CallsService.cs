using Telegram.Native.Calls;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Unigram.Common;
using Unigram.Controls;
using Unigram.Services.Updates;
using Unigram.Services.ViewService;
using Unigram.ViewModels;
using Unigram.Views;
using Unigram.Views.Popups;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Unigram.Services
{
    public interface IVoIPService : IHandle<UpdateCall>, IHandle<UpdateNewCallSignalingData>
    {
        string CurrentAudioInput { get; set; }
        float CurrentVolumeInput { get; set; }

        string CurrentAudioOutput { get; set; }
        float CurrentVolumeOutput { get; set; }

        Call ActiveCall { get; }

        void Show();
    }

    public class VoIPService : TLViewModelBase, IVoIPService
    {
        private readonly IViewService _viewService;

        private readonly MediaPlayer _mediaPlayer;

        private Call _call;
        private DateTime _callStarted;
        private VoipManager _controller;
        private readonly object _controllerLock = new object();
        private readonly Queue<byte[]> _signalingData = new Queue<byte[]>();

        private VoIPPage _callPage;
        private OverlayPage _callDialog;
        private ViewLifetimeControl _callLifetime;

        public VoIPService(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator, IViewService viewService)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            _viewService = viewService;

            if (ApiInfo.IsMediaSupported)
            {
                _mediaPlayer = new MediaPlayer();
                _mediaPlayer.CommandManager.IsEnabled = false;
                _mediaPlayer.AudioDeviceType = MediaPlayerAudioDeviceType.Communications;
                _mediaPlayer.AudioCategory = MediaPlayerAudioCategory.Communications;
            }

            aggregator.Subscribe(this);

            _watcher = Windows.Devices.Enumeration.DeviceInformation.CreateWatcher(Windows.Devices.Sensors.ProximitySensor.GetDeviceSelector());
            _watcher.Added += OnProximitySensorAdded;
            _watcher.Start();
        }

        #region Proximity

        private Windows.Devices.Sensors.ProximitySensor _sensor;
        private Windows.Devices.Sensors.ProximitySensorDisplayOnOffController _displayController;
        private Windows.Devices.Enumeration.DeviceWatcher _watcher;

        /// <summary>
        /// Invoked when the device watcher finds a proximity sensor
        /// </summary>
        /// <param name="sender">The device watcher</param>
        /// <param name="device">Device information for the proximity sensor that was found</param>
        private void OnProximitySensorAdded(Windows.Devices.Enumeration.DeviceWatcher sender, Windows.Devices.Enumeration.DeviceInformation device)
        {
            if (_sensor == null && Windows.Devices.Sensors.ProximitySensor.FromId(device.Id) is Windows.Devices.Sensors.ProximitySensor foundSensor)
                _sensor = foundSensor;
        }

        private void EnableDisplayOnOffController()
        {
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
            if (_displayController != null)
            {
                _displayController.Dispose(); // closes the controller
                _displayController = null;
            }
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
            }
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

        public async void Handle(UpdateCall update)
        {
            if (_call == null || _call.Id != update.Call.Id)
            {
                _callStarted = DateTime.MinValue;

                lock (_controllerLock)
                {
                    _signalingData.Clear();
                }
            }

            _call = update.Call;
            TraceCall("TDLib call id=" + update.Call.Id + " outgoing=" + update.Call.IsOutgoing + " state=" + update.Call.State.GetType().Name);

            if (update.Call.State is CallStatePending pending)
            {
                if (update.Call.IsOutgoing && pending.IsCreated && pending.IsReceived)
                {
                    if (pending.IsCreated && pending.IsReceived)
                    {
                        _mediaPlayer.Source = MediaSource.CreateFromUri(new Uri("ms-appx:///Assets/Audio/voip_ringback.mp3"));
                        _mediaPlayer.IsLoopingEnabled = true;
                        _mediaPlayer.Play();
                    }
                }
            }
            if (update.Call.State is CallStateReady ready)
            {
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
                            _mediaPlayer.Source = MediaSource.CreateFromUri(new Uri("ms-appx:///Assets/Audio/voip_connecting.mp3"));
                            _mediaPlayer.IsLoopingEnabled = false;
                            _mediaPlayer.Play();
                        }
                        else if (state == VoipReadyState.Established)
                        {
                            _callStarted = DateTime.Now;
                            _mediaPlayer.Source = null;
                        }
                    });
                };

                manager.SetSignalingDataEmitted(data =>
                {
                    TraceCall("signaling tx bytes=" + (data == null ? 0 : data.Length));
                    ProtoService.Send(new SendCallSignalingData(update.Call.Id, data));
                });

                TraceCall("starting tgcalls version=" + descriptor.Version + " servers=" + descriptor.Servers.Count);
                manager.Start(descriptor);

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
                    Show(update.Call, manager, _callStarted);
                });
            }
            else if (update.Call.State is CallStateDiscarded discarded)
            {
                VoipManager controller = null;
                lock (_controllerLock)
                {
                    controller = _controller;
                    _controller = null;
                    _signalingData.Clear();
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
                    controller.SetSignalingDataEmitted(null);
                    controller.Stop();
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
                            _mediaPlayer.Source = MediaSource.CreateFromUri(new Uri("ms-appx:///Assets/Audio/voip_busy.mp3"));
                            _mediaPlayer.IsLoopingEnabled = true;
                            _mediaPlayer.Play();

                            Show(update.Call, null, _callStarted);
                        }
                        else
                        {
                            _mediaPlayer.Source = null;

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

        private void TraceCall(string message)
        {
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

                    ProtoService.Send(new SendMessage(chat.Id, null, null, Unigram.Common.TdExtensions.CreateLegacyMessageSendOptions(false, false, null), null, new InputMessageDocument(new InputDocument(new InputFileLocal(file.Path), null, false), null)));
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
                _callLifetime = await _viewService.OpenAsync(() => _callPage = _callPage ?? new VoIPPage(ProtoService, CacheService, Aggregator, _call, _controller, _callStarted), _call.Id);
                _callLifetime.WindowWrapper.ApplicationView().Consolidated -= ApplicationView_Consolidated;
                _callLifetime.WindowWrapper.ApplicationView().Consolidated += ApplicationView_Consolidated;
            }

            Aggregator.Publish(new UpdateCallDialog(_call, true));
        }

        private async void Show(Call call, VoipManager controller, DateTime started)
        {
            if (_callPage == null)
            {
                if (ApplicationView.GetForCurrentView().IsViewModeSupported(ApplicationViewMode.CompactOverlay))
                {
                    _callLifetime = await _viewService.OpenAsync(() => _callPage = _callPage ?? new VoIPPage(ProtoService, CacheService, Aggregator, _call, _controller, _callStarted), call.Id);
                    _callLifetime.WindowWrapper.ApplicationView().Consolidated -= ApplicationView_Consolidated;
                    _callLifetime.WindowWrapper.ApplicationView().Consolidated += ApplicationView_Consolidated;
                }
                else
                {
                    _callPage = new VoIPPage(ProtoService, CacheService, Aggregator, _call, _controller, _callStarted);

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
