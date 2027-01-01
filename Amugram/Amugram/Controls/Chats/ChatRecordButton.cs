using System;
using System.Linq;
//using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Logs;
using Unigram.Native.Media;
using Amugram.ViewModels;
using Amugram.Views.Popups;
using Windows.Devices.Enumeration;
using Windows.Foundation;
using Windows.Graphics.Display;
using Windows.Media;
using Windows.Media.Capture;
using Windows.Media.Editing;
//using Windows.Media.Capture.Frames;
using Windows.Media.Effects;
using Windows.Media.MediaProperties;
using Windows.Storage;
using Windows.System;
using Windows.UI.Core;
using Windows.System.Display;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;

namespace Amugram.Controls.Chats
{
    public enum ChatRecordMode
    {
        Voice,
        Video
    }

    public sealed class RecordingReviewEventArgs : EventArgs
    {
        public RecordingReviewEventArgs(StorageFile file, TimeSpan duration)
        {
            File = file;
            Duration = duration;
        }

        public StorageFile File { get; }
        public TimeSpan Duration { get; }
    }

    public sealed class RecordingPreviewEventArgs : EventArgs
    {
        private readonly TaskCompletionSource<bool> _completion;
        public RecordingPreviewEventArgs(MediaCapture capture, TaskCompletionSource<bool> completion, int rotation = 0, bool isSending = false)
        { Capture = capture; _completion = completion; Rotation = rotation; IsSending = isSending; }
        public MediaCapture Capture { get; }
        public int Rotation { get; }
        public bool IsSending { get; }
        public void Complete(Exception error = null)
        {
            if (error == null) _completion.TrySetResult(true);
            else _completion.TrySetException(error);
        }
    }

    public class ChatRecordButton : GlyphToggleButton
    {
        public DialogViewModel ViewModel => DataContext as DialogViewModel;

        private DispatcherTimer _timer;
        private Recorder _recorder;

        private DateTime _start;
        private DateTime _pointerPressedAt;
        private bool _pointerIsDown;
        private bool _holdThresholdReached;
        private bool _gestureConsumed;
        private bool _releasingPointerCapture;
        private bool _pointerReleaseCompleted;
        private int _recordingAttemptVersion;
        private bool _useFrontCamera = true;
        private bool _cameraSwitchInProgress;

        public TimeSpan Elapsed => DateTime.Now - _start;

        public bool IsRecording => _recordingAudioVideo;
        public bool IsLocked => _recordingLocked;

        public ChatRecordMode Mode
        {
            get
            {
                return IsChecked.HasValue && IsChecked.Value ? ChatRecordMode.Video : ChatRecordMode.Voice;
            }
            set
            {
                var previous = Mode;
                IsChecked = value == ChatRecordMode.Video;

                AutomationProperties.SetName(this, value == ChatRecordMode.Video ? Strings.Resources.AccDescrVideoMessage : Strings.Resources.AccDescrVoiceMessage);
                ToolTipService.SetToolTip(this, value == ChatRecordMode.Video ? Strings.Resources.AccDescrVideoMessage : Strings.Resources.AccDescrVoiceMessage);
                if (previous != value) ModeChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public bool UsesFrontCamera => _useFrontCamera;

        public void ToggleCameraFacing()
        {
            if (IsRecording && Mode == ChatRecordMode.Video)
            {
                if (_cameraSwitchInProgress || _recorder == null) return;
                _cameraSwitchInProgress = true;
                _ = SwitchCameraDuringRecordingAsync();
                return;
            }
            _useFrontCamera = !_useFrontCamera;
            StartupDiagnostics.Trace("record.camera next=" + (_useFrontCamera ? "front" : "back"));
        }

        private async Task SwitchCameraDuringRecordingAsync()
        {
            try
            {
                if (await _recorder.SwitchCameraAsync(this, !_useFrontCamera))
                    _useFrontCamera = !_useFrontCamera;
            }
            catch (Exception ex)
            {
                StartupDiagnostics.Trace("record.camera segment-switch failed type=" + ex.GetType().Name + " hresult=0x" + ex.HResult.ToString("X8"));
            }
            finally { _cameraSwitchInProgress = false; }
        }

        public ChatRecordButton()
        {
            DefaultStyleKey = typeof(ChatRecordButton);

            Mode = ChatRecordMode.Voice;

            ClickMode = ClickMode.Release;
            Click += OnClick;
            Unloaded += OnRecordButtonUnloaded;

            _timer = new DispatcherTimer();
            // Telegram Android starts a held recording after a short 150 ms
            // guard. A longer delay makes camera mode feel unresponsive.
            _timer.Interval = TimeSpan.FromMilliseconds(150);
            _timer.Tick += (s, args) =>
            {
                Logger.Debug(Target.Recording, "Timer Tick, check for permissions");

                _timer.Stop();
                if (!_pointerIsDown || _recordingAudioVideo || _recordingLocked)
                {
                    return;
                }

                _holdThresholdReached = true;
                _gestureConsumed = true;
                StartupDiagnostics.Trace("record.gesture hold-threshold reached");
                var viewModel = ViewModel;
                var chat = viewModel?.Chat;
                if (chat == null)
                {
                    StartupDiagnostics.Trace("record.rights result=unavailable");
                    return;
                }

                StartRecordingRightsCheck(viewModel, chat, Mode, Dispatcher, this, _recordingAttemptVersion);
            };

            _recorder = Recorder.Current;
            _recorder.RecordingStarted += Current_RecordingStarted;
            _recorder.RecordingStopped += Current_RecordingStopped;
            _recorder.RecordingFailed += Current_RecordingFailed;
        }

        private void RecordAudioVideoRunnable(bool requireHeldPointer = true)
        {
            // Do not put this custom WinRT XAML control in an async state
            // machine. On ARM .NET Native the continuation can fail converting
            // IInspectable back to ChatRecordButton after the permission await.
            var button = this;
            var mode = Mode;
            var dispatcher = Dispatcher;
            var attemptVersion = _recordingAttemptVersion;
            _calledRecordRunnable = true;
            _recordAudioVideoRunnableStarted = true;
            StartupDiagnostics.Trace("record.permission.check begin");
            var hasAccess = false;
            try
            {
                hasAccess = HasDeviceAccess(mode);
            }
            catch
            {
                StartupDiagnostics.Trace("record.permission.fast-path failed=exception");
            }
            if (hasAccess)
            {
                StartupDiagnostics.Trace("record.permission.fast-path allowed=True");
                CompletePermissionCheck(null, mode, attemptVersion, requireHeldPointer);
                return;
            }

            CheckAccessAsync(mode, dispatcher).ContinueWith(task =>
            {
                if (task.IsFaulted || task.IsCanceled)
                {
                    StartupDiagnostics.Trace("record.permission.check failed=exception");
                }
                else
                {
                    StartupDiagnostics.Trace("record.permission.check completed");
                }
                StartupDiagnostics.Trace("record.permission.dispatch queued");
                try
                {
                    var operation = dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
                    {
                        StartupDiagnostics.Trace("record.permission.dispatch entered");
                        button.CompletePermissionCheck(task, mode, attemptVersion, requireHeldPointer);
                    });
                    operation.Completed = (action, status) =>
                    {
                        if (status != Windows.Foundation.AsyncStatus.Completed)
                        {
                            StartupDiagnostics.Trace("record.permission.dispatch failed");
                        }
                    };
                }
                catch
                {
                    StartupDiagnostics.Trace("record.permission.dispatch failed");
                }
            }, TaskScheduler.Default);
        }

        private static bool HasDeviceAccess(ChatRecordMode mode)
        {
            var audio = DeviceAccessInformation.CreateFromDeviceClass(DeviceClass.AudioCapture);
            if (audio.CurrentStatus != DeviceAccessStatus.Allowed)
            {
                return false;
            }

            if (mode == ChatRecordMode.Video)
            {
                var video = DeviceAccessInformation.CreateFromDeviceClass(DeviceClass.VideoCapture);
                return video.CurrentStatus == DeviceAccessStatus.Allowed;
            }

            return true;
        }

        private void CompletePermissionCheck(Task<bool> task, ChatRecordMode mode, int attemptVersion, bool requireHeldPointer)
        {
            StartupDiagnostics.Trace("record.permission.complete entered");
            if (attemptVersion != _recordingAttemptVersion ||
                (requireHeldPointer && (!_pointerIsDown || !_holdThresholdReached)))
            {
                StartupDiagnostics.Trace("record.start skipped=gesture-canceled-or-unloaded");
                _recordAudioVideoRunnableStarted = false;
                _timer.Stop();
                ClickMode = ClickMode.Release;
                return;
            }

            if (task != null && (task.IsFaulted || task.IsCanceled))
            {
                StartupDiagnostics.Trace("record.permission.check failed=exception");
                _recordAudioVideoRunnableStarted = false;
                _timer.Stop();
                ClickMode = ClickMode.Release;
                return;
            }

            if (task != null && !task.Result)
            {
                StartupDiagnostics.Trace("record.permission.result allowed=False");
                _recordAudioVideoRunnableStarted = false;
                _timer.Stop();
                ClickMode = ClickMode.Release;
                return;
            }

            StartupDiagnostics.Trace("record.permission.result allowed=True");
            Logger.Debug(Target.Recording, "Permissions granted, mode: " + mode);

            try
            {
                _recordAudioVideoRunnableStarted = true;
                StartupDiagnostics.Trace("record.start requested");
                _recorder.Start(this, mode, ViewModel.Chat);
                UpdateRecordingInterface();
            }
            catch
            {
                StartupDiagnostics.Trace("record.start failed=exception");
                _recordAudioVideoRunnableStarted = false;
                _recordingAudioVideo = false;
                _timer.Stop();
                ClickMode = ClickMode.Release;
                UpdateRecordingInterface();
            }
        }

        private void OnRecordButtonUnloaded(object sender, RoutedEventArgs e)
        {
            // Invalidate a pending permission request without querying IsLoaded
            // from the native async continuation. That property access caused
            // InvalidCast_WinRT on the ARM release runtime.
            _recordingAttemptVersion++;
            _timer.Stop();
            _pointerIsDown = false;
            _holdThresholdReached = false;
            if (_recordingAudioVideo || _recordAudioVideoRunnableStarted)
            {
                StopRecording(true);
                _recordingAudioVideo = false;
                _recordAudioVideoRunnableStarted = false;
                UpdateRecordingInterface();
            }
            _recordAudioVideoRunnableStarted = false;
            ClickMode = ClickMode.Release;
            StartupDiagnostics.Trace("record.permission.cancelled=unloaded");
        }

        private void Current_RecordingStarted(object sender, EventArgs e)
        {
            StartupDiagnostics.Trace("record.capture started");
            if (!_recordingAudioVideo)
            {
                _recordingAudioVideo = true;
                _recordAudioVideoRunnableStarted = false;
                UpdateRecordingInterface();

                if (_enqueuedLocking)
                {
                    LockRecording();
                }
            }
        }

        private void Current_RecordingStopped(object sender, EventArgs e)
        {
            StartupDiagnostics.Trace("record.capture stopped");
            if (_recordingAudioVideo)
            {
                // cancel typing
                _recordingAudioVideo = false;
                UpdateRecordingInterface();
            }
        }

        private void Current_RecordingFailed(object sender, EventArgs e)
        {
            StartupDiagnostics.Trace("record.capture failed");
            // Capture can fail before Recorder raises RecordingStarted (for
            // example camera initialization or preview startup). In that
            // path recordInterfaceState is still 0, so the ordinary stopped
            // transition would silently return and leave ChatView's composer
            // overlay/icons in their recording state.
            _recordAudioVideoRunnableStarted = false;
            _recordingAudioVideo = false;
            _recordingLocked = false;
            _enqueuedLocking = false;

            if (recordInterfaceState != 0)
            {
                UpdateRecordingInterface();
                return;
            }

            this.BeginOnUIThread(() =>
            {
                ClickMode = ClickMode.Release;
                RecordingStopped?.Invoke(this, EventArgs.Empty);
            });
        }

        private int recordInterfaceState;

        private DisplayRequest _request;

        private void UpdateRecordingInterface()
        {
            Logger.Debug(Target.Recording, "Updating interface, state: " + recordInterfaceState);

            if (_recordingLocked && _recordingAudioVideo)
            {
                if (recordInterfaceState == 2)
                {
                    return;
                }
                recordInterfaceState = 2;

                this.BeginOnUIThread(() =>
                {
                    VisualStateManager.GoToState(this, "Locked", false);

                    ClickMode = ClickMode.Press;
                    RecordingLocked?.Invoke(this, EventArgs.Empty);
                });
            }
            else if (_recordingAudioVideo)
            {
                if (recordInterfaceState == 1)
                {
                    return;
                }
                recordInterfaceState = 1;

                _recordingLocked = false;

                _start = DateTime.Now;

                this.BeginOnUIThread(() =>
                {
                    VisualStateManager.GoToState(this, "Started", false);

                    ClickMode = ClickMode.Release;
                    RecordingStarted?.Invoke(this, EventArgs.Empty);

                    try
                    {
                        if (_request == null)
                        {
                            _request = new DisplayRequest();
                            _request.RequestActive();
                        }
                    }
                    catch { }
                });
            }
            else
            {
                if (recordInterfaceState == 0)
                {
                    return;
                }
                recordInterfaceState = 0;

                _recordingLocked = false;

                this.BeginOnUIThread(() =>
                {
                    VisualStateManager.GoToState(this, "Stopped", false);

                    ClickMode = ClickMode.Release;
                    RecordingStopped?.Invoke(this, EventArgs.Empty);

                    if (_request != null)
                    {
                        try
                        {
                            _request.RequestRelease();
                            _request = null;
                        }
                        catch { }
                    }
                });
            }

            Logger.Debug(Target.Recording, "Updated interface, state: " + recordInterfaceState);
        }

        // Mode is changed explicitly only for a short tap in OnClick. The base
        // ToggleButton must not change IsChecked before the gesture is classified.
        protected override void OnToggle() { }

        private void OnClick(object sender, RoutedEventArgs e)
        {
            StartupDiagnostics.Trace("record.click mode=" + ClickMode);
            if (_releasingPointerCapture && _gestureConsumed && !_recordingLocked) return;
            if (_recordingLocked)
            {
                if (!_hasRecordVideo || _calledRecordRunnable)
                {
                    StopRecording(false);
                    _recordingAudioVideo = false;
                    UpdateRecordingInterface();
                }
                return;
            }

            if (_recordingAudioVideo)
            {
                StartupDiagnostics.Trace("record.gesture release-stop");
                StopRecording(false);
                _recordingAudioVideo = false;
                UpdateRecordingInterface();
                return;
            }

            if (_holdThresholdReached || _gestureConsumed)
            {
                if (_recordAudioVideoRunnableStarted)
                {
                    StartupDiagnostics.Trace("record.gesture release-cancel-pending-start");
                    StopRecording(true);
                    _recordAudioVideoRunnableStarted = false;
                }
                // The user held long enough to request recording, but rights or
                // device permission is still pending. Do not turn that hold
                // into a mode switch or start capture after the release.
                StartupDiagnostics.Trace("record.gesture release-before-capture");
                ClickMode = ClickMode.Release;
                return;
            }

            Mode = Mode == ChatRecordMode.Video ? ChatRecordMode.Voice : ChatRecordMode.Video;
            StartupDiagnostics.Trace("record.gesture mode-switch mode=" + Mode);
            ClickMode = ClickMode.Release;
        }

        private static void StartRecordingRightsCheck(DialogViewModel viewModel, Chat chat, ChatRecordMode mode, CoreDispatcher dispatcher, ChatRecordButton button, int attemptVersion)
        {
            Task<bool> rightsTask;
            try
            {
                rightsTask = viewModel.VerifyRightsAsync(chat, x => CanSendRecording(x, mode), Strings.Resources.GlobalAttachMediaRestricted, Strings.Resources.AttachMediaRestrictedForever, Strings.Resources.AttachMediaRestricted);
            }
            catch
            {
                button.RestoreAfterRightsFailure();
                return;
            }

            if (rightsTask.IsCompleted)
            {
                button.CompleteRightsCheck(rightsTask, mode, attemptVersion);
                return;
            }

            rightsTask.ContinueWith(task =>
            {
                dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => button.CompleteRightsCheck(task, mode, attemptVersion));
            }, TaskScheduler.Default);
        }

        private void RestoreAfterRightsFailure()
        {
            StartupDiagnostics.Trace("record.rights check=exception");
            ClickMode = ClickMode.Release;
        }

        private void CompleteRightsCheck(Task<bool> task, ChatRecordMode mode, int attemptVersion)
        {
            if (attemptVersion != _recordingAttemptVersion || !_pointerIsDown || !_holdThresholdReached)
            {
                StartupDiagnostics.Trace("record.rights skipped=gesture-released");
                return;
            }

            if (task.IsFaulted || task.IsCanceled)
            {
                RestoreAfterRightsFailure();
                return;
            }

            var restricted = task.Result;
            StartupDiagnostics.Trace("record.rights result=" + (restricted ? "denied" : "allowed"));
            if (restricted)
            {
                // Authorization can finish after the pointer has already
                // been released. Restore the initial state so the next tap
                // starts a fresh press instead of entering the release path.
                ClickMode = ClickMode.Release;
                return;
            }

            _calledRecordRunnable = false;
            _recordAudioVideoRunnableStarted = false;
            RecordAudioVideoRunnable();
        }

        protected override void OnPointerPressed(PointerRoutedEventArgs e)
        {
            StartupDiagnostics.Trace("record.pointer pressed");
            _pointerPressedAt = DateTime.UtcNow;
            _gestureConsumed = false;
            _pointerReleaseCompleted = false;
            if (!_recordingLocked && !_recordingAudioVideo)
            {
                _pointerIsDown = true;
                _holdThresholdReached = false;
                _recordingAttemptVersion++;
                _timer.Stop();
                _timer.Start();
            }
            base.OnPointerPressed(e);
            // ToggleButton owns pointer capture for its routed press/release.
            // Capturing again from this custom WinRT XAML type can trigger
            // MissingMetadataType InvalidCast on ARM Release/AOT.
        }

        protected override void OnPointerReleased(PointerRoutedEventArgs e)
        {
            _pointerIsDown = false;
            _timer.Stop();
            // ButtonBase does not raise Click when recording animations have
            // moved the pressed button away from the release position. A held
            // recording must finalize on physical release regardless of Click.
            if (!_recordingLocked && (_recordingAudioVideo || _recordAudioVideoRunnableStarted))
            {
                _gestureConsumed = true;
                StartupDiagnostics.Trace("record.gesture pointer-release finalize");
                StopRecording(!_recordingAudioVideo);
                _recordingAudioVideo = false;
                _recordAudioVideoRunnableStarted = false;
                UpdateRecordingInterface();
            }
            if (!_recordingAudioVideo && !_recordingLocked && _holdThresholdReached)
            {
                // Invalidate a pending rights/device check before its UI
                // continuation can start capture after the finger is lifted.
                _recordingAttemptVersion++;
            }

            // ButtonBase may release its own capture while processing the
            // release. Treat that expected loss as part of this gesture.
            _releasingPointerCapture = true;
            base.OnPointerReleased(e);
            _releasingPointerCapture = false;
            // XAML can report the capture loss after the base release callback
            // has returned. That is still the expected end of this gesture.
            _pointerReleaseCompleted = true;

            Logger.Debug(Target.Recording, "OnPointerReleased");
            StartupDiagnostics.Trace("record.pointer released");
            _holdThresholdReached = false;
        }

        protected override void OnPointerCanceled(PointerRoutedEventArgs e)
        {
            base.OnPointerCanceled(e);
            _pointerIsDown = false;
            _recordingAttemptVersion++;

            Logger.Debug(Target.Recording, "OnPointerCanceled");

            OnRelease();
            _timer.Stop();
            _holdThresholdReached = false;
            ClickMode = ClickMode.Release;
        }

        protected override void OnPointerCaptureLost(PointerRoutedEventArgs e)
        {
            base.OnPointerCaptureLost(e);

            if (_releasingPointerCapture || _pointerReleaseCompleted)
            {
                _pointerReleaseCompleted = false;
                return;
            }

            _recordingAttemptVersion++;
            _pointerIsDown = false;

            Logger.Debug(Target.Recording, "OnPointerCaptureLost");

            OnRelease();
            _timer.Stop();
            _holdThresholdReached = false;
            ClickMode = ClickMode.Release;
        }

        private void OnRelease()
        {
            if (_recordingLocked)
            {
                Logger.Debug(Target.Recording, "Recording is locked, abort");
                return;
            }
            if (_recordingAudioVideo || _recordAudioVideoRunnableStarted)
            {
                Logger.Debug(Target.Recording, "Canceling recording after gesture interruption");
                StopRecording(true);
                _recordingAudioVideo = false;
                _recordAudioVideoRunnableStarted = false;
                UpdateRecordingInterface();
            }
        }

        private static async Task<bool> CheckAccessAsync(ChatRecordMode mode, CoreDispatcher dispatcher)
        {
            var audioPermission = await CheckDeviceAccessAsync(true, ChatRecordMode.Voice, dispatcher);
            if (audioPermission == false)
            {
                return false;
            }

            if (mode == ChatRecordMode.Video)
            {
                var videoPermission = await CheckDeviceAccessAsync(false, ChatRecordMode.Video, dispatcher);
                if (videoPermission == false)
                {
                    return false;
                }
            }

            return true;
        }

        private static Task<bool> CheckDeviceAccessAsync(bool audio, ChatRecordMode mode, CoreDispatcher dispatcher)
        {
            var access = DeviceAccessInformation.CreateFromDeviceClass(audio ? DeviceClass.AudioCapture : DeviceClass.VideoCapture);
            if (access.CurrentStatus == DeviceAccessStatus.Unspecified)
            {
                // Do not initialize and immediately dispose a throwaway camera
                // here. The real recorder performs the permission request and
                // keeps that MediaCapture instance for preview and recording.
                StartupDiagnostics.Trace("record.permission.capture-initialize deferred mode=" + mode);
                return Task.FromResult(true);
            }
            else if (access.CurrentStatus != DeviceAccessStatus.Allowed)
            {
                var message = audio
                    ? mode == ChatRecordMode.Voice
                    ? Strings.Resources.PermissionNoAudio
                    : Strings.Resources.PermissionNoAudioVideo
                    : Strings.Resources.PermissionNoCamera;

                var ignored = dispatcher.RunAsync(CoreDispatcherPriority.Normal, async () =>
                {
                    var confirm = await MessagePopup.ShowAsync(message, Strings.Resources.AppName, Strings.Resources.PermissionOpenSettings, Strings.Resources.OK);
                    if (confirm == ContentDialogResult.Primary)
                    {
                        await Launcher.LaunchUriAsync(new Uri("ms-settings:appsfeatures-app"));
                    }
                });

                return Task.FromResult(false);
            }

            return Task.FromResult(true);
        }

        // Keep the upstream voice/video mode switch enabled. A short press
        // changes the glyph; holding the selected mode starts recording.
        private readonly bool _hasRecordVideo = true;

        private bool _calledRecordRunnable;
        private bool _recordAudioVideoRunnableStarted;

        private bool _recordingAudioVideo;

        private bool _recordingLocked;
        private bool _enqueuedLocking;

        public void CancelRecording()
        {
            StartupDiagnostics.Trace("record.capture cancel requested");
            _recordingAttemptVersion++;
            _pointerIsDown = false;
            _holdThresholdReached = false;
            _timer.Stop();
            StopRecording(true);
            _recordingAudioVideo = false;
            _recordAudioVideoRunnableStarted = false;
            UpdateRecordingInterface();
        }

        public void LockRecording()
        {
            Logger.Debug(Target.Recording, "Locking recording");

            _enqueuedLocking = false;
            _recordingLocked = true;
            UpdateRecordingInterface();
        }

        public async void ToggleRecording()
        {
            if (_recordingLocked)
            {
                if (!_hasRecordVideo || _calledRecordRunnable)
                {
                    StopRecording(false);
                    _recordingAudioVideo = false;
                    UpdateRecordingInterface();
                }
            }
            else
            {
                var chat = ViewModel.Chat;
                if (chat == null)
                {
                    return;
                }

                var mode = Mode;
                var restricted = await ViewModel.VerifyRightsAsync(chat, x => CanSendRecording(x, mode), Strings.Resources.GlobalAttachMediaRestricted, Strings.Resources.AttachMediaRestrictedForever, Strings.Resources.AttachMediaRestricted);
                if (restricted)
                {
                    return;
                }

                _enqueuedLocking = true;
                RecordAudioVideoRunnable();
            }
        }

        private static bool CanSendRecording(ChatPermissions permissions, ChatRecordMode mode)
        {
            if (permissions == null)
            {
                return false;
            }

            return mode == ChatRecordMode.Video
                ? permissions.CanSendVideoNotes
                : permissions.CanSendVoiceNotes;
        }

        public event EventHandler RecordingStarted;
        public event EventHandler ModeChanged;
        public event EventHandler RecordingStopped;
        public event EventHandler RecordingLocked;
        public event EventHandler RecordingSendCompleted;
        public event EventHandler<RecordingReviewEventArgs> RecordingReadyForReview;
        public event EventHandler<RecordingPreviewEventArgs> VideoPreviewStarting;
        public event EventHandler<RecordingPreviewEventArgs> VideoPreviewStopping;

        internal async Task<bool> StartVideoPreviewAsync(MediaCapture capture)
        {
            var handler = VideoPreviewStarting;
            if (capture == null || handler == null) return false;
            var completion = new TaskCompletionSource<bool>();
            await Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
            {
                var rotation = _recorder.GetVideoRotation(capture);
                handler(this, new RecordingPreviewEventArgs(capture, completion, rotation));
            });
            await completion.Task;
            return true;
        }

        internal async Task StopVideoPreviewAsync(MediaCapture capture, bool isSending = false)
        {
            var handler = VideoPreviewStopping;
            if (capture == null || handler == null) return;
            var completion = new TaskCompletionSource<bool>();
            StartupDiagnostics.Trace("record.preview.stop begin");
            await Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => handler(this, new RecordingPreviewEventArgs(capture, completion, isSending: isSending)));
            if (await Task.WhenAny(completion.Task, Task.Delay(2000)) != completion.Task)
                StartupDiagnostics.Trace("record.preview.stop timeout; continuing recorder finalization");
            else await completion.Task;
            StartupDiagnostics.Trace("record.preview.stop complete");
        }

        private void StopRecording(bool cancel, bool deferVideoSend = false)
        {
            var dispatcher = Dispatcher;
            var button = this;
            _recorder.Stop(ViewModel, cancel, deferVideoSend, args =>
            {
                try
                {
                    dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
                    {
                        button.RecordingSendCompleted?.Invoke(button, EventArgs.Empty);
                        if (args != null)
                        {
                            button.RecordingReadyForReview?.Invoke(button, args);
                        }
                    });
                }
                catch (Exception ex)
                {
                    StartupDiagnostics.Trace("record.send-completion dispatch failed hresult=0x" + ex.HResult.ToString("X8"));
                }
            });
        }

        public void SendPendingRecording()
        {
            SendPendingRecording(null);
        }

        public void SendPendingRecording(Action<bool> completed)
        {
            _recorder.SendPending(ViewModel, sent => DispatchPendingSendCompleted(sent, completed));
        }

        public void CancelPendingRecording()
        {
            _recorder.CancelPending(completed: () => DispatchRecordingCompleted());
        }

        private void DispatchRecordingCompleted()
        {
            var dispatcher = Dispatcher;
            var button = this;
            try
            {
                dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => button.RecordingSendCompleted?.Invoke(button, EventArgs.Empty));
            }
            catch { }
        }

        private void DispatchPendingSendCompleted(bool sent, Action<bool> completed)
        {
            var dispatcher = Dispatcher;
            var button = this;
            try
            {
                dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
                {
                    if (sent)
                    {
                        button.RecordingSendCompleted?.Invoke(button, EventArgs.Empty);
                    }
                    completed?.Invoke(sent);
                });
            }
            catch { completed?.Invoke(false); }
        }

        public class Recorder
        {
            public event EventHandler RecordingFailed;
            public event EventHandler RecordingStarted;
            public event EventHandler RecordingStopped;
            public event EventHandler RecordingTooShort;

            //public event EventHandler<float[]> QuantumProcessed;

            [ThreadStatic]
            private static Recorder _current;
            public static Recorder Current => _current = _current ?? new Recorder();

            // MediaCapture initialization must run on the UI thread. Serialize
            // operations while retaining the caller's synchronization context.
            private readonly SemaphoreSlim _recordQueue = new SemaphoreSlim(1, 1);

            private async Task RunCaptureOperationAsync(Func<Task> operation)
            {
                await _recordQueue.WaitAsync();
                try { await operation(); }
                finally { _recordQueue.Release(); }
            }

            private OpusRecorder _recorder;
            private StorageFile _file;
            private ChatRecordMode _mode;
            private Chat _chat;
            private ChatRecordButton _button;
            private DateTime _start;
            private StorageFile _pendingFile;
            private Chat _pendingChat;
            private ChatRecordMode _pendingMode;
            private bool _pendingMirroring;
            private int _pendingDuration;
            private bool _pendingSendInProgress;

            //private MediaFrameReader _reader;

            public Recorder()
            {
            }

            internal int GetVideoRotation(MediaCapture capture)
            {
                var recorder = _recorder;
                if (recorder == null || recorder.m_mediaCapture != capture || recorder._externalCamera)
                    return 0;

                // Use the selected sensor for the whole segment, including a camera switch.
                // The front sensor faces the opposite direction on portrait-first phones.
                var front = recorder._mirroringPreview;
                switch (DisplayInformation.GetForCurrentView().CurrentOrientation)
                {
                    case DisplayOrientations.Portrait: recorder.Rotation = front ? 270 : 90; break;
                    case DisplayOrientations.PortraitFlipped: recorder.Rotation = front ? 90 : 270; break;
                    case DisplayOrientations.LandscapeFlipped: recorder.Rotation = 180; break;
                    default: recorder.Rotation = 0; break;
                }
                return recorder.Rotation;
            }

            public async Task<bool> SwitchCameraAsync(ChatRecordButton button, bool useFront)
            {
                if (_recorder == null || _mode != ChatRecordMode.Video) return false;
                var result = new TaskCompletionSource<bool>();
                await RunCaptureOperationAsync(async () =>
                {
                    try { result.TrySetResult(await _recorder.SwitchCameraCoreAsync(button, useFront)); }
                    catch (Exception ex)
                    {
                        StartupDiagnostics.Trace("record.camera switch queue failed hresult=0x" + ex.HResult.ToString("X8"));
                        result.TrySetResult(false);
                    }
                });
                return await result.Task;
            }

            public async void Start(ChatRecordButton button, ChatRecordMode mode, Chat chat)
            {
                Logger.Debug(Target.Recording, "Start invoked, mode: " + mode);

                await RunCaptureOperationAsync(async () =>
                {
                    Logger.Debug(Target.Recording, "Enqueued start invoked");

                    if (_recorder != null || _pendingFile != null)
                    {
                        Logger.Debug(Target.Recording, "_recorder != null, abort");
                        StartupDiagnostics.Trace("record.capture failed stage=recorder-busy");

                        RecordingFailed?.Invoke(this, EventArgs.Empty);
                        return;
                    }

                    // Create a new temporary file for the recording
                    var fileName = string.Format(mode == ChatRecordMode.Video
                        ? "video_{0:yyyy}-{0:MM}-{0:dd}_{0:HH}-{0:mm}-{0:ss}.mp4"
                        : "voice_{0:yyyy}-{0:MM}-{0:dd}_{0:HH}-{0:mm}-{0:ss}.ogg", DateTime.Now);
                    var cache = await ApplicationData.Current.TemporaryFolder.CreateFileAsync(fileName, CreationCollisionOption.GenerateUniqueName);

                    var failureStage = "capture-create";
                    try
                    {
                        _mode = mode;
                        _file = cache;
                        _chat = chat;
                        _button = button;
                        _recorder = new OpusRecorder(cache, mode == ChatRecordMode.Video);

                        failureStage = "media-capture-create";
                        _recorder.m_mediaCapture = new MediaCapture();

                        if (mode == ChatRecordMode.Video)
                        {
                            var desiredPanel = button.UsesFrontCamera
                                ? Windows.Devices.Enumeration.Panel.Front
                                : Windows.Devices.Enumeration.Panel.Back;
                            var cameraDevice = await _recorder.FindCameraDeviceByPanelAsync(desiredPanel);
                            if (cameraDevice == null)
                                throw new InvalidOperationException("No camera capture device is available.");
                            StartupDiagnostics.Trace("record.capture video-device selected facing=" + desiredPanel);

                            // Figure out where the camera is located
                            if (cameraDevice.EnclosureLocation == null || cameraDevice.EnclosureLocation.Panel == Windows.Devices.Enumeration.Panel.Unknown)
                            {
                                // No information on the location of the camera, assume it's an external camera, not integrated on the device
                                _recorder._externalCamera = true;
                            }
                            else
                            {
                                // Camera is fixed on the device
                                _recorder._externalCamera = false;

                                // Only mirror the preview if the camera is on the front panel
                                _recorder._mirroringPreview = cameraDevice.EnclosureLocation.Panel == Windows.Devices.Enumeration.Panel.Front;
                            }

                            _recorder.settings.VideoDeviceId = cameraDevice.Id;
                        }

                        failureStage = "media-capture-initialize";
                        await _recorder.InitializeCaptureAsync();
                        StartupDiagnostics.Trace("record.capture initialized");

                        if (mode == ChatRecordMode.Video)
                        {
                            failureStage = "video-preview-start";
                            await button.StartVideoPreviewAsync(_recorder.m_mediaCapture);
                            StartupDiagnostics.Trace("record.preview started");
                        }

                        Logger.Debug(Target.Recording, "Devices initialized, starting");

                        //await InitializeQuantumAsync();
                        failureStage = "opus-recorder-start";
                        await _recorder.StartAsync();
                        StartupDiagnostics.Trace("record.capture opus-started");

                        Logger.Debug(Target.Recording, "Recording started at " + DateTime.Now);

                        _start = DateTime.Now;
                    }
                    catch (Exception ex)
                    {
                        Logger.Debug(Target.Recording, "Failed to initialize devices, abort: " + ex);
                        StartupDiagnostics.Trace("record.capture failed stage=" + failureStage + " type=" + ex.GetType().Name + " hresult=0x" + ex.HResult.ToString("X8"));

                        //if (_reader != null)
                        //{
                        //    _reader.FrameArrived -= OnAudioFrameArrived;

                        //    _reader.Dispose();
                        //    _reader = null;
                        //}

                        if (mode == ChatRecordMode.Video && _recorder?.m_mediaCapture != null)
                        {
                            try { await button.StopVideoPreviewAsync(_recorder.m_mediaCapture); } catch { }
                        }
                        _recorder?.Dispose();
                        _recorder = null;

                        _file = null;

                        RecordingFailed?.Invoke(this, EventArgs.Empty);
                        return;
                    }

                    RecordingStarted?.Invoke(this, EventArgs.Empty);
                });
            }

            //public async Task InitializeQuantumAsync()
            //{
            //    var test = _recorder.m_mediaCapture.FrameSources.ToArray();

            //    var frameSource = _recorder.m_mediaCapture.FrameSources.FirstOrDefault(x => x.Value.Info.MediaStreamType == MediaStreamType.Audio);
            //    if (frameSource.Value == null)
            //    {
            //        Logger.Info("No audio frame source was found.");
            //        return;
            //    }

            //    var format = frameSource.Value.CurrentFormat;
            //    if (format.Subtype != MediaEncodingSubtypes.Float)
            //    {
            //        Logger.Info("No audio frame source was found.");
            //        return;
            //    }

            //    if (/*format.AudioEncodingProperties.ChannelCount != 1 ||*/ format.AudioEncodingProperties.SampleRate != 48000)
            //    {
            //        Logger.Info("No audio frame source was found.");
            //        return;
            //    }

            //    var mediaFrameReader = await _recorder.m_mediaCapture.CreateFrameReaderAsync(frameSource.Value);

            //    // Optionally set acquisition mode. Buffered is the default mode for audio.
            //    mediaFrameReader.AcquisitionMode = MediaFrameReaderAcquisitionMode.Realtime;
            //    mediaFrameReader.FrameArrived += OnAudioFrameArrived;

            //    var status = await mediaFrameReader.StartAsync();
            //    if (status != MediaFrameReaderStartStatus.Success)
            //    {
            //        Logger.Info("The MediaFrameReader couldn't start.");
            //    }

            //    _reader = mediaFrameReader;
            //}

            //private const int BUFFER_SIZE = 1024;
            //private const int MAX_BUFFER_SIZE = BUFFER_SIZE * 8;
            //private readonly FastFourierTransform _fft = new FastFourierTransform(BUFFER_SIZE, 48000);
            //private int _lastUpdateTime;

            //[ComImport]
            //[Guid("5B0D3235-4DBA-4D44-865E-8F1D0E4FD04D")]
            //[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
            //unsafe interface IMemoryBufferByteAccess
            //{
            //    void GetBuffer(out byte* buffer, out uint capacity);
            //}

            //private unsafe void OnAudioFrameArrived(MediaFrameReader sender, MediaFrameArrivedEventArgs args)
            //{
            //    using var reference = sender.TryAcquireLatestFrame();
            //    if (reference == null)
            //    {
            //        return;
            //    }

            //    if (Environment.TickCount - _lastUpdateTime < 64)
            //    {
            //        return;
            //    }

            //    _lastUpdateTime = Environment.TickCount;

            //    using var frame = reference.AudioMediaFrame.GetAudioFrame();

            //    using var audioBuffer = frame.LockBuffer(AudioBufferAccessMode.Read);
            //    using var bufferReference = audioBuffer.CreateReference();

            //    // Get the buffer from the AudioFrame
            //    ((IMemoryBufferByteAccess)bufferReference).GetBuffer(out byte* buffer, out uint capacity);

            //    if (capacity < BUFFER_SIZE /*> MAX_BUFFER_SIZE || len == 0*/)
            //    {
            //        //audioUpdateHandler.removeCallbacksAndMessages(null);
            //        //audioVisualizerDelegate.onVisualizerUpdate(false, true, null);
            //        return;
            //        //                len = MAX_BUFFER_SIZE;
            //        //                byte[] bytes = new byte[BUFFER_SIZE];
            //        //                buffer.get(bytes);
            //        //                byteBuffer.put(bytes, 0, BUFFER_SIZE);
            //    }
            //    else
            //    {
            //        //byteBuffer.put(buffer);
            //    }

            //    capacity = BUFFER_SIZE;

            //    _fft.Forward((short*)buffer, BUFFER_SIZE);

            //    float sum = 0;
            //    for (int i = 0; i < capacity; i++)
            //    {
            //        float r = _fft.SpectrumReal[i];
            //        float img = _fft.SpectrumImaginary[i];
            //        float peak = (float)MathF.Sqrt(r * r + img * img) / 30f;
            //        if (peak > 1f)
            //        {
            //            peak = 1f;
            //        }
            //        else if (peak < 0)
            //        {
            //            peak = 0;
            //        }
            //        sum += peak * peak;
            //    }
            //    float amplitude = MathF.Sqrt(sum / capacity);

            //    float[] partsAmplitude = new float[7];
            //    partsAmplitude[6] = amplitude;
            //    if (amplitude < 0.4f)
            //    {
            //        for (int k = 0; k < 7; k++)
            //        {
            //            partsAmplitude[k] = 0;
            //        }
            //    }
            //    else
            //    {
            //        int part = (int)capacity / 6;

            //        for (int k = 0; k < 6; k++)
            //        {
            //            int start = part * k;
            //            float r = _fft.SpectrumReal[start];
            //            float img = _fft.SpectrumImaginary[start];
            //            partsAmplitude[k] = MathF.Sqrt(r * r + img * img) / 30f;

            //            if (partsAmplitude[k] > 1f)
            //            {
            //                partsAmplitude[k] = 1f;
            //            }
            //            else if (partsAmplitude[k] < 0)
            //            {
            //                partsAmplitude[k] = 0;
            //            }
            //        }
            //    }

            //    QuantumProcessed?.Invoke(this, partsAmplitude);
            //}

            public async void Stop(DialogViewModel viewModel, bool cancel, bool deferVideoSend, Action<RecordingReviewEventArgs> completed)
            {
                Logger.Debug(Target.Recording, "Stop invoked, cancel: " + cancel);
                RecordingReviewEventArgs reviewArgs = null;
                Func<Task> sendAfterStop = null;

                try
                {
                    await RunCaptureOperationAsync(async () =>
                    {
                    Logger.Debug(Target.Recording, "Enqueued stop invoked");

                    var recorder = _recorder;
                    var file = _file;
                    var mode = _mode;
                    var chat = _chat;
                    _recorder = null;
                    _file = null;

                    //var reader = _reader;

                    if (recorder == null || file == null || chat == null)
                    {
                        Logger.Debug(Target.Recording, "recorder or file == null, abort");
                        return;
                    }

                    RecordingStopped?.Invoke(this, EventArgs.Empty);

                    var now = DateTime.Now;
                    var elapsed = now - _start;

                    //Logger.Debug(LogTarget.Recording, "stopping reader");

                    //if (reader != null)
                    //{
                    //    reader.FrameArrived -= OnAudioFrameArrived;
                    //    reader.Dispose();

                    //    QuantumProcessed?.Invoke(this, null);
                    //}

                    Logger.Debug(Target.Recording, "stopping recorder, elapsed " + elapsed);

                    try
                    {
                        if (mode == ChatRecordMode.Video && _button != null)
                        {
                            try { await _button.StopVideoPreviewAsync(recorder.m_mediaCapture,
                                !cancel && elapsed.TotalMilliseconds >= 700 && !deferVideoSend); }
                            catch (Exception previewError) { StartupDiagnostics.Trace("record.preview stop failed hresult=0x" + previewError.HResult.ToString("X8")); }
                        }
                        StartupDiagnostics.Trace("record.finalize begin");
                        await recorder.StopAsync();
                        StartupDiagnostics.Trace("record.finalize complete");
                        if (mode == ChatRecordMode.Video)
                        {
                            StartupDiagnostics.Trace("record.compose begin");
                            file = await recorder.ComposeVideoSegmentsAsync();
                            StartupDiagnostics.Trace("record.compose complete");
                        }
                    }
                    catch (Exception ex)
                    {
                        StartupDiagnostics.Trace("record.stop failed type=" + ex.GetType().Name + " hresult=0x" + ex.HResult.ToString("X8"));
                        recorder.Dispose();
                        RecordingFailed?.Invoke(this, EventArgs.Empty);
                        if (!cancel)
                            await MessagePopup.ShowAsync(ex.Message, Strings.Resources.AppName, Strings.Resources.OK);
                        return;
                    }

                    Logger.Debug(Target.Recording, "recorder stopped");

                    if (cancel || elapsed.TotalMilliseconds < 700)
                    {
                        StartupDiagnostics.Trace("record.send skipped reason=" + (cancel ? "cancelled" : "too-short") + " durationMs=" + ((long)elapsed.TotalMilliseconds));
                        try
                        {
                            await recorder.DeleteVideoSegmentsAsync();
                            await file.DeleteAsync();
                        }
                        catch { }

                        Logger.Debug(Target.Recording, "recording canceled or too short, abort");

                        if (elapsed.TotalMilliseconds < 700)
                        {
                            RecordingTooShort?.Invoke(this, EventArgs.Empty);
                        }
                    }
                    else
                    {
                        Logger.Debug(Target.Recording, "sending recorded file");
                        StartupDiagnostics.Trace("record.send begin mode=" + mode + " durationSec=" + ((int)elapsed.TotalSeconds));
                        if (mode == ChatRecordMode.Video && deferVideoSend)
                        {
                            _pendingFile = file;
                            _pendingChat = chat;
                            _pendingMode = mode;
                            _pendingMirroring = recorder._mirroringPreview;
                            _pendingDuration = (int)elapsed.TotalSeconds;
                            StartupDiagnostics.Trace("record.review ready mode=Video durationSec=" + _pendingDuration);
                            reviewArgs = new RecordingReviewEventArgs(file, elapsed);
                        }
                        else
                        {
                            sendAfterStop = async () => { await SendAsync(viewModel, mode, chat, file, recorder._mirroringPreview, (int)elapsed.TotalSeconds); };
                        }
                    }

                        _recorder = null;
                        _file = null;

                        //_reader = null;
                    });
                    if (sendAfterStop != null) await sendAfterStop();
                }
                catch (Exception ex)
                {
                    StartupDiagnostics.Trace("record.stop queue failed type=" + ex.GetType().Name + " hresult=0x" + ex.HResult.ToString("X8"));
                }
                finally
                {
                    completed?.Invoke(reviewArgs);
                }
            }

            public async void SendPending(DialogViewModel viewModel, Action<bool> completed)
            {
                var sent = false;
                Func<Task<bool>> send = null;
                try
                {
                    await RunCaptureOperationAsync(() =>
                    {
                        var file = _pendingFile;
                        if (file == null || _pendingSendInProgress) return Task.CompletedTask;
                        _pendingSendInProgress = true;
                        var chat = _pendingChat;
                        var mode = _pendingMode;
                        var mirroring = _pendingMirroring;
                        var duration = _pendingDuration;
                        _pendingFile = null;
                        _pendingChat = null;
                        send = () => SendAsync(viewModel, mode, chat, file, mirroring, duration);
                        return Task.CompletedTask;
                    });
                    if (send != null) sent = await send();
                }
                catch (Exception ex)
                {
                    StartupDiagnostics.Trace("record.review send failed type=" + ex.GetType().Name);
                }
                finally
                {
                    if (send != null) _pendingSendInProgress = false;
                    completed?.Invoke(sent);
                }
            }
            public async void CancelPending(Action completed)
            {
                try
                {
                    await RunCaptureOperationAsync(async () =>
                    {
                        var file = _pendingFile;
                        _pendingFile = null;
                        _pendingChat = null;
                        if (file != null)
                        {
                            try { await file.DeleteAsync(); } catch { }
                            StartupDiagnostics.Trace("record.review cancelled");
                        }
                    });
                }
                catch { }
                finally { completed?.Invoke(); }
            }

            private async Task<bool> SendAsync(DialogViewModel viewModel, ChatRecordMode mode, Chat chat, StorageFile file, bool mirroring, int duration)
            {
                if (viewModel == null || chat == null || file == null)
                {
                    StartupDiagnostics.Trace("record.send failed stage=missing-context");
                    return false;
                }

                var stage = "prepare";
                try
                {
                    BaseObject result = null;
                    if (mode == ChatRecordMode.Video)
                    {
                        stage = "video-properties";
                        var props = await file.Properties.GetVideoPropertiesAsync();
                        // WinRT applies the video's orientation before the
                        // transform. Crop in the displayed frame coordinates.
                        var width = props.GetWidth();
                        var height = props.GetHeight();
                        var x = 0d;
                        var y = 0d;

                        if (width > height)
                        {
                            x = (width - height) / 2d;
                            width = height;
                        }
                        else if (height > width)
                        {
                            y = (height - width) / 2d;
                            height = width;
                        }

                        var transform = new VideoTransformEffectDefinition();
                        transform.CropRectangle = new Rect(x, y, width, height);
                        transform.OutputSize = new Size(240, 240);
                        transform.Mirror = mirroring ? MediaMirroringOptions.Horizontal : MediaMirroringOptions.None;

                        var profile = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.Vga);
                        profile.Video.Width = 240;
                        profile.Video.Height = 240;
                        profile.Video.Bitrate = 300000;

                        stage = "video-send";
                        await viewModel.Dispatcher.DispatchAsync(async () =>
                        {
                            result = await viewModel.SendVideoNoteAsync(chat, file, profile, transform);
                        });
                    }
                    else
                    {
                        stage = "voice-send";
                        await viewModel.Dispatcher.DispatchAsync(async () =>
                        {
                            result = await viewModel.SendVoiceNoteAsync(chat, file, duration, null);
                        });
                    }

                    if (result is Error error)
                    {
                        StartupDiagnostics.Trace("record.send rejected code=" + error.Code + " stage=" + stage);
                        await viewModel.Dispatcher.DispatchAsync(async () =>
                        {
                            await MessagePopup.ShowAsync(error.Message, Strings.Resources.AppName, Strings.Resources.OK);
                        });
                        return false;
                    }

                    StartupDiagnostics.Trace("record.send accepted type=" + (result?.GetType().Name ?? "null"));
                    return true;
                }
                catch (Exception ex)
                {
                    StartupDiagnostics.Trace("record.send failed stage=" + stage + " type=" + ex.GetType().Name + " hresult=0x" + ex.HResult.ToString("X8"));
                    try
                    {
                        await viewModel.Dispatcher.DispatchAsync(async () =>
                        {
                            await MessagePopup.ShowAsync(ex.Message, Strings.Resources.AppName, Strings.Resources.OK);
                        });
                    }
                    catch { }
                    return false;
                }
            }

            internal sealed class OpusRecorder
            {
                #region fields

                private bool m_isVideo;

                private StorageFile m_file;
                private IMediaExtension m_opusSink;
                private LowLagMediaRecording m_lowLag;
                private readonly System.Collections.Generic.List<StorageFile> _videoSegments = new System.Collections.Generic.List<StorageFile>();
                private int _segmentIndex;
                public MediaCapture m_mediaCapture;
                public MediaCaptureInitializationSettings settings;

                // Information about the camera device
                public bool _mirroringPreview;
                public bool _externalCamera;
                public int Rotation;

                #endregion

                #region properties

                public StorageFile File
                {
                    get { return m_file; }
                }

                #endregion

                #region constructors

                public OpusRecorder(StorageFile file, bool video)
                {
                    m_file = file;
                    m_isVideo = video;
                    InitializeSettings();
                }

                #endregion

                #region methods

                private void InitializeSettings()
                {
                    settings = new MediaCaptureInitializationSettings();
                    settings.MediaCategory = ApiInfo.IsFullExperience ? MediaCategory.Speech : MediaCategory.Communications;
                    // Raw disables the driver's gain control and produces very
                    // quiet voice recordings on some Lumia microphones.
                    settings.AudioProcessing = AudioProcessing.Default;
                    settings.MemoryPreference = MediaCaptureMemoryPreference.Auto;
                    // Starting preview and recording requires control of the camera.
                    // SharedReadOnly can initialize successfully but rejects
                    // StartPreviewAsync on the Lumia capture driver.
                    settings.SharingMode = MediaCaptureSharingMode.ExclusiveControl;
                    settings.StreamingCaptureMode = m_isVideo ? StreamingCaptureMode.AudioAndVideo : StreamingCaptureMode.Audio;
                }

                public async Task<DeviceInformation> FindCameraDeviceByPanelAsync(Windows.Devices.Enumeration.Panel desiredPanel)
                {
                    // Get available devices for capturing pictures
                    var allVideoDevices = await DeviceInformation.FindAllAsync(DeviceClass.VideoCapture);

                    // Get the desired camera by panel
                    DeviceInformation desiredDevice = allVideoDevices.FirstOrDefault(x => x.EnclosureLocation != null && x.EnclosureLocation.Panel == desiredPanel);

                    // If there is no device mounted on the desired panel, return the first device found
                    return desiredDevice ?? allVideoDevices.FirstOrDefault();
                }

                public async Task InitializeCaptureAsync()
                {
                    try
                    {
                        await m_mediaCapture.InitializeAsync(settings);
                        StartupDiagnostics.Trace("record.capture initialize primary=ok video=" + m_isVideo);
                    }
                    catch (Exception error) when (m_isVideo &&
                        error.HResult != unchecked((int)0x80070005))
                    {
                        // Some phone camera drivers reject the speech category
                        // for combined audio/video. Retry once with the media
                        // category using a fresh capture instance.
                        StartupDiagnostics.Trace("record.capture initialize retry hresult=0x" + error.HResult.ToString("X8"));
                        m_mediaCapture.Dispose();
                        m_mediaCapture = new MediaCapture();
                        settings.MediaCategory = MediaCategory.Media;
                        try
                        {
                            await m_mediaCapture.InitializeAsync(settings);
                            StartupDiagnostics.Trace("record.capture initialize media=ok");
                        }
                        catch (Exception retryError)
                        {
                            StartupDiagnostics.Trace("record.capture initialize media failed hresult=0x" + retryError.HResult.ToString("X8"));
                            throw;
                        }
                    }
                }

                public async Task StartAsync()
                {
                    if (m_isVideo)
                    {
                        await StartVideoSegmentAsync();
                    }
                    else
                    {
                        var wavEncodingProfile = MediaEncodingProfile.CreateWav(AudioEncodingQuality.High);
                        wavEncodingProfile.Audio.BitsPerSample = 16;
                        wavEncodingProfile.Audio.SampleRate = 48000;
                        wavEncodingProfile.Audio.ChannelCount = 1;

                        m_opusSink = await OpusCodec.CreateMediaSinkAsync(m_file);

                        await m_mediaCapture.StartRecordToCustomSinkAsync(wavEncodingProfile, m_opusSink);
                    }
                }

                public async Task<bool> SwitchCameraCoreAsync(ChatRecordButton button, bool useFront)
                {
                    if (!m_isVideo || m_mediaCapture == null || m_lowLag == null) return false;
                    var targetPanel = useFront ? Windows.Devices.Enumeration.Panel.Front : Windows.Devices.Enumeration.Panel.Back;
                    var device = await FindCameraDeviceByPanelAsync(targetPanel);
                    if (device == null || string.Equals(device.Id, settings.VideoDeviceId, StringComparison.Ordinal))
                    {
                        StartupDiagnostics.Trace("record.camera segment-switch unavailable target=" + targetPanel);
                        return false;
                    }

                    var oldDeviceId = settings.VideoDeviceId;
                    var oldMirroring = _mirroringPreview;
                    var oldExternal = _externalCamera;
                    try
                    {
                        // Preserve the previous file even if finalizing the camera
                        // fails. Recovery must only delete a newly created file.
                        var previousFile = m_file;
                        m_file = null;
                        try { await button.StopVideoPreviewAsync(m_mediaCapture); }
                        finally
                        {
                            try { await FinishCurrentVideoSegmentAsync(); }
                            finally
                            {
                                if (previousFile != null) _videoSegments.Add(previousFile);
                            }
                        }
                        await DisposeCaptureAsync();
                        settings.VideoDeviceId = device.Id;
                        _mirroringPreview = device.EnclosureLocation?.Panel == Windows.Devices.Enumeration.Panel.Front;
                        _externalCamera = device.EnclosureLocation == null || device.EnclosureLocation.Panel == Windows.Devices.Enumeration.Panel.Unknown;
                        await InitializeVideoSegmentAsync(button, device.Id);
                        StartupDiagnostics.Trace("record.camera segment-switch ok index=" + _segmentIndex + " front=" + useFront);
                        return true;
                    }
                    catch
                    {
                        // m_file is cleared as soon as the finalized segment is moved to
                        // _videoSegments. Only delete a file created for the failed new
                        // camera; never delete the last valid segment on camera-init failure.
                        try { if (m_file != null) await m_file.DeleteAsync(); } catch { }
                        m_file = null;
                        try
                        {
                            await DisposeCaptureAsync();
                            settings.VideoDeviceId = oldDeviceId;
                            _mirroringPreview = oldMirroring;
                            _externalCamera = oldExternal;
                            await InitializeVideoSegmentAsync(button, oldDeviceId);
                        }
                        catch (Exception restoreError)
                        {
                            StartupDiagnostics.Trace("record.camera segment-restore failed hresult=0x" + restoreError.HResult.ToString("X8"));
                            throw;
                        }
                        return false;
                    }
                }

                private async Task InitializeVideoSegmentAsync(ChatRecordButton button, string deviceId)
                {
                    m_mediaCapture = new MediaCapture();
                    settings.VideoDeviceId = deviceId;
                    await InitializeCaptureAsync();
                    await button.StartVideoPreviewAsync(m_mediaCapture);
                    if (_segmentIndex == 0) _segmentIndex = 1;
                    else _segmentIndex++;
                    m_file = await ApplicationData.Current.TemporaryFolder.CreateFileAsync(
                        "video_segment_" + Guid.NewGuid().ToString("N") + ".mp4", CreationCollisionOption.GenerateUniqueName);
                    await StartVideoSegmentAsync();
                }

                private async Task StartVideoSegmentAsync()
                {
                    var profile = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.Auto);
                    profile.Video.Properties.Add(new Guid("C380465D-2271-428C-9B83-ECEA3B4A85C1"), PropertyValue.CreateInt32(Rotation));
                    // Keep the Lumia camera pipeline native. Square cropping is
                    // performed on the finalized file during export.
                    m_lowLag = await m_mediaCapture.PrepareLowLagRecordToStorageFileAsync(profile, m_file);
                    await m_lowLag.StartAsync();
                }
                private async Task FinishCurrentVideoSegmentAsync()
                {
                    var lowLag = m_lowLag;
                    m_lowLag = null;
                    if (lowLag == null) return;
                    try { await lowLag.StopAsync(); }
                    finally { await lowLag.FinishAsync(); }
                }

                private async Task DisposeCaptureAsync()
                {
                    try { m_mediaCapture?.Dispose(); } catch { }
                    m_mediaCapture = null;
                }

                public async Task<StorageFile> ComposeVideoSegmentsAsync()
                {
                    if (!m_isVideo || _videoSegments.Count == 0) return m_file;
                    var stage = "segment-list";
                    try
                    {
                    var composition = new MediaComposition();
                    var normalizedFiles = new System.Collections.Generic.List<StorageFile>();
                    var segments = new System.Collections.Generic.List<StorageFile>(_videoSegments);
                    if (m_file != null) segments.Add(m_file);
                    if (segments.Count == 0) return null;
                    // Normalize camera files separately. Mixing rotated decoder
                    // streams and size-changing effects in MediaComposition can
                    // stall the older phone media pipeline.
                    foreach (var segment in segments)
                    {
                        stage = "segment-properties";
                        var props = await segment.Properties.GetVideoPropertiesAsync();
                        var width = props.GetWidth();
                        var height = props.GetHeight();
                        var side = Math.Min(width, height) & ~1u;
                        if (side == 0) throw new InvalidOperationException("Invalid video segment dimensions.");
                        var normalized = await ApplicationData.Current.TemporaryFolder.CreateFileAsync(
                            "video_normalized_" + Guid.NewGuid().ToString("N") + ".mp4", CreationCollisionOption.GenerateUniqueName);
                        var transform = new VideoTransformEffectDefinition
                        {
                            CropRectangle = new Rect((width - side) / 2d, (height - side) / 2d, side, side),
                            OutputSize = new Size(240, 240)
                        };
                        var transcoder = new Windows.Media.Transcoding.MediaTranscoder();
                        // Use the platform default pipeline on Windows Mobile.
                        stage = "segment-effect";
                        transcoder.AddVideoEffect(transform.ActivatableClassId, true, transform.Properties);
                        var segmentProfile = await MediaEncodingProfile.CreateFromFileAsync(segment);
                        segmentProfile.Video.Width = 240;
                        segmentProfile.Video.Height = 240;
                        segmentProfile.Video.Bitrate = 300000;
                        StartupDiagnostics.Trace("record.compose normalize begin");
                        stage = "segment-prepare";
                        var prepareOperation = transcoder.PrepareFileTranscodeAsync(segment, normalized, segmentProfile);
                        var prepareTask = prepareOperation.AsTask();
                        if (await Task.WhenAny(prepareTask, Task.Delay(30000)) != prepareTask)
                        {
                            prepareOperation.Cancel();
                            throw new TimeoutException("Video segment preparation timed out.");
                        }
                        var prepare = await prepareTask;
                        if (!prepare.CanTranscode) throw new InvalidOperationException("Video segment conversion failed: " + prepare.FailureReason);
                        stage = "segment-transcode";
                        var operation = prepare.TranscodeAsync();
                        var task = operation.AsTask();
                        if (await Task.WhenAny(task, Task.Delay(60000)) != task)
                        {
                            operation.Cancel();
                            throw new TimeoutException("Video segment conversion timed out.");
                        }
                        await task;
                        StartupDiagnostics.Trace("record.compose normalize complete");
                        normalizedFiles.Add(normalized);
                        stage = "segment-open-normalized";
                        composition.Clips.Add(await MediaClip.CreateFromFileAsync(normalized));
                    }
                    if (normalizedFiles.Count == 1)
                    {
                        _videoSegments.Clear();
                        return normalizedFiles[0];
                    }
                    var output = await ApplicationData.Current.TemporaryFolder.CreateFileAsync(
                        "video_note_" + Guid.NewGuid().ToString("N") + ".mp4", CreationCollisionOption.GenerateUniqueName);
                    try
                    {
                        var profile = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.Vga);
                        profile.Video.Width = 240;
                        profile.Video.Height = 240;
                        profile.Video.Bitrate = 900000;
                        stage = "segments-render";
                        var renderOperation = composition.RenderToFileAsync(output, MediaTrimmingPreference.Precise, profile);
                        var renderTask = renderOperation.AsTask();
                        if (await Task.WhenAny(renderTask, Task.Delay(60000)) != renderTask)
                        {
                            renderOperation.Cancel();
                            throw new TimeoutException("Video composition timed out.");
                        }
                        var failure = await renderTask;
                        if (failure != Windows.Media.Transcoding.TranscodeFailureReason.None)
                            throw new InvalidOperationException("Video composition failed: " + failure);
                    }
                    catch
                    {
                        try { await output.DeleteAsync(); } catch { }
                        throw;
                    }
                    foreach (var normalized in normalizedFiles)
                        try { await normalized.DeleteAsync(); } catch { }
                    foreach (var segment in segments)
                        try { await segment.DeleteAsync(); } catch { }
                    _videoSegments.Clear();
                    return output;
                    }
                    catch (Exception error)
                    {
                        throw new InvalidOperationException("Video recording failed at " + stage + " (0x" + error.HResult.ToString("X8") + "): " + error.Message, error);
                    }
                }

                public async Task DeleteVideoSegmentsAsync()
                {
                    foreach (var segment in _videoSegments)
                        try { await segment.DeleteAsync(); } catch { }
                    _videoSegments.Clear();
                    if (m_isVideo && m_file != null)
                        try { await m_file.DeleteAsync(); } catch { }
                }

                public async Task StopAsync()
                {
                    try
                    {
                        if (m_lowLag != null)
                        {
                            await m_lowLag.StopAsync();
                            await m_lowLag.FinishAsync();
                            m_lowLag = null;
                        }
                        else if (m_mediaCapture != null && !m_isVideo)
                        {
                            await m_mediaCapture.StopRecordAsync();
                        }
                    }
                    finally
                    {
                        try { m_mediaCapture?.Dispose(); } catch { }
                        m_mediaCapture = null;

                        if (m_opusSink is IDisposable disposable)
                        {
                            try { disposable.Dispose(); } catch { }
                            m_opusSink = null;
                        }
                    }
                }

                public void Dispose()
                {
                    try
                    {
                        m_lowLag = null;

                        m_mediaCapture.Dispose();
                        m_mediaCapture = null;

                        if (m_opusSink is IDisposable disposable)
                        {
                            disposable.Dispose();
                            m_opusSink = null;
                        }
                    }
                    catch { }
                }

                #endregion

            }
        }
    }
}
