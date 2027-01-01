using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Navigation;
using Amugram.Navigation.Services;
using Amugram.Services;
using Amugram.Services.Updates;
using Amugram.Views;
using Amugram.Views.Host;
using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;
using Windows.ApplicationModel.AppService;
using Windows.ApplicationModel.Background;
using Windows.ApplicationModel.DataTransfer;
using Windows.ApplicationModel.DataTransfer.ShareTarget;
using Windows.Foundation;
using Windows.Media;
using Windows.Networking.PushNotifications;
using Windows.Storage;
using Windows.System.Profile;
using Windows.UI.Core;
using Windows.UI.Notifications;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Resources;

namespace Amugram
{
    sealed partial class App : BootStrapper
    {
#if VENETIUM_MINIAPP && (DEBUG || AMUGRAM_DIAGNOSTICS)
        private static readonly object MiniLifecycleGate = new object();

        // Keep only fixed event names and numeric error codes. Write synchronously
        // because the OS can terminate the process immediately after suspension.
        private static void MarkMiniLifecycle(string stage, int error = 0)
        {
            try
            {
                lock (MiniLifecycleGate)
                {
                    var path = System.IO.Path.Combine(ApplicationData.Current.LocalFolder.Path, "MiniAppAppLifecycle.txt");
                    using (var stream = new System.IO.FileStream(path, System.IO.FileMode.OpenOrCreate,
                        System.IO.FileAccess.Write, System.IO.FileShare.Read))
                    {
                        if (stream.Length >= 8192) stream.SetLength(0);
                        stream.Seek(0, System.IO.SeekOrigin.End);
                        var line = System.Text.Encoding.UTF8.GetBytes(DateTime.UtcNow.ToString("O") + " "
                            + stage + " hresult=" + error.ToString("X8") + "\n");
                        stream.Write(line, 0, line.Length);
                        stream.Flush(true);
                    }
                }
            }
            catch { } // Diagnostics must not affect application lifecycle.
        }
#endif
        internal static void ExitWithMiniDiagnostic(string reason)
        {
#if VENETIUM_MINIAPP && (DEBUG || AMUGRAM_DIAGNOSTICS)
            MarkMiniLifecycle(reason);
#endif
            Windows.UI.Xaml.Application.Current.Exit();
        }

        public static ShareOperation ShareOperation { get; set; }
        public static Window ShareWindow { get; set; }

        public static ConcurrentDictionary<long, DataPackageView> DataPackages { get; } = new ConcurrentDictionary<long, DataPackageView>();

        public static AppServiceConnection Connection { get; private set; }
        public static BackgroundTaskDeferral Deferral { get; private set; }

        private MediaExtensionManager _mediaExtensionManager;
        private Task _mediaInitialization;
        private int _appCenterInitializationScheduled;
        private int _appCenterInitialized;

        private readonly object _servicesGate = new object();
        private bool _servicesConfigured;
        private Task _servicesInitialization;
        public ViewModelLocator Locator { get; private set; }

        /// <summary>
        /// Initializes a new instance of the <see cref="App"/> class.
        /// Initializes the singleton application object.  This is the first line of authored code
        /// executed, and as such is the logical equivalent of main() or WinMain().
        /// </summary>
        public App()
        {
#if VENETIUM_MINIAPP && (DEBUG || AMUGRAM_DIAGNOSTICS)
            MarkMiniLifecycle("App.Constructor");
            Windows.ApplicationModel.Core.CoreApplication.Suspending += (sender, args) =>
                MarkMiniLifecycle("CoreApplication.Suspending");
            Windows.ApplicationModel.Core.CoreApplication.EnteredBackground += (sender, args) =>
                MarkMiniLifecycle("CoreApplication.EnteredBackground");
#endif
            UnhandledException += (s, args) =>
            {
#if VENETIUM_MINIAPP && (DEBUG || AMUGRAM_DIAGNOSTICS)
                MarkMiniLifecycle("Application.UnhandledException", args.Exception?.HResult ?? 0);
#endif
                StartupDiagnostics.Failure(args.Exception, "Application.UnhandledException");
#if DEBUG
                // During the TDLib port keep the Debug build alive long enough to
                // surface the exact runtime exception on the root diagnostics panel.
                try
                {
                    var ex = args.Exception;
                    var stage = Amugram.Common.StartupDiagnostics.ChatStage ?? "?";
                    var top = ex?.StackTrace?
                        .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                        .FirstOrDefault()?
                        .Trim();
                    if (!string.IsNullOrEmpty(top) && top.Length > 72)
                    {
                        top = top.Substring(0, 72);
                    }

                    // Exception.TargetSite isn't available in the Windows 10 Mobile UWP profile.
                    // The first stack frame is enough for the on-screen diagnostics and keeps
                    // this code compatible with the phone's .NET/UWP surface.
                    var where = !string.IsNullOrEmpty(top) ? top : ex?.GetType().FullName;

                    ApplicationData.Current.LocalSettings.Values["PortLastUnhandled"] =
                        ex == null ? $"?@{stage}" : $"{ex.GetType().Name}@{stage}:{where}";
                    if (ex != null)
                    {
                        // Retain the complete managed failure even when startup cannot
                        // reach the diagnostics panel or TDLib's logger.
                        try
                        {
                            System.IO.File.AppendAllText(System.IO.Path.Combine(
                                ApplicationData.Current.LocalFolder.Path, "PortLastUnhandled.txt"), ex.ToString()
                                    + "\nBuild revision: " + Windows.ApplicationModel.Package.Current.Id.Version.Revision
                                    + "\nLayout diagnostics:\n" + (Controls.MasterDetailPanel.LastLayoutFailure ?? "No captured layout failure."));
                        }
                        catch { }
                        Client.Execute(new AddLogMessage(1, "Unhandled exception:\n" + ex.ToString()));
                    }
                }
                catch { }
                args.Handled = true;
#else
                if (args.Exception is NotSupportedException)
                {
                    args.Handled = true;
                }
                else
                {
                    Client.Execute(new AddLogMessage(1, "Unhandled exception:\n" + args.Exception.ToString()));
                }
#endif

#if !DEBUG
                if (System.Threading.Volatile.Read(ref _appCenterInitialized) != 0)
                {
                    Microsoft.AppCenter.Crashes.Crashes.TrackError(args.Exception);
                }
#endif

                //try
                //{
                //    await new MessagePopup(args.Exception?.ToString() ?? string.Empty, "Unhandled exception").ShowQueuedAsync();
                //}
                //catch { }
            };

            StartupDiagnostics.Begin();
            StartupDiagnostics.Stage("App.constructor");
#if DEBUG || AMUGRAM_DIAGNOSTICS
            TaskScheduler.UnobservedTaskException += (sender, e) =>
            {
#if VENETIUM_MINIAPP && (DEBUG || AMUGRAM_DIAGNOSTICS)
                MarkMiniLifecycle("TaskScheduler.UnobservedTaskException", e.Exception?.HResult ?? 0);
#endif
                StartupDiagnostics.Failure(e.Exception, "TaskScheduler.UnobservedTaskException");
            };
#endif
            try
            {
                if (SettingsService.Current.Appearance.RequestedTheme != ElementTheme.Default)
                {
                    RequestedTheme = SettingsService.Current.Appearance.GetCalculatedApplicationTheme();
                }

                StartupDiagnostics.Stage("App.resources.initialize");
                InitializeComponent();

                // Constants also creates the WinRT FontFamily instances used by
                // XAML controls. Release happened to initialize this type through
                // AppCenter on the UI thread; Debug does not include AppCenter and
                // could first touch Constants on TDLib's worker thread instead.
                // Force the type initializer here, while App is being constructed
                // on the dispatcher, so both configurations have the same ordering.
                GC.KeepAlive(Constants.SymbolThemeFontFamily);

                StartupDiagnostics.Stage("App.resources.ready");
            }
            catch (Exception ex)
            {
                StartupDiagnostics.Failure(ex, "App.constructor");
                throw;
            }

            // MediaFoundation registration can take seconds on a cold W10M launch.
            // The WinRT manager is agile / ThreadingModel.Both; keep its instance alive.
            _mediaInitialization = Task.Run(() => RegisterMediaExtensions());
            StartupDiagnostics.Stage("App.constructor.ready");

            StartupDiagnostics.Stage("App.inactivity.subscribe.begin");
            InactivityHelper.Detected += Inactivity_Detected;
            StartupDiagnostics.Stage("App.inactivity.subscribe.done");


#if !DEBUG
            TaskScheduler.UnobservedTaskException += OnUnobservedException;
            UnhandledException += OnUnhandledException;
#endif
            StartupDiagnostics.Stage("App.constructor.exit");
        }

        private void EnsureServicesConfigured()
        {
            lock (_servicesGate)
            {
                if (_servicesConfigured) return;
                try
                {
                    StartupDiagnostics.Stage("Locator.create");
                    Locator = new ViewModelLocator();
                    StartupDiagnostics.Stage("Locator.configure");
                    Locator.Configure();
                    _servicesConfigured = true;
                    StartupDiagnostics.Stage("Locator.ready");
                }
                catch (Exception ex)
                {
                    StartupDiagnostics.Failure(ex, "App.EnsureServicesConfigured");
                    throw;
                }
            }
        }

        private void ScheduleAppCenterInitialization()
        {
#if !DEBUG
            if (System.Threading.Interlocked.Exchange(ref _appCenterInitializationScheduled, 1) != 0) return;

            Task.Run(() =>
            {
                StartupDiagnostics.Stage("AppCenter.initialize.begin");
                try
                {
                    Microsoft.AppCenter.AppCenter.Start(Constants.AppCenterId,
                        typeof(Microsoft.AppCenter.Analytics.Analytics),
                        typeof(Microsoft.AppCenter.Crashes.Crashes));

                    string deviceFamilyVersion = AnalyticsInfo.VersionInfo.DeviceFamilyVersion;
                    ulong version = ulong.Parse(deviceFamilyVersion);
                    ulong major = (version & 0xFFFF000000000000L) >> 48;
                    ulong minor = (version & 0x0000FFFF00000000L) >> 32;
                    ulong build = (version & 0x00000000FFFF0000L) >> 16;
                    Microsoft.AppCenter.Analytics.Analytics.TrackEvent($"{major}.{minor}.{build}");
                    Microsoft.AppCenter.Analytics.Analytics.TrackEvent(AnalyticsInfo.VersionInfo.DeviceFamily);
                    System.Threading.Volatile.Write(ref _appCenterInitialized, 1);
                }
                catch (Exception ex)
                {
                    StartupDiagnostics.Failure(ex, "AppCenter.initialize");
                }
                finally
                {
                    StartupDiagnostics.Stage("AppCenter.initialize.done");
                }
            });
#endif
        }

        private void RegisterMediaExtensions()
        {
            try
            {
                if (!ApiInfo.IsFullExperience)
                {
                    StartupDiagnostics.Stage("Media.register.begin");
                    _mediaExtensionManager = new MediaExtensionManager();
                    StartupDiagnostics.Stage("Media.register.ogg");
                    _mediaExtensionManager.RegisterByteStreamHandler("Unigram.Native.Media.OpusByteStreamHandler", ".ogg", "audio/ogg");
                    StartupDiagnostics.Stage("Media.register.oga");
                    _mediaExtensionManager.RegisterByteStreamHandler("Unigram.Native.Media.OpusByteStreamHandler", ".oga", "audio/ogg");
                }
                StartupDiagnostics.Stage("Media.register.ready");
            }
            catch (Exception ex)
            {
                StartupDiagnostics.Failure(ex, "Media.register");
                // Preserve the existing fallback: launch even if Opus is unavailable.
            }
        }

        protected override void OnWindowCreated(WindowCreatedEventArgs args)
        {
            //var flowDirectionSetting = Windows.ApplicationModel.Resources.Core.ResourceContext.GetForCurrentView().QualifierValues["LayoutDirection"];

            //args.Window.CoreWindow.FlowDirection = flowDirectionSetting == "RTL" ? CoreWindowFlowDirection.RightToLeft : CoreWindowFlowDirection.LeftToRight;

            StartupDiagnostics.Stage("Window.initialize");
            try
            {
                // The startup splash uses its own explicit black surface. Defer
                // the 1,100+ resource palette pass until that first frame has
                // been presented, where it can overlap native client startup.
                StartupDiagnostics.Stage("Window.theme.deferred");
                CustomXamlResourceLoader.Current = new XamlResourceLoader();
                StartupDiagnostics.Stage("Window.base.begin");
                base.OnWindowCreated(args);
#if VENETIUM_MINIAPP && (DEBUG || AMUGRAM_DIAGNOSTICS)
                if (args.Window?.CoreWindow != null)
                {
                    args.Window.CoreWindow.Closed += (sender, eventArgs) =>
                        MarkMiniLifecycle("CoreWindow.Closed");
                }
#endif
                StartupDiagnostics.Stage("Window.base.done");
                // Begin file/session/TDLib setup as soon as the foreground view
                // exists. The startup splash still gets its first frame before
                // OnInitializeAsync awaits this work, while TDLib can use the
                // first-frame interval instead of starting after it.
                StartupDiagnostics.Stage("Startup.services.preinitialize.queued");
                _servicesInitialization = Task.Run(() =>
                {
                    StartupDiagnostics.Stage("Startup.services.preinitialize.begin");
                    EnsureServicesConfigured();
                    StartupDiagnostics.Stage("Startup.services.preinitialize.done");
                });
                // The first theme application needs the packaged palette XML.
                // Load it during the splash, independently of TDLib setup. Resolve
                // joins the same thread-safe Lazy if it gets here first.
                _ = Task.Run(() => ThemePalette.Warmup());
#if DEBUG || AMUGRAM_DIAGNOSTICS
                var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                var samples = 0;
                timer.Tick += (sender, e) =>
                {
                    StartupDiagnostics.UiPulse();
                    // The background startup monitor stops after 60 samples;
                    // UI pulses beyond that point cannot affect its trace.
                    if (++samples >= 60 || !StartupDiagnostics.IsMetricsWindowActive) timer.Stop();
                };
                timer.Start();
#endif
                StartupDiagnostics.Stage("Window.ready");
            }
            catch (Exception ex)
            {
                StartupDiagnostics.Failure(ex, "App.OnWindowCreated");
                throw;
            }
        }

        protected override WindowContext CreateWindowWrapper(Window window)
        {
            return new TLWindowContext(window, ApplicationView.GetApplicationViewIdForWindow(window.CoreWindow));
        }

        private void Inactivity_Detected(object sender, EventArgs e)
        {
            WindowContext.Default().Dispatcher.Dispatch(() =>
            {
                var passcode = TLContainer.Current.Resolve<IPasscodeService>();
                if (passcode != null && UIViewSettings.GetForCurrentView().UserInteractionMode == UserInteractionMode.Mouse)
                {
                    passcode.Lock();
                    ShowPasscode();
                }
            });
        }

        [ThreadStatic]
        private static bool _passcodeShown;
        public static async void ShowPasscode()
        {
            if (_passcodeShown)
            {
                return;
            }

            _passcodeShown = true;

            // This is a rare case, but it can happen.
            var content = Window.Current.Content;
            if (content != null)
            {
                content.Visibility = Visibility.Collapsed;
            }

            var dialog = new PasscodePage();
            TypedEventHandler<ContentDialog, ContentDialogClosingEventArgs> handler = null;
            handler = (s, args) =>
            {
                dialog.Closing -= handler;

                // This is a rare case, but it can happen.
                var contentInner = Window.Current.Content;
                if (contentInner != null)
                {
                    contentInner.Visibility = Visibility.Visible;
                }
            };

            dialog.Closing += handler;
            var result = await dialog.ShowQueuedAsync();

            _passcodeShown = false;
        }

        private void Window_Activated(object sender, WindowActivatedEventArgs e)
        {
            if (ApiInfo.IsUniversalApiContract5Present)
                HandleActivated(Window.Current.CoreWindow.ActivationMode == CoreWindowActivationMode.ActivatedInForeground);
            else
                HandleActivated(e.WindowActivationState != CoreWindowActivationState.Deactivated);
            SettingsService.Current.Appearance.UpdateTimer();
        }

        private bool _wasBackgroundHidden;
        private bool _startupContentReady;

        internal void NotifyStartupContentReady()
        {
            if (_startupContentReady) return;
            _startupContentReady = true;
            ScheduleAppCenterInitialization();
            _ = Toast.RegisterBackgroundTasks();
        }

        private void Window_VisibilityChanged(object sender, VisibilityChangedEventArgs e)
        {
            if (!e.Visible) _wasBackgroundHidden = true;
            else if (_wasBackgroundHidden)
            {
                _wasBackgroundHidden = false;
                foreach (var network in TLContainer.Current.ResolveAll<INetworkService>()) network.Reconnect();
                _ = Toast.RegisterBackgroundTasks();
            }
            // Visibility is not the same as foreground activation on Windows
            // Mobile (the app can remain visible while the lock screen or a
            // system call surface is in front). Let Window_Activated decide
            // when a visible window is truly active; only visibility loss is
            // authoritative here.
            if (!e.Visible) HandleActivated(false);

            if (e.Visible && TLContainer.Current.Passcode.IsLockscreenRequired)
            {
                ShowPasscode();
            }
            else
            {
                if (UIViewSettings.GetForCurrentView().UserInteractionMode == UserInteractionMode.Touch)
                {
                    TLContainer.Current.Passcode.CloseTime = DateTime.Now;
                }
                else
                {
                    TLContainer.Current.Passcode.CloseTime = DateTime.MaxValue;
                }
            }
        }

        private void HandleActivated(bool active)
        {
            var aggregator = TLContainer.Current.Resolve<IEventAggregator>();
            if (aggregator != null)
            {
                aggregator.Publish(new UpdateWindowActivated(active));
            }

            var cacheService = TLContainer.Current.Resolve<ICacheService>();
            if (cacheService != null)
            {
                cacheService.Options.Online = active;
            }
        }

        protected override async void OnBackgroundActivated(BackgroundActivatedEventArgs args)
        {
            base.OnBackgroundActivated(args);
            StartupDiagnostics.Trace("push.background.activation trigger="
                + args.TaskInstance?.TriggerDetails?.GetType().Name);

            //if (args.TaskInstance.TriggerDetails is AppServiceTriggerDetails appService && string.Equals(appService.CallerPackageFamilyName, Package.Current.Id.FamilyName))
            //{
            //    Connection = appService.AppServiceConnection;
            //    Deferral = args.TaskInstance.GetDeferral();

            //    appService.AppServiceConnection.RequestReceived += AppServiceConnection_RequestReceived;
            //    args.TaskInstance.Canceled += (s, e) =>
            //    {
            //        Deferral.Complete();
            //    };
            //}
            //else
            {
                var deferral = args.TaskInstance.GetDeferral();
                try
                {
                    // Background-only activation has no first frame; still create each service once.
                    EnsureServicesConfigured();
                }
                catch (Exception error)
                {
                    StartupDiagnostics.Failure(error, "Background service initialization");
                    deferral.Complete();
                    return;
                }
                try
                {
                if (!(args.TaskInstance.TriggerDetails is RawNotification)) await _mediaInitialization;

                if (args.TaskInstance.TriggerDetails is ToastNotificationActionTriggerDetail triggerDetail)
                {
                    var data = Toast.GetData(triggerDetail);
                    if (data == null)
                    {
                        return;
                    }

                    var session = TLContainer.Current.Lifetime.ActiveItem.Id;
                    if (data.TryGetValue("session", out string value) && int.TryParse(value, out int result))
                    {
                        session = result;
                    }

                    if (TLContainer.Current.TryResolve(session, out INotificationsService service))
                    {
                        await service.ProcessAsync(data);
                    }
                }
                else if (args.TaskInstance.TriggerDetails is RawNotification notification)
                {
                    StartupDiagnostics.Trace("push.background.raw.received chars="
                        + (notification.Content == null ? 0 : notification.Content.Length));
                    int? GetSession(long id)
                    {
                        if (ApplicationData.Current.LocalSettings.Values.TryGet($"PushReceiverId{id}", out int value))
                        {
                            return value;
                        }

                        return null;
                    }

                    var receiver = Client.Execute(new GetPushReceiverId(notification.Content)) as PushReceiverId;
                    if (receiver == null)
                    {
                        StartupDiagnostics.Trace("push.background.raw.receiver=missing");
                        return;
                    }

                    var session = GetSession(receiver.Id);
                    if (session == null)
                    {
                        StartupDiagnostics.Trace("push.background.raw.session=missing receiver=" + receiver.Id);
                        return;
                    }

                    StartupDiagnostics.Trace("push.background.raw.route receiver=" + receiver.Id + " session=" + session.Value);

                    if (TLContainer.Current.TryResolve(session.Value, out IProtoService service))
                    {
                        // The VoIP handler is normally created lazily by the UI. A
                        // raw push can arrive while the app is suspended, before a
                        // call screen or MainViewModel has resolved it. Subscribe
                        // the routed account before handing the payload to TDLib so
                        // UpdateCall is observed during this background activation.
                        TLContainer.Current.Resolve<IVoIPService>(session.Value);
                        StartupDiagnostics.Trace("push.background.raw.voipHandlerReady session=" + session.Value);
                        var response = await service.SendAsync(new ProcessPushNotification(notification.Content));
                        StartupDiagnostics.Trace("push.background.raw.process="
                            + (response is Error pushError ? pushError.Code.ToString() : response?.GetType().Name ?? "null"));
                        // TDLib may acknowledge ProcessPushNotification before its
                        // update callbacks have been dispatched. Give the callback
                        // queue a short window before draining notification work.
                        await Task.Delay(250);
                        // TDLib acknowledging the payload does not mean the async
                        // toast callbacks have finished. Keep the Windows deferral
                        // until actual delivery completes, within its time budget.
                        if (TLContainer.Current.TryResolve(session.Value, out INotificationsService notificationService)
                            && notificationService is NotificationsService concrete)
                        using (var pushBudget = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(20)))
                            await AwaitBackgroundAsync(concrete.DrainNotificationWorkAsync(), pushBudget.Token);
                        if (response is Error error && error.Code == 406)
                        {
                            // xd memes
                            await Task.Delay(5000);
                        }
                    }
                }

                }
                catch (Exception error) { StartupDiagnostics.Failure(error, "Background notification activation"); }
                finally
                {
                    deferral.Complete();
                    StartupDiagnostics.Trace("push.background.activation.complete");
                }
            }
        }

        internal static async Task<T> AwaitBackgroundAsync<T>(Task<T> task, System.Threading.CancellationToken token)
        {
            var canceled = new TaskCompletionSource<bool>();
            using (token.Register(() => canceled.TrySetCanceled()))
            {
                var done = await Task.WhenAny(task, canceled.Task);
                if (done != task) token.ThrowIfCancellationRequested();
                return await task;
            }
        }

        private void AppServiceConnection_RequestReceived(AppServiceConnection sender, AppServiceRequestReceivedEventArgs args)
        {
            if (args.Request.Message.TryGetValue("Exit", out object exit))
            {
                ExitWithMiniDiagnostic("exit_app_service");
            }
        }

        public override async Task OnInitializeAsync(IActivatedEventArgs args)
        {
            StartupDiagnostics.Stage("App.initialize");
            var window = Window.Current;
            Grid splash = null;
            var prelaunch = args is LaunchActivatedEventArgs launch && launch.PrelaunchActivated;
            if (window != null && window.Content == null && !prelaunch
                && !(args is ContactPanelActivatedEventArgs))
            {
                StartupDiagnostics.Stage("Startup.splash.create.begin");
                // Activate a lightweight view before waiting for native media registration
                // or creating the full MainPage. No chat/account information is shown here.
                splash = new Grid { Background = new Windows.UI.Xaml.Media.SolidColorBrush(Windows.UI.Colors.Black) };
                var panel = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                panel.Children.Add(new Image
                {
                    Source = new Windows.UI.Xaml.Media.Imaging.BitmapImage(new Uri("ms-appx:///Assets/Logos/SplashScreen.png")),
                    Width = Math.Min(310, window.Bounds.Width), Height = 150,
                    Stretch = Windows.UI.Xaml.Media.Stretch.Uniform
                });
                panel.Children.Add(new ProgressRing { IsActive = true, Width = 32, Height = 32, Margin = new Thickness(0, 24, 0, 0) });
                splash.Children.Add(panel);
                window.Content = splash;
                StartupDiagnostics.Stage("Startup.splash.create.done");
                var systemSplash = args.SplashScreen;
                if (systemSplash != null)
                {
                    Windows.Foundation.TypedEventHandler<SplashScreen, object> dismissed = null;
                    dismissed = (sender, e) =>
                    {
                        sender.Dismissed -= dismissed;
                        StartupDiagnostics.Trace("Startup.systemSplash.dismissed");
                    };
                    systemSplash.Dismissed += dismissed;
                }
                StartupDiagnostics.Stage("Startup.frameGate.wait.begin");
                var frameGateTimer = System.Diagnostics.Stopwatch.StartNew();
                await StartupFrameGate.ShowAsync(() =>
                {
                    window.Activate();
                    StartupDiagnostics.Stage("Startup.window.activated");
                });
                StartupDiagnostics.Stage("Startup.frameGate.elapsedMs=" + frameGateTimer.ElapsedMilliseconds);
                StartupDiagnostics.Stage("Startup.frameGate.wait.done");
                // ShowAsync resumes asynchronously after Rendering. Waiting for dispatcher idle
                // here can stall startup while the splash progress ring is animating.
                StartupDiagnostics.Stage("Startup.firstFrame.completed");
            }

            try
            {
                if (_servicesInitialization != null)
                {
                    await _servicesInitialization;
                }
                else
                {
                    EnsureServicesConfigured();
                }
                StartupDiagnostics.Stage("Startup.services.ready");
                StartupDiagnostics.Stage("Startup.theme.initialize.begin");
                await Theme.Current.InitializeForStartupAsync();
                StartupDiagnostics.Stage("Startup.theme.initialize.done");
                // Native TDLib client creation is done by a worker so the startup
                // splash stays responsive on ARM32. Do not construct the account
                // pages until the session selected for this activation has a ready
                // client. Other accounts already initialize independently in their
                // ProtoService constructors; waiting for them here only delays the
                // first page on multi-account installs.
                var lifetime = TLContainer.Current.Lifetime;
                var activeSession = lifetime.ActiveItem;
                var requestedSessionId = Toast.GetSession(args);
                if (requestedSessionId.HasValue)
                {
                    activeSession = lifetime.Items.FirstOrDefault(x => x.Id == requestedSessionId.Value) ?? activeSession;
                }

                var activeProtoService = activeSession?.ProtoService as ProtoService;
                StartupDiagnostics.Stage("Startup.tdlib.initialize.wait:session=" + (activeSession?.Id.ToString() ?? "none")
                    + ":accounts=" + lifetime.Items.Count);
                var clientInitialization = activeProtoService?.InitializationTask ?? Task.CompletedTask;
                // Media extension registration is independent of account state and
                // can take several seconds on a cold Windows 10 Mobile launch.
                // It already runs on a worker; do not make first navigation wait
                // for codecs that are only needed when the user opens media.
                await clientInitialization;
                StartupDiagnostics.Stage("Startup.tdlib.initialize.ready:session=" + (activeSession?.Id.ToString() ?? "none")
                    + ":accounts=" + lifetime.Items.Count);
                if (_mediaInitialization.IsCompleted)
                {
                    StartupDiagnostics.Stage("Startup.media.completed");
                }
                if (TLContainer.Current.Passcode.IsEnabled)
                {
                    StartupDiagnostics.Stage("Startup.passcode.lock.begin");
                    TLContainer.Current.Passcode.Lock();
                    InactivityHelper.Initialize(TLContainer.Current.Passcode.AutolockTimeout);
                    StartupDiagnostics.Stage("Startup.passcode.lock.done");
                }

                if (window != null)
                {
                    window.Activated -= Window_Activated;
                    window.Activated += Window_Activated;
                    window.VisibilityChanged -= Window_VisibilityChanged;
                    window.VisibilityChanged += Window_VisibilityChanged;
                    TLWindowContext.GetForCurrentView().UpdateTitleBar();
                }
                StartupDiagnostics.Stage("Startup.baseInitialize.wait.begin");
                await base.OnInitializeAsync(args);
                StartupDiagnostics.Stage("Startup.baseInitialize.wait.done");
                if (window != null) HandleActivated(window.Visible);
                if (splash != null && ReferenceEquals(window.Content, splash)) window.Content = null;
                StartupDiagnostics.Stage("App.initialize.ready");
                if (splash == null) ScheduleAppCenterInitialization();
#if !DEBUG
#endif
            }
            catch (Exception ex)
            {
                StartupDiagnostics.Failure(ex, "App.OnInitializeAsync");
                throw;
            }
        }

        public override async Task OnStartAsync(StartKind startKind, IActivatedEventArgs args)
        {
#if AMUGRAM_STORY_BENCHMARK
            _ = StoryBenchmark.RunAsync();
            return;
#elif AMUGRAM_STICKER_BENCHMARK
            // Let BootStrapper finish activation before measuring UI playback.
            _ = StickerBenchmark.RunAsync();
            return;
#else
            StartupDiagnostics.Stage("App.start");
#endif
            if (TLContainer.Current.Passcode.IsLockscreenRequired)
            {
                ShowPasscode();
            }

            if (startKind == StartKind.Activate)
            {
                var lifetime = TLContainer.Current.Lifetime;
                var sessionId = lifetime.ActiveItem.Id;

                var id = Toast.GetSession(args);
                if (id != null)
                {
                    lifetime.ActiveItem = lifetime.Items.FirstOrDefault(x => x.Id == id.Value) ?? lifetime.ActiveItem;
                }

                if (sessionId != TLContainer.Current.Lifetime.ActiveItem.Id)
                {
                    var root = Window.Current.Content as RootPage;
                    root.Switch(lifetime.ActiveItem);
                }
            }

            var navService = WindowContext.GetForCurrentView().NavigationServices.GetByFrameId($"{TLContainer.Current.Lifetime.ActiveItem.Id}");
            var service = TLContainer.Current.Resolve<IProtoService>();
            if (service == null)
            {
                return;
            }

            var state = service.GetAuthorizationState();
            if (state == null)
            {
                return;
            }

            TLWindowContext.GetForCurrentView().SetActivatedArgs(args, navService);
            TLWindowContext.GetForCurrentView().UpdateTitleBar();

            Window.Current.Activated -= Window_Activated;
            Window.Current.Activated += Window_Activated;
            Window.Current.VisibilityChanged -= Window_VisibilityChanged;
            Window.Current.VisibilityChanged += Window_VisibilityChanged;

            ApplicationView.GetForCurrentView().SetPreferredMinSize(new Size(320, 500));
            //SystemNavigationManager.GetForCurrentView().AppViewBackButtonVisibility = AppViewBackButtonVisibility.Visible;

            await Task.Run(() => OnStartSync());
            //return Task.CompletedTask;
        }

        public override UIElement CreateRootElement(IActivatedEventArgs e)
        {
            StartupDiagnostics.Stage("Root.create");
            var id = Toast.GetSession(e);
            if (id != null)
            {
                TLContainer.Current.Lifetime.ActiveItem = TLContainer.Current.Lifetime.Items.FirstOrDefault(x => x.Id == id.Value) ?? TLContainer.Current.Lifetime.ActiveItem;
            }

            var sessionId = TLContainer.Current.Lifetime.ActiveItem.Id;

            if (e is ContactPanelActivatedEventArgs /*|| (e is ProtocolActivatedEventArgs protocol && protocol.Uri.PathAndQuery.Contains("domain=telegrampassport", StringComparison.OrdinalIgnoreCase))*/)
            {
                var navigationFrame = new Frame { FlowDirection = ApiInfo.FlowDirection };
                var navigationService = NavigationServiceFactory(BackButton.Ignore, ExistingContent.Include, navigationFrame, sessionId, $"Main{sessionId}", false) as NavigationService;

                return navigationFrame;
            }
            else
            {
                var navigationFrame = new Frame();
                var navigationService = NavigationServiceFactory(BackButton.Ignore, ExistingContent.Include, navigationFrame, sessionId, $"{sessionId}", true) as NavigationService;

                return new RootPage(navigationService) { FlowDirection = ApiInfo.FlowDirection };
            }
        }

        public override UIElement CreateRootElement(INavigationService navigationService)
        {
            return new StandalonePage(navigationService) { FlowDirection = ApiInfo.FlowDirection };
        }

        protected override INavigationService CreateNavigationService(Frame frame, int session, string id, bool root)
        {
            if (root)
            {
                return new TLRootNavigationService(TLContainer.Current.Resolve<ISessionService>(session), frame, session, id);
            }

            return new TLNavigationService(TLContainer.Current.Resolve<IProtoService>(session), frame, session, id);
        }

        private async void OnStartSync()
        {
            //#if DEBUG
            //await VoIPConnection.Current.ConnectAsync();
            //#endif

            try
            {
                Amugram.Services.LiveTile.HidePreviews();
            }
            catch { }

            try
            {
                ToastNotificationManager.History.Clear("App");
            }
            catch { }

#if DESKTOP_BRIDGE
            if (ApiInformation.IsTypePresent("Windows.ApplicationModel.FullTrustProcessLauncher"))
            {
                try
                {
                    await FullTrustProcessLauncher.LaunchFullTrustProcessForCurrentAppAsync();
                }
                catch
                {
                    // The app has been compiled without desktop bridge
                }
            }
#endif

        }

        public override void OnResuming(object s, object e, AppExecutionState previousExecutionState)
        {
#if VENETIUM_MINIAPP
#if DEBUG || AMUGRAM_DIAGNOSTICS
            MarkMiniLifecycle("resume");
#endif
            Amugram.Venetium.MiniAppView.SetApplicationSuspended(false);
#endif
            Logs.Logger.Info(Logs.Target.Lifecycle, "OnResuming");
            _ = Toast.RegisterBackgroundTasks();

            // #1225: Will this work? No one knows.
            foreach (var network in TLContainer.Current.ResolveAll<INetworkService>())
            {
                network.Reconnect();
            }

            base.OnResuming(s, e, previousExecutionState);
        }

        public override Task OnSuspendingAsync(object s, SuspendingEventArgs e, bool prelaunchActivated)
        {
#if VENETIUM_MINIAPP
#if DEBUG || AMUGRAM_DIAGNOSTICS
            MarkMiniLifecycle("suspend");
#endif
            Amugram.Venetium.MiniAppView.SetApplicationSuspended(true);
#endif
            StartupDiagnostics.Stage("App.suspend");
            try { if (TLContainer.Current?.Passcode?.IsEnabled == true) Amugram.Services.LiveTile.HidePreviews(); } catch { }
            Logs.Logger.Info(Logs.Target.Lifecycle, "OnSuspendingAsync");

            return base.OnSuspendingAsync(s, e, prelaunchActivated);
        }

#if !DEBUG
        private void OnUnobservedException(object sender, UnobservedTaskExceptionEventArgs e)
        {
            if (System.Threading.Volatile.Read(ref _appCenterInitialized) != 0)
                Microsoft.AppCenter.Crashes.Crashes.TrackError(e.Exception);
            e.SetObserved();
        }

        private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            if (System.Threading.Volatile.Read(ref _appCenterInitialized) != 0)
                Microsoft.AppCenter.Crashes.Crashes.TrackError(e.Exception);
            e.Handled = true;
        }
#endif
    }
}
