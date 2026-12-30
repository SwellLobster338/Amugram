using Telegram.Native.Calls;
using Microsoft.Graphics.Canvas.Effects;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.Foundation.Metadata;
using Windows.Phone.Media.Devices;
using Windows.UI;
using Windows.UI.Composition;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Hosting;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI.Xaml.Shapes;
using Point = Windows.Foundation.Point;

namespace Amugram.Views
{
    public sealed partial class VoIPPage : Page, IDisposable
    {
        private Visual _descriptionVisual;
        private Visual _largeVisual;
        private SpriteVisual _blurVisual;
        private CompositionEffectBrush _blurBrush;
        private Compositor _compositor;
        private SpriteVisual _privateRemoteVideoVisual;
        private SpriteVisual _privateLocalVideoVisual;
        private VoipVideoOutputSink _privateRemoteVideoSink;
        private VoipVideoOutputSink _privateLocalVideoSink;
        private bool _privateLocalVideoEnabled;
        private bool _privateRemoteVideoActive;
        private int _localPreviewFrameReported;

        private bool _collapsed = true;

        private readonly IProtoService _protoService;
        private readonly ICacheService _cacheService;
        private readonly IEventAggregator _aggregator;
        private readonly IVoIPService _voipService;

        private VoipManager _controller;
        private Call _call;

        private VoipReadyState _state;
        private IList<string> _emojis;
        private DateTime _started;

        private int _debugTapped;
        private ContentDialog _debugDialog;

        private DispatcherTimer _debugTimer;
        private DispatcherTimer _durationTimer;
        private readonly Stopwatch _callDuration = new Stopwatch();

        private int _privateFocusSequence;

        private bool _disposed;
        private bool _viewLoaded;

        public OverlayPage Dialog { get; set; }

        public VoIPPage(IProtoService protoService, ICacheService cacheService, IEventAggregator aggregator, IVoIPService voipService, Call call, VoipManager controller, DateTime started)
        {
            this.InitializeComponent();

            // Phase22.7e: private video gestures must be observed above the whole
            // VoIP visual tree. CallInfoOverlay and the legacy call chrome sit over
            // PrivateVideoLayer, so child Tapped handlers are not reliable on W10M.
            // handledEventsToo=true lets us see the pointer even when an overlay
            // element has already participated in routing; actual buttons are
            // explicitly excluded below.
            AddHandler(UIElement.PointerReleasedEvent,
                new PointerEventHandler(VoIPPage_PrivateVideoPointerReleased), true);

            _protoService = protoService;
            _cacheService = cacheService;
            _aggregator = aggregator;
            _voipService = voipService;

            _durationTimer = new DispatcherTimer();
            _durationTimer.Interval = TimeSpan.FromMilliseconds(500);
            _durationTimer.Tick += DurationTimer_Tick;

            _debugTimer = new DispatcherTimer();
            _debugTimer.Interval = TimeSpan.FromMilliseconds(500);
            _debugTimer.Tick += DebugTimer_Tick;

            // Phase 19.2c: rootless diagnostics access on Windows 10 Mobile.
            // StateLabel becomes invisible after the call is established and
            // DurationLabel becomes the visible text instead, so wire both.
            StateLabel.Holding += DebugString_Holding;
            StateLabel.Tapped += DebugString_Tapped;
            DurationLabel.Holding += DebugString_Holding;
            DurationLabel.Tapped += DebugString_Tapped;

            #region Reset

            LargeEmoji0.Source = null;
            LargeEmoji1.Source = null;
            LargeEmoji2.Source = null;
            LargeEmoji3.Source = null;

            #endregion

            #region Composition

            _descriptionVisual = ElementCompositionPreview.GetElementVisual(DescriptionLabel);
            _largeVisual = ElementCompositionPreview.GetElementVisual(LargePanel);
            _compositor = _largeVisual.Compositor;

            // W10M/ARM performance mode:
            // never create backdrop/Gaussian blur for the call screen. The old
            // code explicitly documents native access violations on some devices.
            _blurBrush = null;
            _blurVisual = null;
            ElementCompositionPreview.SetElementChildVisual(BlurPanel, null);

            #endregion

            var titleBar = ApplicationView.GetForCurrentView().TitleBar;
            titleBar.ButtonBackgroundColor = Colors.Transparent;
            titleBar.ButtonForegroundColor = Colors.White;
            titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
            titleBar.ButtonInactiveForegroundColor = Colors.White;

            Window.Current.SetTitleBar(BlurPanel);

            if (call != null)
            {
                Update(call, started);
            }

            if (controller != null)
            {
                Connect(controller);
            }
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            _viewLoaded = true;
            UpdateLocalVideoSize();
            RefreshPrivateVideoState();
            EnsureLocalVideoOutput();
            UpdatePrivateVideoVisibility();
            if (Routing == null)
            {
                return;
            }

            if (ApiInfo.IsPhoneContractPresent)
            {
                Routing.Visibility = Visibility.Visible;
                AudioRoutingManager.GetDefault().AudioEndpointChanged += AudioEndpointChanged;
                _voipService.CallAudioOutputChanged -= CallAudioOutputChanged;
                _voipService.CallAudioOutputChanged += CallAudioOutputChanged;
                _ = _voipService.RefreshCallAudioOutputsAsync();
            }
            else
            {
                Routing.Visibility = Visibility.Collapsed;
            }
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            _viewLoaded = false;
            _voipService.CallAudioOutputChanged -= CallAudioOutputChanged;
            Debug.WriteLine("Unloaded");

            if (ApiInfo.IsPhoneContractPresent)
            {
                AudioRoutingManager.GetDefault().AudioEndpointChanged -= AudioEndpointChanged;
            }
        }

        public void Dispose()
        {
            _disposed = true;
            _voipService.CallAudioOutputChanged -= CallAudioOutputChanged;
            try
            {
                RemoveHandler(UIElement.PointerReleasedEvent,
                    new PointerEventHandler(VoIPPage_PrivateVideoPointerReleased));
            }
            catch { }
            _debugTimer.Stop();
            _durationTimer.Stop();

            if (_controller != null)
            {
                _controller.StateUpdated -= OnCallStateChanged;
                _controller.SignalBarsUpdated -= OnSignalBarsChanged;
                _controller.RemoteMediaStateUpdated -= OnRemoteMediaStateUpdated;
                _controller = null;
            }

            try { _voipService?.SetPrivateCallLocalVideoOutput(null); } catch { }
            try { _voipService?.SetPrivateCallRemoteVideoOutput(null); } catch { }
            if (_privateLocalVideoSink != null) _privateLocalVideoSink.FrameReceived -= LocalPreview_FrameReceived;
            try { _privateLocalVideoSink?.Stop(); } catch { }
            try { _privateRemoteVideoSink?.Stop(); } catch { }
            _privateLocalVideoSink = null;
            _privateRemoteVideoSink = null;
            ElementCompositionPreview.SetElementChildVisual(LocalVideoHost, null);
            ElementCompositionPreview.SetElementChildVisual(RemoteVideoHost, null);

            if (ApiInfo.IsPhoneContractPresent)
            {
                AudioRoutingManager.GetDefault().AudioEndpointChanged -= AudioEndpointChanged;
            }
        }

        public void Connect(VoipManager controller)
        {
            _controller = controller;

            // Avoid duplicated handlers when the overlay is reopened.
            _controller.StateUpdated -= OnCallStateChanged;
            _controller.StateUpdated += OnCallStateChanged;

            _controller.SignalBarsUpdated -= OnSignalBarsChanged;
            _controller.SignalBarsUpdated += OnSignalBarsChanged;

            _controller.RemoteMediaStateUpdated -= OnRemoteMediaStateUpdated;
            _controller.RemoteMediaStateUpdated += OnRemoteMediaStateUpdated;

            _voipService?.SetPrivateCallLocalVideoOutput(_privateLocalVideoSink);
            _voipService?.SetPrivateCallRemoteVideoOutput(_privateRemoteVideoSink);

            _controller.IsMuted = _isMuted;

            OnCallStateChanged(
                controller,
                _started != DateTime.MinValue ? VoipReadyState.Established : VoipReadyState.WaitInit);
            OnSignalBarsChanged(controller, 0);
        }

        //private void CoreBar_IsVisibleChanged(CoreApplicationViewTitleBar sender, object args)
        //{
        //    Debug.WriteLine("TitleBar height: " + sender.Height);

        //    SmallEmojiLabel.Margin = new Thickness(sender.SystemOverlayLeftInset, 20, sender.SystemOverlayRightInset, 0);
        //    OnSizeChanged(null, null);
        //}

        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (_collapsed)
            {
                var transform = SmallPanel.TransformToVisual(LargeEmojiLabel);
                var position = transform.TransformPoint(new Point());

                _descriptionVisual.Opacity = 0;
                _largeVisual.Offset = new Vector3(position.ToVector2(), 0);
                _largeVisual.Scale = new Vector3(0.5f);
                if (_blurBrush != null) _blurBrush.Properties.InsertScalar("Blur.BlurAmount", 0);
            }
        }

        public void Update(Call call, DateTime started)
        {
            if (_disposed)
            {
                return;
            }

            _call = call;
            _started = started;

            //if (_state != call.State)
            //{
            //    Debug.WriteLine("[{0:HH:mm:ss.fff}] State changed in app: " + tuple.Item1, DateTime.Now);

            //    _state = tuple.Item1;
            //    StateLabel.Content = StateToLabel(tuple.Item1);

            //    if (tuple.Item1 == TLPhoneCallState.Established)
            //    {
            //        SignalBarsLabel.Visibility = Visibility.Visible;
            //        StartUpdatingCallDuration();

            //        if (_emojis != null)
            //        {
            //            for (int i = 0; i < _emojis.Length; i++)
            //            {
            //                var imageLarge = FindName($"LargeEmoji{i}") as Image;
            //                var source = Emoji.BuildUri(_emojis[i]);

            //                imageLarge.Source = new BitmapImage(new Uri(source));
            //            }
            //        }
            //    }
            //}

            //if (tuple.Item2 is TLPhoneCallRequested call)
            //{
            //}

            var user = _cacheService.GetUser(call.UserId);
            if (user != null)
            {
                if (user.ProfilePhoto != null)
                {
                    var file = user.ProfilePhoto.Big;
                    if (file.Local.IsDownloadingCompleted)
                    {
                        Image.Source = new BitmapImage(new Uri("file:///" + file.Local.Path));
                    }
                    else if (file.Local.CanBeDownloaded && !file.Local.IsDownloadingActive)
                    {
                        Image.Source = null;

                        _protoService?.DownloadFile(file.Id, 1, 0);
                    }
                }
                else
                {
                    Image.Source = null;
                }

                var callName = user.GetFullName();
                FromLabel.Text = callName;
                CallAvatarFallback.Fill = PlaceholderHelper.GetBrush(user.Id);
                var fallbackName = string.IsNullOrWhiteSpace(callName) ? string.Empty : callName.Trim();
                CallAvatarFallbackLabel.Text = fallbackName.Length == 0 ? "?" : fallbackName.Substring(0, 1).ToUpperInvariant();
                CallAvatarBrush.ImageSource = Image.Source;
                CallAvatarFallbackLabel.Visibility = CallAvatarBrush.ImageSource == null ? Visibility.Visible : Visibility.Collapsed;
                DescriptionLabel.Text = string.Format(Strings.Resources.CallEmojiKeyTooltip, user.FirstName);
            }

            if (call.State is CallStateReady ready)
            {
                _emojis = ready.Emojis;

                for (int i = 0; i < ready.Emojis.Count; i++)
                {
                    var imageLarge = FindName($"LargeEmoji{i}") as Image;
                    var source = Emoji.BuildUri(_emojis[i]);

                    imageLarge.Source = new BitmapImage(new Uri(source));
                }
            }

            switch (call.State)
            {
                case CallStatePending pending:
                    if (call.IsOutgoing)
                    {
                        ResetUI();
                    }
                    else
                    {
                        CallControlsPanel.Visibility = Visibility.Collapsed;
                        IncomingCallActionsPanel.Visibility = Visibility.Visible;
                    }
                    break;
                case CallStateDiscarded discarded:
                    if (call.IsOutgoing && discarded.Reason is CallDiscardReasonDeclined)
                    {
                        Mute.Visibility = Visibility.Collapsed;

                        Close.Margin = new Thickness();
                        Grid.SetColumn(Close, 1);
                        Close.Visibility = Visibility.Visible;

                        Accept.Margin = new Thickness();
                        Grid.SetColumn(Accept, 3);
                        Accept.Visibility = Visibility.Visible;

                        Discard.Visibility = Visibility.Collapsed;
                        Discard.Margin = new Thickness();
                    }
                    break;
                default:
                    ResetUI();
                    break;
            }

            switch (call.State)
            {
                case CallStatePending pending:
                    StateLabel.Content = call.IsOutgoing
                        ? pending.IsReceived
                        ? Strings.Resources.VoipRinging
                        : pending.IsCreated
                        ? Strings.Resources.VoipWaiting
                        : Strings.Resources.VoipRequesting
                        : Strings.Resources.VoipIncoming;
                    break;
                case CallStateExchangingKeys exchangingKeys:
                    StateLabel.Content = Strings.Resources.VoipExchangingKeys;
                    break;
                case CallStateHangingUp hangingUp:
                    StateLabel.Content = Strings.Resources.VoipHangingUp;
                    break;
                case CallStateDiscarded discarded:
                    StateLabel.Content = discarded.Reason is CallDiscardReasonDeclined
                        ? Strings.Resources.VoipBusy
                        : Strings.Resources.VoipCallEnded;
                    break;
            }
        }

        private void ResetUI()
        {
            IncomingCallActionsPanel.Visibility = Visibility.Collapsed;
            CallControlsPanel.Visibility = Visibility.Visible;

            Mute.Visibility = Visibility.Visible;

            Close.Visibility = Visibility.Collapsed;
            Close.Margin = new Thickness();

            Accept.Visibility = Visibility.Collapsed;
            Accept.Margin = new Thickness();
            Grid.SetColumn(Accept, 1);

            Discard.Margin = new Thickness();
            Grid.SetColumn(Discard, 2);
            Discard.Visibility = Visibility.Visible;
        }

        private void OnCallStateChanged(VoipManager sender, VoipReadyState newState)
        {
            this.BeginOnUIThread(() =>
            {
                switch (newState)
                {
                    case VoipReadyState.WaitInit:
                    case VoipReadyState.WaitInitAck:
                        _state = newState;
                        CallStatusShell.Visibility = Visibility.Collapsed;
                        StopUpdatingCallDuration();
                        StateLabel.Content = Strings.Resources.VoipConnecting;
                        break;
                    case VoipReadyState.Reconnecting:
                        _state = newState;
                        CallStatusShell.Visibility = Visibility.Collapsed;
                        _durationTimer.Stop();
                        _callDuration.Stop();
                        StateLabel.Content = Strings.Resources.VoipConnecting;
                        break;
                    case VoipReadyState.Established:
                        _state = newState;
                        CallStatusShell.Visibility = Visibility.Visible;
                        // Keep the original connected timestamp across a transport
                        // reconnect. The Stopwatch is paused/resumed for the UI, but
                        // DiscardCall also uses this timestamp for the call history;
                        // resetting it here would under-report calls that reconnect.
                        if (_started == DateTime.MinValue)
                        {
                            _started = DateTime.Now;
                        }
                        DurationLabel.Text = "00:00";
                        DurationLabel.Opacity = 1;
                        DurationPill.Opacity = 1;
                        StateLabel.Opacity = 0;

                        SignalBarsLabel.Visibility = Visibility.Visible;
                        PrivateVideoControls.Visibility = _controller != null && _controller.SupportsVideo
                            ? Visibility.Visible
                            : Visibility.Collapsed;
                        StartUpdatingCallDuration();
                        break;
                    case VoipReadyState.Failed:
                        _state = newState;
                        CallStatusShell.Visibility = Visibility.Collapsed;
                        StopUpdatingCallDuration();
                        StateLabel.Content = Strings.Resources.VoipFailed;
                        break;
                }
            });
        }

        private void OnSignalBarsChanged(VoipManager sender, int newCount)
        {
            this.BeginOnUIThread(() =>
            {
                SetSignalBars(newCount);
            });
        }

        public void SetSignalBars(int count)
        {
            for (int i = 1; i < 5; i++)
            {
                ((Rectangle)FindName($"Signal{i}")).Fill = Resources[count >= i ? "SignalBarForegroundBrush" : "SignalBarForegroundDisabledBrush"] as SolidColorBrush;
            }
        }

        private void StartUpdatingCallDuration()
        {
            if (_callDuration.Elapsed == TimeSpan.Zero)
            {
                _callDuration.Reset();
            }
            _callDuration.Start();
            _durationTimer.Start();
            UpdateCallDurationText();
        }

        private void StopUpdatingCallDuration()
        {
            _durationTimer.Stop();
            _callDuration.Reset();
            DurationLabel.Text = "00:00";
            DurationLabel.Opacity = 0;
            DurationPill.Opacity = 0;
            StateLabel.Opacity = 1;
        }

        private void DurationTimer_Tick(object sender, object e)
        {
            RefreshPrivateVideoState();
            if (_state == VoipReadyState.Established && _callDuration.IsRunning)
            {
                UpdateCallDurationText();
            }
            else
            {
                StopUpdatingCallDuration();
            }
        }

        private void UpdateCallDurationText()
        {
            var duration = _callDuration.Elapsed;
            DurationLabel.Text = FormatCallDuration(duration);
            DurationLabel.Opacity = 1;
            DurationPill.Opacity = 1;
            StateLabel.Opacity = 0;
        }

        internal static string FormatCallDuration(TimeSpan duration)
        {
            var totalSeconds = Math.Max(0, (long)duration.TotalSeconds);
            var hours = totalSeconds / 3600;
            var minutes = (totalSeconds / 60) % 60;
            var seconds = totalSeconds % 60;
            return hours > 0
                ? string.Format("{0:00}:{1:00}:{2:00}", hours, minutes, seconds)
                : string.Format("{0:00}:{1:00}", totalSeconds / 60, seconds);
        }

        private string BuildMicrophoneDebugStatus()
        {
            if (_controller == null)
            {
                return "MIC: controller=null";
            }

            var debug = _controller.GetDebugInfo();
            if (string.IsNullOrEmpty(debug))
            {
                return "MIC: OLD NATIVE DLL";
            }

            var native197 = debug.IndexOf("PHASE19.7_NATIVE_LOADED", StringComparison.Ordinal) >= 0;
            var native195 = debug.IndexOf("PHASE19.5_NATIVE_LOADED", StringComparison.Ordinal) >= 0;
            var native194 = debug.IndexOf("PHASE19.4_NATIVE_LOADED", StringComparison.Ordinal) >= 0;
            var native193d = debug.IndexOf("PHASE19.3D_NATIVE_LOADED", StringComparison.Ordinal) >= 0;
            var native193c = debug.IndexOf("PHASE19.3C_NATIVE_LOADED", StringComparison.Ordinal) >= 0;
            var native193a = debug.IndexOf("PHASE19.3A_NATIVE_LOADED", StringComparison.Ordinal) >= 0;

            var marker = "--- W10M microphone ---";
            var markerIndex = debug.LastIndexOf(marker, StringComparison.Ordinal);
            if (markerIndex < 0)
            {
                if (native197)
                {
                    return "MIC: 19.7 loaded / WebRTC owns capture";
                }

                if (native195)
                {
                    return "MIC: 19.5 loaded / helper not reached P=" + (VoIPService.MicrophonePermissionStatus ?? "?");
                }

                if (native194)
                {
                    return "MIC: 19.4 loaded / helper not reached";
                }

                if (native193d)
                {
                    return "MIC: 19.3d loaded / helper not reached";
                }

                if (native193c)
                {
                    return "MIC: 19.3c loaded / helper not reached";
                }

                if (native193a)
                {
                    return "MIC: 19.3a loaded / helper not reached";
                }

                return "MIC: OLD NATIVE DLL";
            }

            var mic = debug.Substring(markerIndex + marker.Length);

            string Last(string prefix)
            {
                var lines = mic.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                for (var i = lines.Length - 1; i >= 0; i--)
                {
                    var line = lines[i].Trim();
                    var index = line.IndexOf(prefix, StringComparison.Ordinal);
                    if (index >= 0)
                    {
                        return line.Substring(index + prefix.Length).Trim().TrimEnd('.');
                    }
                }

                return "?";
            }

            var devices = Last("RecordingDevices -> ");

            var selection = "?";
            if (mic.LastIndexOf("SetRecordingDevice(0) success", StringComparison.Ordinal) >= 0)
            {
                selection = "0";
            }
            else if (mic.LastIndexOf("SetRecordingDevice(kDefaultCommunicationDevice) success", StringComparison.Ordinal) >= 0)
            {
                selection = "COMM";
            }
            else if (mic.LastIndexOf("SetRecordingDevice(kDefaultDevice) success", StringComparison.Ordinal) >= 0)
            {
                selection = "DEF";
            }
            else if (mic.LastIndexOf("SetRecordingDevice", StringComparison.Ordinal) >= 0)
            {
                selection = "FAIL";
            }

            var available = mic.IndexOf("availability probe skipped; direct init", StringComparison.Ordinal) >= 0
                ? "SKIP"
                : Last("RecordingIsAvailable -> ");
            var init = Last("InitRecording -> ");
            var retryInit = Last("retry InitRecording -> ");
            if (retryInit != "?")
            {
                init += " / R=" + retryInit;
            }
            var start = Last("StartRecording -> ");
            var finalState = Last("final state: ");

            var permission = VoIPService.MicrophonePermissionStatus ?? "?";
            return $"MIC D={devices} SEL={selection} P={permission}\nA={available} I={init} S={start} F={finalState}";
        }

        private void SmallEmojiLabel_Tapped(object sender, TappedRoutedEventArgs e)
        {
            var transform = SmallPanel.TransformToVisual(LargeEmojiLabel);
            var position = transform.TransformPoint(new Point());

            _descriptionVisual.Opacity = 0;
            _largeVisual.Offset = new Vector3(position.ToVector2(), 0);
            _largeVisual.Scale = new Vector3(0.5f);
            if (_blurBrush != null) _blurBrush.Properties.InsertScalar("Blur.BlurAmount", 0);

            var batch = _compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            var opacityAnimation = _compositor.CreateScalarKeyFrameAnimation();
            var offsetAnimation = _compositor.CreateVector3KeyFrameAnimation();
            var scaleAnimation = _compositor.CreateVector3KeyFrameAnimation();
            var blurAnimation = _compositor.CreateScalarKeyFrameAnimation();

            opacityAnimation.Duration = TimeSpan.FromMilliseconds(300);
            offsetAnimation.Duration = TimeSpan.FromMilliseconds(300);
            scaleAnimation.Duration = TimeSpan.FromMilliseconds(300);
            blurAnimation.Duration = TimeSpan.FromMilliseconds(300);

            opacityAnimation.InsertKeyFrame(1, 1);
            offsetAnimation.InsertKeyFrame(1, new Vector3(0));
            scaleAnimation.InsertKeyFrame(1, new Vector3(1));
            blurAnimation.InsertKeyFrame(1, 20);

            _descriptionVisual.StartAnimation("Opacity", opacityAnimation);
            _largeVisual.StartAnimation("Offset", offsetAnimation);
            _largeVisual.StartAnimation("Scale", scaleAnimation);
            if (_blurBrush != null) _blurBrush.Properties.StartAnimation("Blur.BlurAmount", blurAnimation);
            _collapsed = false;

            batch.End();

            //var animation = ConnectedAnimationService.GetForCurrentView().PrepareToAnimate("EmojiAnimation", SmallEmojiLabel);
            //if (animation != null)
            //{
            //    EmojifyPanel.Visibility = Visibility.Visible;
            //    animation.TryStart(LargeEmojiLabel);
            //}
        }

        private void LargeEmojiLabel_Tapped(object sender, TappedRoutedEventArgs e)
        {
            if (_descriptionVisual.Opacity == 0)
            {
                SmallEmojiLabel_Tapped(null, null);
                return;
            }

            var transform = SmallPanel.TransformToVisual(LargeEmojiLabel);
            var position = transform.TransformPoint(new Point());

            var batch = _compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            var opacityAnimation = _compositor.CreateScalarKeyFrameAnimation();
            var offsetAnimation = _compositor.CreateVector3KeyFrameAnimation();
            var scaleAnimation = _compositor.CreateVector3KeyFrameAnimation();
            var blurAnimation = _compositor.CreateScalarKeyFrameAnimation();

            opacityAnimation.Duration = TimeSpan.FromMilliseconds(300);
            offsetAnimation.Duration = TimeSpan.FromMilliseconds(300);
            scaleAnimation.Duration = TimeSpan.FromMilliseconds(300);
            blurAnimation.Duration = TimeSpan.FromMilliseconds(300);

            opacityAnimation.InsertKeyFrame(1, 0);
            offsetAnimation.InsertKeyFrame(1, new Vector3(position.ToVector2(), 0));
            scaleAnimation.InsertKeyFrame(1, new Vector3(0.5f));
            blurAnimation.InsertKeyFrame(1, 0);

            _descriptionVisual.StartAnimation("Opacity", opacityAnimation);
            _largeVisual.StartAnimation("Offset", offsetAnimation);
            _largeVisual.StartAnimation("Scale", scaleAnimation);
            if (_blurBrush != null) _blurBrush.Properties.StartAnimation("Blur.BlurAmount", blurAnimation);
            _collapsed = true;

            batch.End();
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            _aggregator.Publish(new UpdateCall(new Call { State = new CallStateDiscarded { Reason = new CallDiscardReasonEmpty() } }));
        }



        private async void PrivateVideoToggle_Click(object sender, RoutedEventArgs e)
        {
            if (_voipService == null || !PrivateVideoToggle.IsEnabled) return;
            var target = !_voipService.IsPrivateCallVideoEnabled;
            PrivateVideoToggle.IsEnabled = false;
            var changed = false;
            try
            {
                changed = await _voipService.SetPrivateCallVideoEnabledAsync(target);
            }
            finally
            {
                if (!_disposed) PrivateVideoToggle.IsEnabled = true;
            }
            RefreshPrivateVideoState();
            if (target && !changed && !_disposed)
            {
                var message = Locale.GetString("CameraStartFailed");
                if (string.IsNullOrEmpty(message)) message = "Camera could not start. Check camera access in Windows Settings, close other camera apps and try again.";
                await Amugram.Controls.MessagePopup.ShowAsync(message, Strings.Resources.AppName, Strings.Resources.OK);
            }
        }

        private void RefreshPrivateVideoState()
        {
            if (_disposed || _voipService == null) return;
            var target = _voipService.IsPrivateCallVideoEnabled;
            if (_privateLocalVideoEnabled == target) return;
            _privateLocalVideoEnabled = target;
            if (!target) System.Threading.Interlocked.Exchange(ref _localPreviewFrameReported, 0);
            if (_privateLocalVideoSink != null)
            {
                _privateLocalVideoSink.IsMirrored = _voipService.IsPrivateCallUsingFrontCamera;
            }
            LocalVideoContainer.Visibility = target ? Visibility.Visible : Visibility.Collapsed;
            PrivateCameraSwitchBackground.Visibility = target && _voipService.CanSwitchPrivateCallCamera
                ? Visibility.Visible
                : Visibility.Collapsed;
            PrivateVideoToggleBackground.Background = new SolidColorBrush(target
                ? Color.FromArgb(220, 255, 255, 255)
                : Color.FromArgb(153, 0, 0, 0));
            PrivateVideoIcon.Foreground = new SolidColorBrush(target ? Colors.Black : Colors.White);
            ToolTipService.SetToolTip(PrivateVideoToggle, target ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText424") : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText425"));
            UpdatePrivateVideoVisibility();
            ShowPrivateVideoChrome();
            EnsureLocalVideoOutput();
        }

        private void EnsureRemoteVideoOutput()
        {
            if (_disposed || !_viewLoaded || !_privateRemoteVideoActive || _privateRemoteVideoSink != null) return;
            try
            {
                _privateRemoteVideoVisual = _compositor.CreateSpriteVisual();
                _privateRemoteVideoVisual.RelativeSizeAdjustment = Vector2.One;
                ElementCompositionPreview.SetElementChildVisual(RemoteVideoHost, _privateRemoteVideoVisual);
                _privateRemoteVideoSink = new VoipVideoOutputSink(_compositor, _privateRemoteVideoVisual, false, true);
                _voipService.SetPrivateCallRemoteVideoOutput(_privateRemoteVideoSink);
            }
            catch (Exception error)
            {
                StartupDiagnostics.Trace("call.remoteVideo.surfaceError=" + error.HResult.ToString("X8") + " " + error.Message);
            }
        }

        private void EnsureLocalVideoOutput()
        {
            if (_disposed || !_viewLoaded || !_privateLocalVideoEnabled || _privateLocalVideoSink != null) return;
            try
            {
                // Build the surface only after the page and visible PiP have a
                // real window/layout; W10M can reject pre-load drawing surfaces.
                _privateLocalVideoVisual = _compositor.CreateSpriteVisual();
                UpdateLocalVideoSize();
                ElementCompositionPreview.SetElementChildVisual(LocalVideoHost, _privateLocalVideoVisual);
                _privateLocalVideoSink = new VoipVideoOutputSink(_compositor, _privateLocalVideoVisual,
                    _voipService.IsPrivateCallUsingFrontCamera, true);
                _privateLocalVideoSink.FrameReceived += LocalPreview_FrameReceived;
                _voipService.SetPrivateCallLocalVideoOutput(_privateLocalVideoSink);
                StartupDiagnostics.Trace("call.localPreview.surfaceReady size=" + _privateLocalVideoVisual.Size);
                _ = ReportLocalPreviewAsync(_privateLocalVideoSink);
            }
            catch (Exception error)
            {
                StartupDiagnostics.Trace("call.localPreview.surfaceError=" + error.HResult.ToString("X8") + " " + error.Message);
            }
        }

        private async System.Threading.Tasks.Task ReportLocalPreviewAsync(VoipVideoOutputSink sink)
        {
            await System.Threading.Tasks.Task.Delay(3000);
            if (_disposed || sink != _privateLocalVideoSink || !_privateLocalVideoEnabled) return;
            StartupDiagnostics.Trace("call.localPreview.after3s pixels=" + sink.PixelWidth + "x" + sink.PixelHeight
                + " host=" + LocalVideoHost.ActualWidth + "x" + LocalVideoHost.ActualHeight);
        }

        private void LocalVideoHost_SizeChanged(object sender, SizeChangedEventArgs e) => UpdateLocalVideoSize();

        private void UpdateLocalVideoSize()
        {
            if (_privateLocalVideoVisual == null) return;
            var width = LocalVideoHost.ActualWidth > 0 ? LocalVideoHost.ActualWidth : 110;
            var height = LocalVideoHost.ActualHeight > 0 ? LocalVideoHost.ActualHeight : 148;
            _privateLocalVideoVisual.Size = new Vector2((float)width, (float)height);
        }

        private async void LocalPreview_FrameReceived(VoipVideoOutputSink sender, FrameReceivedEventArgs args)
        {
            // Native frames arrive on the render thread. Wake the UI once per
            // camera activation, rather than dispatching on every video frame.
            if (_disposed || System.Threading.Interlocked.Exchange(ref _localPreviewFrameReported, 1) != 0) return;
            try
            {
                await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
                {
                    if (_disposed) return;
                    RefreshPrivateVideoState();
                    UpdateLocalVideoSize();
                    Amugram.Common.StartupDiagnostics.Trace("call.localPreview.firstFrame="
                        + _privateLocalVideoSink?.PixelWidth + "x" + _privateLocalVideoSink?.PixelHeight
                        + " visual=" + _privateLocalVideoVisual?.Size);
                });
            }
            catch { /* Closing the call view must not affect camera transmission. */ }
        }

        private async void PrivateCameraSwitch_Click(object sender, RoutedEventArgs e)
        {
            if (_disposed || _voipService == null || PrivateCameraSwitch == null)
            {
                return;
            }

            ShowPrivateVideoChrome();
            PrivateCameraSwitch.IsEnabled = false;
            try
            {
                var switched = await _voipService.SwitchPrivateCallCameraAsync();
                if (!_disposed && switched && _privateLocalVideoSink != null)
                {
                    _privateLocalVideoSink.IsMirrored = _voipService.IsPrivateCallUsingFrontCamera;
                }
            }
            catch (Exception error)
            {
                // This is an async-void UI event. Letting a device/interop error
                // escape here would become an unhandled app exception and close
                // the whole client while the call is still active.
                StartupDiagnostics.Trace("call.camera.switch.uiError=" + error.GetType().Name + ":HRESULT=" + error.HResult.ToString("X8") + ":" + error.Message);
            }
            finally
            {
                if (!_disposed && PrivateCameraSwitch != null)
                {
                    PrivateCameraSwitch.IsEnabled = true;
                }
            }
        }

        private async void VoIPPage_PrivateVideoPointerReleased(object sender, PointerRoutedEventArgs e)
        {
            if (_disposed || !_privateRemoteVideoActive && !_privateLocalVideoEnabled ||
                PrivateVideoLayer == null || PrivateVideoLayer.Visibility != Visibility.Visible)
            {
                return;
            }

            // Never steal clicks from the actual call controls. Using a root-level
            // handledEventsToo handler is deliberate, so this exclusion is equally
            // deliberate.
            var source = e.OriginalSource as DependencyObject;
            if (IsPrivateVideoControlSource(source))
            {
                return;
            }

            var pointOnPage = e.GetCurrentPoint(this).Position;

            // Local PiP gets first refusal. This reproduces the group-call focus
            // path, but avoids relying on Tapped reaching a child behind call chrome.
            if (_privateLocalVideoEnabled && LocalVideoContainer != null &&
                LocalVideoContainer.Visibility == Visibility.Visible &&
                LocalVideoContainer.ActualWidth > 0 && LocalVideoContainer.ActualHeight > 0)
            {
                Point origin;
                try
                {
                    origin = LocalVideoContainer.TransformToVisual(this)
                        .TransformPoint(new Point(0, 0));
                }
                catch
                {
                    origin = new Point(-10000, -10000);
                }

                if (pointOnPage.X >= origin.X &&
                    pointOnPage.X <= origin.X + LocalVideoContainer.ActualWidth &&
                    pointOnPage.Y >= origin.Y &&
                    pointOnPage.Y <= origin.Y + LocalVideoContainer.ActualHeight)
                {
                    var localX = pointOnPage.X - origin.X;
                    var localY = pointOnPage.Y - origin.Y;
                    var normalizedX = localX / LocalVideoContainer.ActualWidth;
                    var normalizedY = localY / LocalVideoContainer.ActualHeight;

                    // Same service/native FocusAt path as the proven group-call
                    // implementation. Only draw the ring after native acceptance.
                    if (_voipService != null &&
                        _voipService.FocusPrivateCallCamera(normalizedX, normalizedY))
                    {
                        e.Handled = true;

                        var sequence = ++_privateFocusSequence;
                        const double size = 46;
                        Canvas.SetLeft(PrivateFocusRing, Math.Max(0, Math.Min(
                            LocalVideoContainer.ActualWidth - size, localX - size / 2)));
                        Canvas.SetTop(PrivateFocusRing, Math.Max(0, Math.Min(
                            LocalVideoContainer.ActualHeight - size, localY - size / 2)));
                        PrivateFocusRing.Visibility = Visibility.Visible;

                        await System.Threading.Tasks.Task.Delay(800);
                        if (!_disposed && sequence == _privateFocusSequence &&
                            PrivateFocusRing != null)
                        {
                            PrivateFocusRing.Visibility = Visibility.Collapsed;
                        }
                    }
                    return;
                }
            }

            // A tap anywhere else on the remote video toggles chrome manually.
            if (_privateRemoteVideoActive)
            {
                e.Handled = true;
                if (CallInfoOverlay.Visibility == Visibility.Visible ||
                    CallControlsPanel.Visibility == Visibility.Visible)
                {
                    HidePrivateVideoChrome();
                }
                else
                {
                    ShowPrivateVideoChrome();
                }
            }
        }

        private bool IsPrivateVideoControlSource(DependencyObject source)
        {
            for (var current = source; current != null; current = VisualTreeHelper.GetParent(current))
            {
                if (current == CallControlsPanel || current == PrivateVideoControls ||
                    current == PrivateVideoToggle || current == PrivateCameraSwitch ||
                    current == Mute || current == Discard || current == Accept ||
                    current == Close || current == Routing)
                {
                    return true;
                }

                if (current is ButtonBase)
                {
                    return true;
                }

                if (current == this)
                {
                    break;
                }
            }

            return false;
        }

        private void ShowPrivateVideoChrome()
        {
            CallInfoOverlay.Visibility = Visibility.Visible;
            CallControlsPanel.Visibility = Visibility.Visible;
            if (_controller != null && _controller.SupportsVideo)
            {
                PrivateVideoControls.Visibility = Visibility.Visible;
            }
        }

        private void HidePrivateVideoChrome()
        {
            CallInfoOverlay.Visibility = Visibility.Collapsed;
            CallControlsPanel.Visibility = Visibility.Collapsed;
            PrivateVideoControls.Visibility = Visibility.Collapsed;
        }

        private async void OnRemoteMediaStateUpdated(VoipManager sender, RemoteMediaStateUpdatedEventArgs args)
        {
            if (_disposed)
            {
                return;
            }

            await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
            {
                RemoteMutedBadge.Visibility = args != null && args.Audio == VoipAudioState.Muted
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                _privateRemoteVideoActive = args != null && args.Video != VoipVideoState.Inactive;
                UpdatePrivateVideoVisibility();
                if (_privateRemoteVideoActive)
                {
                    ShowPrivateVideoChrome();
                }
                else
                {
                    ShowPrivateVideoChrome();
                }
            });
        }

        private void UpdatePrivateVideoVisibility()
        {
            if (PrivateVideoLayer == null)
            {
                return;
            }

            var anyVideo = _privateRemoteVideoActive || _privateLocalVideoEnabled;
            PrivateVideoLayer.Visibility = anyVideo ? Visibility.Visible : Visibility.Collapsed;
            // The camera is the complete call background while video is active.
            // Hide the Amugram wallpaper whenever camera video is active. The
            // local preview remains a PiP over the caller identity; only a live
            // remote stream takes over the full call canvas.
            CallArtwork.Visibility = anyVideo ? Visibility.Collapsed : Visibility.Visible;
            CallIdentityPanel.Visibility = _privateRemoteVideoActive ? Visibility.Collapsed : Visibility.Visible;
            RemoteVideoHost.Visibility = _privateRemoteVideoActive ? Visibility.Visible : Visibility.Collapsed;
            EnsureRemoteVideoOutput();
            LocalVideoContainer.Visibility = _privateLocalVideoEnabled ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void Accept_Click(object sender, RoutedEventArgs e)
        {
            if (_voipService != null && !await _voipService.EnsureMicrophonePermissionAsync())
            {
                return;
            }

            if (_call.IsOutgoing && _call.State is CallStateDiscarded discarded && discarded.Reason is CallDiscardReasonDeclined)
            {
                _protoService.Send(new CreateCall(_call.UserId, CallProtocolFactory.CreateModern(), false));
            }
            else
            {
                _protoService.Send(new AcceptCall(_call.Id, CallProtocolFactory.CreateModern()));
            }
        }

        private void Hangup_Click(object sender, RoutedEventArgs e)
        {
            var call = _call;
            if (call == null)
            {
                return;
            }

            var relay = 0L;
            if (_controller != null)
            {
                relay = _controller.GetPreferredRelayId();
            }

            var duration = _state == VoipReadyState.Established ? DateTime.Now - _started : TimeSpan.Zero;
            _protoService.Send(new DiscardCall(call.Id, false, string.Empty, (int)duration.TotalSeconds, false, relay));
        }

        private void Routing_Click(object sender, RoutedEventArgs e)
        {
            _voipService?.ShowCallAudioOutputMenu(Routing, true);
        }

        private void Routing_Holding(object sender, HoldingRoutedEventArgs e)
        {
            if (e.HoldingState != Windows.UI.Input.HoldingState.Started) return;
            e.Handled = true;
            _voipService?.ShowCallAudioOutputMenu(Routing);
        }

        private void Routing_RightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            e.Handled = true;
            _voipService?.ShowCallAudioOutputMenu(Routing);
        }

        private async void CallAudioOutputChanged(object sender, EventArgs args)
        {
            if (_disposed || !_viewLoaded) return;
            await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
            {
                if (_disposed || !_viewLoaded) return;
                Routing.IsChecked = _voipService.IsCallSpeakerphone;
                Routing.Glyph = Routing.CheckedGlyph = _voipService.CallAudioOutputGlyph;
            });
        }

        private bool _isMuted;
        public bool IsMuted
        {
            get
            {
                return _isMuted;
            }
            set
            {
                _isMuted = value;

                if (_controller != null)
                {
                    _controller.IsMuted = value;
                }
            }
        }

        private async void AudioEndpointChanged(AudioRoutingManager sender, object args)
        {
            if (_disposed)
            {
                return;
            }

            await _voipService.RefreshCallAudioOutputsAsync();
        }

        private void DebugString_Holding(object sender, HoldingRoutedEventArgs e)
        {
            if (e.HoldingState == Windows.UI.Input.HoldingState.Started)
            {
                ShowDebugString();
            }
        }

        private void DebugString_Tapped(object sender, TappedRoutedEventArgs e)
        {
            if (_debugTapped >= 4)
            {
                _debugTapped = 0;
                ShowDebugString();
            }
            else
            {
                _debugTapped++;
            }
        }

        private async void ShowDebugString()
        {
            if (_controller == null)
            {
                return;
            }

            var debug = _controller.GetDebugInfo();
            var version = CallProtocolFactory.GetPreferredLibraryVersion();

            var text = new TextBlock();
            text.Text = debug;
            text.Margin = new Thickness(12, 16, 12, 0);
            text.Style = Application.Current.Resources["BodyTextBlockStyle"] as Style;

            var scroll = new ScrollViewer();
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.VerticalScrollMode = ScrollMode.Auto;
            scroll.Content = text;

            var dialog = new ContentPopup();
            dialog.Title = $"tgcalls {version}";
            dialog.Content = scroll;
            dialog.PrimaryButtonText = "OK";
            dialog.SecondaryButtonText = "Copy";
            dialog.SecondaryButtonClick += (s, args) =>
            {
                var package = new DataPackage();
                package.SetText(_controller?.GetDebugInfo() ?? debug);
                Clipboard.SetContent(package);
                Clipboard.Flush();
                args.Cancel = true;
            };
            dialog.Closed += (s, args) =>
            {
                _debugDialog = null;
                _debugTimer.Stop();
            };

            _debugDialog = dialog;
            _debugTimer.Start();

            await dialog.ShowQueuedAsync();
        }

        private void DebugTimer_Tick(object sender, object e)
        {
            if (_debugDialog == null || _controller == null)
            {
                _debugTimer.Stop();
                return;
            }

            if (_debugDialog.Content is ScrollViewer scroll && scroll.Content is TextBlock text)
            {
                text.Text = _controller.GetDebugInfo();
            }
        }
    }
}
