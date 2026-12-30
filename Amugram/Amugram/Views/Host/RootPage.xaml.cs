using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Telegram.Td.Api;
using Amugram.Collections;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Navigation;
using Amugram.Navigation.Services;
using Amugram.Services;
using Amugram.ViewModels;
using Amugram.Views.SignIn;
using Windows.ApplicationModel.Core;
using Windows.Foundation;
using Windows.Foundation.Metadata;
using Windows.UI.Composition;
using Windows.UI.Core;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;
using Point = Windows.Foundation.Point;

namespace Amugram.Views.Host
{
    public sealed partial class RootPage : Page, IHandle<UpdateUser>
    {
        private ILifetimeService _lifetime;
        private NavigationService _navigationService;
        private MainViewModel _accountIdentityViewModel;

        private RootDestination _navigationViewSelected;
        private MvxObservableCollection<object> _navigationViewItems;

        private DispatcherTimer _authorizationWatchdog;
        private EventHandler<object> _authorizationWatchdogTick;
        private int _authorizationWatchdogTicks;
        private bool _startupNavigationTraceStarted;
        private bool _startupContentTraceCompleted;
        private System.Diagnostics.Stopwatch _startupContentTraceTimer;
        private FrameworkElement _startupLayoutTracePage;
        private SizeChangedEventHandler _startupLayoutTraceSizeChanged;
        private RoutedEventHandler _startupLayoutTraceUnloaded;
        private SizeChangedEventHandler _startupReadyLayoutSizeChanged;
        public bool IsStartupLayoutReady { get; private set; }

        public RootPage(NavigationService service)
        {
            StartupDiagnostics.Stage("Root.constructor");
            if (SettingsService.Current.Appearance.RequestedTheme != ElementTheme.Default)
            {
                RequestedTheme = SettingsService.Current.Appearance.GetCalculatedElementTheme();
            }

            StartupDiagnostics.Stage("Root.xaml.begin");
            InitializeComponent();
            StartupDiagnostics.Stage("Root.xaml.done");

            _lifetime = TLContainer.Current.Lifetime;

            _navigationViewSelected = RootDestination.Chats;
            _navigationViewItems = new MvxObservableCollection<object>
            {
                //RootDestination.Separator,

                RootDestination.NewChat,
                RootDestination.NewSecretChat,
                RootDestination.NewChannel,

                RootDestination.Separator,

                RootDestination.Chats,
                RootDestination.Contacts,
                RootDestination.Calls,
                RootDestination.Settings,

                //RootDestination.Separator,

                //RootDestination.Wallet,

                RootDestination.Separator,

                RootDestination.SavedMessages,
                RootDestination.News
            };

            NavigationViewList.ItemsSource = _navigationViewItems;

            service.Frame.Navigating += OnNavigating;
            service.Frame.Navigated += OnNavigated;
            _navigationService = service;
            (_navigationService as TLRootNavigationService)?.AttachRootPage(this);
            _startupReadyLayoutSizeChanged = (sender, args) =>
            {
                if (args.NewSize.Width <= 0 || args.NewSize.Height <= 0) return;
                IsStartupLayoutReady = true;
                SizeChanged -= _startupReadyLayoutSizeChanged;
                _startupReadyLayoutSizeChanged = null;
                (_navigationService as TLRootNavigationService)?.ReplayDeferredStartupReadyNavigation();
            };
            SizeChanged += _startupReadyLayoutSizeChanged;
            StartupDiagnostics.Stage("Root.titlebar.begin");
            InitializeTitleBar();
            StartupDiagnostics.Stage("Root.titlebar.done");
            StartupDiagnostics.Stage("Root.navigation.begin");
            InitializeNavigation(service.Frame);
            StartupDiagnostics.Stage("Root.navigation.done");
            StartupDiagnostics.Stage("Root.localization.begin");
            InitializeLocalization();
            StartupDiagnostics.Stage("Root.localization.done");

            Navigation.Content = _navigationService.Frame;

            // TDLib can reach its first authorization state before the session/root
            // navigation wiring is fully attached. Poll the state briefly on cold start
            // and reconcile the visible page with it instead of relying only on one update.
            StartAuthorizationWatchdog();

            var shadow = DropShadowEx.Attach(ThemeShadow, 20, 0.25f);
            ThemeShadow.SizeChanged += (s, args) =>
            {
                shadow.Size = args.NewSize.ToVector2();
            };
        }


        private void StartAuthorizationWatchdog()
        {
            StopAuthorizationWatchdog();

            var navigationService = _navigationService as TLRootNavigationService;
            var session = _lifetime?.ActiveItem;
            if (navigationService == null || session == null)
            {
                return;
            }

            _authorizationWatchdogTicks = 0;
            _authorizationWatchdog = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(500)
            };

            _authorizationWatchdogTick = (sender, args) =>
            {
                if (!ReferenceEquals(navigationService, _navigationService) || !ReferenceEquals(session, _lifetime.ActiveItem))
                {
                    StopAuthorizationWatchdog();
                    return;
                }

                _authorizationWatchdogTicks++;

                var state = session.ProtoService?.GetAuthorizationState();
                var page = navigationService.Frame.Content;
                var stateName = state?.GetType().Name ?? "null";
                var stateShortName = stateName.StartsWith("AuthorizationState") ? stateName.Substring("AuthorizationState".Length) : stateName;
                var pageName = page?.GetType().Name ?? "null";
                var startupError = Windows.Storage.ApplicationData.Current.LocalSettings.Values[$"TDLibStartupError_{session.Id}"] as string;

                StartupDiagnostics.Stage("Root.authorizationWatchdog.tick:session=" + session.Id
                    + ":state=" + stateShortName + ":page=" + pageName + ":tick=" + _authorizationWatchdogTicks);

                // Runtime state and full exception stacks remain in PortStartup
                // and PortLastUnhandled, never in the account header.

                var needsNavigation = false;
                switch (state)
                {
                    case AuthorizationStateReady ready:
                        needsNavigation = !(page is MainPage);
                        break;
                    case AuthorizationStateWaitTdlibParameters waitTdlibParameters:
                    case AuthorizationStateWaitPhoneNumber waitPhoneNumber:
                    case AuthorizationStateWaitOtherDeviceConfirmation waitOtherDeviceConfirmation:
                    case AuthorizationStateWaitPremiumPurchase waitPremiumPurchase:
                    case AuthorizationStateWaitEmailAddress waitEmailAddress:
                    case AuthorizationStateWaitEmailCode waitEmailCode:
                        needsNavigation = !(page is SignInPage);
                        break;
                    case AuthorizationStateWaitCode waitCode:
                        needsNavigation = !(page is SignInSentCodePage);
                        break;
                    case AuthorizationStateWaitRegistration waitRegistration:
                        needsNavigation = !(page is SignUpPage);
                        break;
                    case AuthorizationStateWaitPassword waitPassword:
                        needsNavigation = !(page is SignInPasswordPage) && !(page is SignInRecoveryPage);
                        break;
                }

                if (state != null && needsNavigation)
                {
                    navigationService.Handle(state);
                }
                else if (state != null && IsAuthorizationResolved(state) && IsStartupContentReady(page as FrameworkElement))
                {
                    HideStartupOverlay();
                }

                // Public test packages are Debug builds too. Stop startup polling
                // once navigation and layout are ready; file diagnostics remain available.
                if (_authorizationWatchdogTicks >= 40 || (state != null && !needsNavigation &&
                    IsAuthorizationResolved(state) && IsStartupContentReady(page as FrameworkElement)))
                {
                    StopAuthorizationWatchdog();
                }
            };

            _authorizationWatchdog.Tick += _authorizationWatchdogTick;
            _authorizationWatchdog.Start();
        }

        private void StopAuthorizationWatchdog()
        {
            if (_authorizationWatchdog == null) return;

            _authorizationWatchdog.Stop();
            if (_authorizationWatchdogTick != null)
            {
                _authorizationWatchdog.Tick -= _authorizationWatchdogTick;
            }
            _authorizationWatchdogTick = null;
            _authorizationWatchdog = null;
        }

        private bool IsStartupContentReady(FrameworkElement page)
        {
            return page != null && !(page is BlankPage)
                && ReferenceEquals(_navigationService.Frame.Content, page)
                && page.ActualWidth > 0 && page.ActualHeight > 0;
        }

        private void HideStartupOverlay()
        {
            if (StartupOverlay == null || StartupOverlay.Visibility == Visibility.Collapsed) return;
            var authorizationState = _lifetime?.ActiveItem?.ProtoService?.GetAuthorizationState();
            if (!IsAuthorizationResolved(authorizationState)) return;

            if (_startupContentTraceTimer != null && !_startupContentTraceCompleted)
            {
                StartupDiagnostics.Stage("Root.startupContent.ready.begin page=" + _navigationService?.Frame?.Content?.GetType().Name);
            }

            if (_navigationService?.Frame?.Content is MainPage mainPage)
            {
                mainPage.OnAuthorizationReady();
                InitializeNavigation(_navigationService.Frame);
            }

            StartupDiagnostics.Stage("Root.firstContent.ready");
            if (_startupContentTraceTimer != null && !_startupContentTraceCompleted)
            {
                _startupContentTraceCompleted = true;
                StartupDiagnostics.Stage("Root.startupContent.ready.elapsedMs=" + _startupContentTraceTimer.ElapsedMilliseconds);
                _startupContentTraceTimer = null;
                StopStartupLayoutTrace();
            }
            StartupOverlay.Visibility = Visibility.Collapsed;
            (Application.Current as App)?.NotifyStartupContentReady();
        }

        private static bool IsAuthorizationResolved(AuthorizationState state)
        {
            return state is AuthorizationStateReady
                || state is AuthorizationStateWaitTdlibParameters
                || state is AuthorizationStateWaitPhoneNumber
                || state is AuthorizationStateWaitOtherDeviceConfirmation
                || state is AuthorizationStateWaitPremiumPurchase
                || state is AuthorizationStateWaitEmailAddress
                || state is AuthorizationStateWaitEmailCode
                || state is AuthorizationStateWaitCode
                || state is AuthorizationStateWaitRegistration
                || state is AuthorizationStateWaitPassword;
        }

        private void WaitForStartupContent(FrameworkElement page)
        {
            if (page == null || StartupOverlay == null
                || StartupOverlay.Visibility == Visibility.Collapsed) return;

            if (_startupContentTraceTimer != null && !_startupContentTraceCompleted)
            {
                StartupDiagnostics.Stage("Root.startupContent.wait page=" + page.GetType().Name
                    + ":size=" + page.ActualWidth + "x" + page.ActualHeight);
            }
            if (IsStartupContentReady(page))
            {
                HideStartupOverlay();
                return;
            }

            RoutedEventHandler loaded = null;
            loaded = (sender, args) =>
            {
                page.Loaded -= loaded;
                if (_startupContentTraceTimer != null && !_startupContentTraceCompleted)
                {
                    StartupDiagnostics.Stage("Root.startupContent.loaded elapsedMs=" + _startupContentTraceTimer.ElapsedMilliseconds
                        + ":page=" + page.GetType().Name + ":size=" + page.ActualWidth + "x" + page.ActualHeight);
                }
                if (IsStartupContentReady(page)) HideStartupOverlay();
            };
            page.Loaded += loaded;
        }

        private void BeginStartupLayoutTrace(FrameworkElement page, Frame frame)
        {
            if (page == null || _startupContentTraceTimer == null || _startupContentTraceCompleted) return;

            StopStartupLayoutTrace();
            _startupLayoutTracePage = page;
            var window = Window.Current;
            var windowContent = window?.Content;
            var windowContentElement = windowContent as FrameworkElement;
            var windowBounds = window?.Bounds ?? Rect.Empty;
            StartupDiagnostics.Stage("Root.startupNavigation.dimensions root=" + ActualWidth + "x" + ActualHeight
                + ":navigation=" + Navigation.ActualWidth + "x" + Navigation.ActualHeight
                + ":frame=" + (frame?.ActualWidth ?? 0) + "x" + (frame?.ActualHeight ?? 0)
                + ":page=" + page.ActualWidth + "x" + page.ActualHeight
                + ":windowContentType=" + (windowContent?.GetType().Name ?? "null")
                + ":windowContent=" + (windowContentElement?.ActualWidth ?? 0) + "x" + (windowContentElement?.ActualHeight ?? 0)
                + ":windowBounds=" + windowBounds.Width + "x" + windowBounds.Height);

            _startupLayoutTraceSizeChanged = (sender, args) =>
            {
                if (args.NewSize.Width <= 0 || args.NewSize.Height <= 0) return;

                StartupDiagnostics.Stage("Root.startupLayout.firstNonZeroSizeChanged elapsedMs="
                    + _startupContentTraceTimer?.ElapsedMilliseconds
                    + ":size=" + args.NewSize.Width + "x" + args.NewSize.Height
                    + ":previous=" + args.PreviousSize.Width + "x" + args.PreviousSize.Height);
                StopStartupLayoutTrace();
            };
            _startupLayoutTraceUnloaded = (sender, args) =>
            {
                if (_startupContentTraceTimer != null && !_startupContentTraceCompleted)
                {
                    StartupDiagnostics.Stage("Root.startupLayout.unloaded elapsedMs=" + _startupContentTraceTimer.ElapsedMilliseconds);
                }
                StopStartupLayoutTrace();
            };

            page.SizeChanged += _startupLayoutTraceSizeChanged;
            page.Unloaded += _startupLayoutTraceUnloaded;
        }

        private void StopStartupLayoutTrace()
        {
            if (_startupLayoutTracePage != null)
            {
                if (_startupLayoutTraceSizeChanged != null)
                    _startupLayoutTracePage.SizeChanged -= _startupLayoutTraceSizeChanged;
                if (_startupLayoutTraceUnloaded != null)
                    _startupLayoutTracePage.Unloaded -= _startupLayoutTraceUnloaded;
            }
            _startupLayoutTracePage = null;
            _startupLayoutTraceSizeChanged = null;
            _startupLayoutTraceUnloaded = null;
        }

        public void UpdateComponent()
        {
            _contentLoaded = false;
            Resources.Clear();
            InitializeComponent();

            if (StartupOverlay != null)
            {
                StartupOverlay.Visibility = Visibility.Collapsed;
            }

            _navigationViewSelected = RootDestination.Chats;
            NavigationViewList.ItemsSource = _navigationViewItems;

            InitializeTitleBar();
            InitializeNavigation(_navigationService.Frame);
            InitializeLocalization();

            Switch(_lifetime.ActiveItem);
        }

        private void InitializeTitleBar()
        {
            if (ApiInfo.IsFullExperience &&
                UIViewSettings.GetForCurrentView().UserInteractionMode == UserInteractionMode.Mouse) return;
            var sender = CoreApplication.GetCurrentView().TitleBar;
            Navigation.Padding = new Thickness(0, sender.IsVisible ? sender.Height : 0, 0, 0);
        }

        public void SetTopPadding(Thickness thickness)
        {
            Navigation.SetTopPadding(thickness);
        }

        public void Create()
        {
            Switch(_lifetime.Create());
        }

        public IList<ISessionService> AccountSessions => _lifetime.Items;

        public void Switch(ISessionService session)
        {
            StartupDiagnostics.Stage("Root.switch.begin:session=" + session?.Id
                + ":state=" + session?.ProtoService?.GetAuthorizationState()?.GetType().Name);
            _lifetime.ActiveItem = session;

            var targetNavigationService = WindowContext.GetForCurrentView().NavigationServices.GetByFrameId($"{session.Id}");
            if (_navigationService != null && !ReferenceEquals(_navigationService, targetNavigationService))
            {
                // Keep each account's navigation and detail frames alive while it
                // is inactive. Destroying the old service here discarded its back
                // stack and forced every return to rebuild the page tree.
                DetachNavigationService(_navigationService);
            }

            Navigation.IsPaneOpen = false;
            Navigation.SetTopPadding(new Thickness());

            var service = WindowContext.GetForCurrentView().NavigationServices.GetByFrameId($"{session.Id}") as NavigationService;
            var reusingExistingRootContent = service?.Frame?.Content is IRootContentPage;
            StartupDiagnostics.Stage("Root.switch.service.lookup:session=" + session.Id + ":found=" + (service != null));
            if (service == null)
            {
                service = BootStrapper.Current.NavigationServiceFactory(BootStrapper.BackButton.Attach, BootStrapper.ExistingContent.Exclude, new Frame(), session.Id, $"{session.Id}", true) as NavigationService;
                StartupDiagnostics.Stage("Root.switch.service.created:session=" + session.Id + ":type=" + service?.GetType().Name);
                service.Frame.Navigating += OnNavigating;
                service.Frame.Navigated += OnNavigated;
                (service as TLRootNavigationService)?.AttachRootPage(this);

                var authorizationState = session.ProtoService.GetAuthorizationState();
                StartupDiagnostics.Stage("Root.switch.initialState:session=" + session.Id + ":state=" + authorizationState?.GetType().Name);
                EnsureSessionFrameContent(service, authorizationState, session.Id);

                //WindowContext.GetForCurrentView().Handle(session, new UpdateConnectionState(session.ProtoService.GetConnectionState()));
                session.Aggregator.Publish(new UpdateConnectionState(session.ProtoService.GetConnectionState()));
            }
            else
            {
                // A navigation service can outlive its RootPage while its Frame is
                // left on the synthetic BlankPage. Reuse that frame and restore the
                // page from the session's current authorization state; never replace
                // the session/service or clear its back stack here.
                service.Frame.Navigating -= OnNavigating;
                service.Frame.Navigating += OnNavigating;
                service.Frame.Navigated -= OnNavigated;
                service.Frame.Navigated += OnNavigated;
                (service as TLRootNavigationService)?.AttachRootPage(this);
                var authorizationState = session.ProtoService.GetAuthorizationState();
                StartupDiagnostics.Stage("Root.switch.reusedState:session=" + session.Id
                    + ":content=" + service.Frame.Content?.GetType().Name
                    + ":state=" + authorizationState?.GetType().Name);
                EnsureSessionFrameContent(service, authorizationState, session.Id);
            }

            _navigationService = service;
            Navigation.Content = service.Frame;
            StartupDiagnostics.Stage("Root.switch.frame.assigned:session=" + session.Id + ":content=" + service.Frame.Content?.GetType().Name);
            // Reusing an already-created session frame does not raise Frame.Navigated.
            // The previous account's root identity subscription was detached when its
            // frame stopped being active, so explicitly rebind the reused root page and refresh
            // the self identity from this session's ProtoService.
            if (reusingExistingRootContent)
            {
                StartupDiagnostics.Stage("Root.switch.rebindReusedRoot:session=" + session.Id
                    + ":content=" + service.Frame.Content?.GetType().Name);
                InitializeNavigation(service.Frame);
                if (service.Frame.Content is MainPage switchedMainPage)
                {
                    switchedMainPage.OnAuthorizationReady();
                }
            }
            StartAuthorizationWatchdog();

        }

        private static bool IsUnresolvedSessionFrame(Frame frame)
        {
            return frame == null || frame.Content == null || frame.Content is BlankPage;
        }

        private void EnsureSessionFrameContent(NavigationService service, AuthorizationState state, int sessionId)
        {
            var frame = service?.Frame;
            if (!IsUnresolvedSessionFrame(frame))
            {
                return;
            }

            Type destination = null;
            var isPhoneEntry = false;
            if (state is AuthorizationStateReady)
            {
                var rootNavigationService = service as TLRootNavigationService;
                if (rootNavigationService != null
                    && rootNavigationService.TryDeferStartupReadyNavigation(false))
                {
                    StartupDiagnostics.Stage("Root.switch.frame.deferredReady:session=" + sessionId);
                    return;
                }
                destination = typeof(MainPage);
            }
            else if (state is AuthorizationStateWaitTdlibParameters
                || state is AuthorizationStateWaitPhoneNumber
                || state is AuthorizationStateWaitOtherDeviceConfirmation
                || state is AuthorizationStateWaitPremiumPurchase
                || state is AuthorizationStateWaitEmailAddress
                || state is AuthorizationStateWaitEmailCode)
            {
                destination = typeof(SignInPage);
                isPhoneEntry = true;
            }
            else if (state is AuthorizationStateWaitCode)
            {
                destination = typeof(SignInSentCodePage);
            }
            else if (state is AuthorizationStateWaitRegistration)
            {
                destination = typeof(SignUpPage);
            }
            else if (state is AuthorizationStateWaitPassword)
            {
                destination = typeof(SignInPasswordPage);
            }
            else if (state == null)
            {
                // A freshly created session can be selected before TDLib has
                // delivered its first authorization state. Show the sign-in
                // surface immediately instead of leaving Settings > Add account
                // on the synthetic BlankPage. SignInViewModel still disables
                // submission until WaitPhoneNumber is received.
                destination = typeof(SignInPage);
                isPhoneEntry = true;
                StartupDiagnostics.Stage("Root.switch.frame.pendingInitialState:session=" + sessionId);
            }

            if (destination == null)
            {
                StartupDiagnostics.Stage("Root.switch.frame.awaitState:session=" + sessionId);
                return;
            }

            StartupDiagnostics.Stage("Root.switch.frame.repair:session=" + sessionId
                + ":page=" + destination.Name);
            service.Navigate(destination);
            if (isPhoneEntry && frame.BackStack.Count == 0)
            {
                frame.BackStack.Add(new PageStackEntry(typeof(BlankPage), null, null));
            }
        }

        private void Destroy(NavigationService master)
        {
            if (master.Frame.Content is IRootContentPage content)
            {
                content.Root = null;
                content.Dispose();
            }

            var detail = WindowContext.GetForCurrentView().NavigationServices.GetByFrameId($"Main{master.FrameFacade.FrameId}");
            if (detail != null)
            {
                detail.Navigate(typeof(BlankPage));
                detail.ClearCache();
            }

            master.Frame.Navigating -= OnNavigating;
            master.Frame.Navigated -= OnNavigated;
            master.Frame.Navigate(typeof(BlankPage));

            WindowContext.GetForCurrentView().NavigationServices.Remove(master);
            WindowContext.GetForCurrentView().NavigationServices.Remove(detail);
        }

        private void DetachNavigationService(NavigationService master)
        {
            if (master == null) return;
            (master as TLRootNavigationService)?.CancelDeferredStartupReadyNavigation();
            if (master.Frame.Content is IRootContentPage content)
            {
                content.Root = null;
            }
            master.Frame.Navigating -= OnNavigating;
            master.Frame.Navigated -= OnNavigated;
            if (ReferenceEquals(_navigationService, master))
            {
                _navigationService = null;
                BindAccountIdentity(null);
            }
        }

        private void OnNavigating(object sender, NavigatingCancelEventArgs e)
        {
            if (_navigationService?.Frame?.Content is IRootContentPage content)
            {
                content.Root = null;
            }
        }

        private void OnNavigated(object sender, NavigationEventArgs e)
        {
            if (!_startupNavigationTraceStarted && !(e.Content is BlankPage))
            {
                _startupNavigationTraceStarted = true;
                _startupContentTraceTimer = System.Diagnostics.Stopwatch.StartNew();
                StartupDiagnostics.Stage("Root.startupNavigation.begin page=" + e.Content?.GetType().Name
                    + ":mode=" + e.NavigationMode);
                BeginStartupLayoutTrace(e.Content as FrameworkElement, sender as Frame);
            }
            WaitForStartupContent(e.Content as FrameworkElement);

            // Account creation starts an independent authorization frame. Back from
            // its initial page lands on the synthetic BlankPage; return to the
            // previously signed-in account instead of leaving the user on an empty
            // frame (or closing the app). Keep the unfinished session intact so the
            // user can resume it later.
            if (e.NavigationMode == NavigationMode.Back && e.Content is BlankPage)
            {
                var activeSession = _lifetime?.ActiveItem;
                var previousSession = _lifetime?.PreviousItem;
                if (previousSession == null || previousSession.UserId <= 0)
                {
                    var previousSessionId = SettingsService.Current.PreviousSession;
                    previousSession = _lifetime?.Items?.FirstOrDefault(x => x.Id == previousSessionId && x.UserId > 0);
                }

                if (activeSession != null && activeSession.UserId == 0 && previousSession != null
                    && previousSession.UserId > 0 && !ReferenceEquals(activeSession, previousSession))
                {
                    var expectedSession = activeSession;
                    var expectedFrame = sender as Frame;
                    var returnSession = previousSession;
                    StartupDiagnostics.Stage("Root.accountEntry.cancel.restore.queued:session=" + returnSession.Id);
                    Window.Current.Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
                    {
                        if (ReferenceEquals(_lifetime?.ActiveItem, expectedSession)
                            && ReferenceEquals(expectedFrame?.Content, e.Content))
                        {
                            StartupDiagnostics.Stage("Root.accountEntry.cancel.restore:session=" + returnSession.Id);
                            Switch(returnSession);
                        }
                    });
                }
            }

            if (e.Content is IRootContentPage content)
            {
                content.Root = this;
                Navigation.PaneToggleButtonVisibility = content.EvalutatePaneToggleButtonVisibility();
                InitializeNavigation(sender as Frame);
            }
            else
            {
                BindAccountIdentity(null);
                // Authorization pages must not remain hidden under the account/chat pane.
                Navigation.IsPaneOpen = false;
                Navigation.PaneToggleButtonVisibility = Visibility.Collapsed;
            }

            if (_startupContentTraceTimer != null && !_startupContentTraceCompleted)
            {
                StartupDiagnostics.Stage("Root.startupNavigation.setup.elapsedMs=" + _startupContentTraceTimer.ElapsedMilliseconds
                    + ":page=" + e.Content?.GetType().Name);
            }
        }

        private void InitializeLocalization()
        {
            //NavigationChats.Text = Strings.Additional.Chats;
            //NavigationAbout.Content = Strings.Additional.About;
            //NavigationNews.Text = Strings.Additional.News;
        }

        private void InitializeNavigation(Frame frame)
        {
            var main = frame?.Content as MainPage;
            BindAccountIdentity(main?.ViewModel);
            if (main != null)
            {
                InitializeUser(main.ViewModel);
            }

            InitializeSessions(SettingsService.Current.IsAccountsSelectorExpanded, _lifetime.Items);
        }

        private void BindAccountIdentity(MainViewModel viewModel)
        {
            if (ReferenceEquals(_accountIdentityViewModel, viewModel)) return;
            _accountIdentityViewModel?.Aggregator.Unsubscribe(this);
            _accountIdentityViewModel = viewModel;
            _accountIdentityViewModel?.Aggregator.Subscribe(this);
        }

        public void Handle(UpdateUser update)
        {
            var viewModel = _accountIdentityViewModel;
            var user = update?.User;
            if (viewModel == null || user == null || user.Id != viewModel.CacheService.Options.MyId) return;

            this.BeginOnUIThread(() =>
            {
                if (!ReferenceEquals(_accountIdentityViewModel, viewModel)
                    || !ReferenceEquals(_lifetime?.ActiveItem?.ProtoService, viewModel.ProtoService)
                    || !ReferenceEquals((_navigationService?.Frame?.Content as MainPage)?.ViewModel, viewModel))
                {
                    return;
                }

                UpdateAccountIdentity(viewModel, user);
            });
        }

        private async void InitializeUser(MainViewModel viewModel)
        {
            if (!(viewModel?.ProtoService?.GetAuthorizationState() is AuthorizationStateReady))
            {
                return;
            }

            var session = _lifetime?.ActiveItem;
            if (session == null || !ReferenceEquals(session.ProtoService, viewModel.ProtoService))
            {
                return;
            }

            var user = viewModel.CacheService.GetUser(viewModel.CacheService.Options.MyId);
            if (user == null)
            {
                user = await viewModel.ProtoService.SendAsync(new GetMe()) as User;
            }

            var activePage = _navigationService?.Frame?.Content as MainPage;
            if (user == null || !ReferenceEquals(_lifetime?.ActiveItem, session)
                || !ReferenceEquals(activePage?.ViewModel, viewModel))
            {
                return;
            }

            UpdateAccountIdentity(viewModel, user);
        }

        private void UpdateAccountIdentity(MainViewModel viewModel, User user)
        {
            AccountPhoto.Source = PlaceholderHelper.GetUser(viewModel.ProtoService, user, 48);
            NameLabel.Text = user.GetFullName();
            var username = user.GetActiveUsername();
            UserNameLabel.Text = string.IsNullOrEmpty(username) ? string.Empty : "@" + username;
            UserNameLabel.Visibility = string.IsNullOrEmpty(username) ? Visibility.Collapsed : Visibility.Visible;
            if (viewModel.Chats.Settings.UseTestDC)
            {
                PhoneLabel.Text = "+42 --- --- ----";
            }
            else
            {
                PhoneLabel.Text = PhoneNumber.Format(user.PhoneNumber);
            }
            PhoneLabel.Visibility = string.IsNullOrWhiteSpace(PhoneLabel.Text) ? Visibility.Collapsed : Visibility.Visible;
            Expanded.IsChecked = SettingsService.Current.IsAccountsSelectorExpanded;
            Automation.SetToolTip(Accounts, SettingsService.Current.IsAccountsSelectorExpanded ? Strings.Resources.AccDescrHideAccounts : Strings.Resources.AccDescrShowAccounts);
        }

        private void InitializeSessions(bool show, IList<ISessionService> items)
        {
            for (int i = 0; i < _navigationViewItems.Count; i++)
            {
                if (_navigationViewItems[i] is ISessionService)
                {
                    _navigationViewItems.RemoveAt(i);
                    i--;
                }
                else if (_navigationViewItems[i] is RootDestination viewItem && viewItem == RootDestination.AddAccount)
                {
                    _navigationViewItems.RemoveAt(i);

                    if (i < _navigationViewItems.Count && _navigationViewItems[i] is RootDestination destination && destination == RootDestination.Separator)
                    {
                        _navigationViewItems.RemoveAt(i);
                        break;
                    }
                }
            }

            if (show && items != null)
            {
                _navigationViewItems.Insert(0, RootDestination.Separator);
                _navigationViewItems.Insert(0, RootDestination.AddAccount);

                for (int k = items.Count - 1; k >= 0; k--)
                {
                    _navigationViewItems.Insert(0, items[k]);
                }
            }
        }

        #region Recycling

        private void OnChoosingItemContainer(ListViewBase sender, ChoosingItemContainerEventArgs args)
        {
            if (args.Item is ISessionService && (args.ItemContainer == null || args.ItemContainer is Controls.NavigationViewItem || args.ItemContainer is Controls.NavigationViewItemSeparator))
            {
                args.ItemContainer = new ListViewItem();
                args.ItemContainer.Style = NavigationViewList.ItemContainerStyle;
                args.ItemContainer.ContentTemplate = Resources["SessionItemTemplate"] as DataTemplate;
                args.ItemContainer.ContextRequested += OnContextRequested;
            }
            else if (args.Item is RootDestination destination)
            {
                if (destination == RootDestination.Separator && !(args.ItemContainer is Controls.NavigationViewItemSeparator))
                {
                    args.ItemContainer = new Controls.NavigationViewItemSeparator();
                }
                else if (destination != RootDestination.Separator && !(args.ItemContainer is Controls.NavigationViewItem))
                {
                    args.ItemContainer = new Controls.NavigationViewItem();
                    args.ItemContainer.Style = (Style)Resources["RootNavigationItemStyle"];
                    args.ItemContainer.ContextRequested += OnContextRequested;
                }
                if (destination != RootDestination.Separator)
                    args.ItemContainer.Tag = destination;
            }

            args.IsContainerPrepared = true;
        }

        private void OnContextRequested(UIElement sender, Windows.UI.Xaml.Input.ContextRequestedEventArgs args)
        {
            var container = sender as Controls.NavigationViewItem;
            if (container is ISessionService session && !session.IsActive)
            {

            }
            else if (container.Content is RootDestination destination && destination == RootDestination.AddAccount)
            {
                var alt = Window.Current.CoreWindow.GetKeyState(Windows.System.VirtualKey.Menu).HasFlag(CoreVirtualKeyStates.Down);
                var ctrl = Window.Current.CoreWindow.GetKeyState(Windows.System.VirtualKey.Control).HasFlag(CoreVirtualKeyStates.Down);
                var shift = Window.Current.CoreWindow.GetKeyState(Windows.System.VirtualKey.Shift).HasFlag(CoreVirtualKeyStates.Down);

                if (alt && !ctrl && shift)
                {
                    var flyout = new MenuFlyout();

                    flyout.CreateFlyoutItem(new RelayCommand(() => Switch(_lifetime.Create(test: false))), "Production Server", new FontIcon { Glyph = "\uE774" });
                    flyout.CreateFlyoutItem(new RelayCommand(() => Switch(_lifetime.Create(test: true))), "Test Server", new FontIcon { Glyph = "\uE825" });

                    args.ShowAt(flyout, container);
                }
            }
        }

        private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            if (args.InRecycleQueue)
            {
                return;
            }

            if (args.Item is ISessionService session)
            {
                var content = args.ItemContainer.ContentTemplateRoot as Grid;
                if (content == null)
                {
                    return;
                }

                var user = session.ProtoService.GetUser(session.UserId);
                if (user == null)
                {
                    return;
                }

                if (args.Phase == 0)
                {
                    var title = content.Children[2] as TextBlock;
                    title.Text = user.GetFullName();

                    Automation.SetToolTip(content, user.GetFullName());
                }
                else if (args.Phase == 2)
                {
                    var photo = content.Children[0] as ProfilePicture;
                    photo.Source = PlaceholderHelper.GetUser(session.ProtoService, user, 28);
                }

                if (args.Phase < 2)
                {
                    args.RegisterUpdateCallback(OnContainerContentChanging);
                }
            }
            else if (args.Item is RootDestination destination)
            {
                var content = args.ItemContainer as Controls.NavigationViewItem;
                if (content != null)
                {
                    content.IsChecked = destination == _navigationViewSelected;

                    if (destination == RootDestination.SavedMessages)
                    {
                        content.FontFamily = new FontFamily("ms-appx:///Assets/Fonts/Telegram.ttf#Telegram");
                    }
                    else
                    {
                        content.FontFamily = new FontFamily("Segoe MDL2 Assets");
                    }
                }

                switch (destination)
                {
                    case RootDestination.AddAccount:
                        content.Text = Strings.Resources.AddAccount;
                        content.Glyph = "\uE109";
                        break;

                    case RootDestination.NewChat:
                        content.Text = Strings.Resources.NewGroup;
                        content.Glyph = "\uE902";
                        break;
                    case RootDestination.NewSecretChat:
                        content.Text = Strings.Resources.NewSecretChat;
                        content.Glyph = "\uE1F6";
                        break;
                    case RootDestination.NewChannel:
                        content.Text = Strings.Resources.NewChannel;
                        content.Glyph = "\uE789";
                        break;

                    case RootDestination.Chats:
                        content.Text = Strings.Resources.FilterChats;
                        content.Glyph = "\uE8BD";
                        break;
                    case RootDestination.Contacts:
                        content.Text = Strings.Resources.Contacts;
                        content.Glyph = "\uE716";
                        break;
                    case RootDestination.Calls:
                        content.Text = Strings.Resources.Calls;
                        content.Glyph = "\uE717";
                        break;
                    case RootDestination.Settings:
                        content.Text = Strings.Resources.Settings;
                        content.Glyph = "\uE115";
                        break;

                    case RootDestination.SavedMessages:
                        content.Text = Strings.Resources.SavedMessages;
                        content.Glyph = "\uE907";
                        break;

                    case RootDestination.News:
                        content.Text = Strings.Additional.News;
                        content.Glyph = "\uE789";
                        break;
                }
            }
        }

        #endregion

        private void Expand_Click(object sender, RoutedEventArgs e)
        {
            SettingsService.Current.IsAccountsSelectorExpanded = !SettingsService.Current.IsAccountsSelectorExpanded;

            InitializeSessions(SettingsService.Current.IsAccountsSelectorExpanded, _lifetime.Items);
            Expanded.IsChecked = SettingsService.Current.IsAccountsSelectorExpanded;

            Automation.SetToolTip(Accounts, SettingsService.Current.IsAccountsSelectorExpanded ? Strings.Resources.AccDescrHideAccounts : Strings.Resources.AccDescrShowAccounts);
        }

        private void OnDestinationButtonClick(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement element && element.Tag is RootDestination destination)
                NavigateFromDrawer(destination);
        }

        private void NavigateFromDrawer(RootDestination destination)
        {
            if (destination == RootDestination.Separator) return;
            Navigation.IsPaneOpen = false;
            if (destination == RootDestination.AddAccount)
                Switch(_lifetime.Create());
            else if (_navigationService?.Frame?.Content is IRootContentPage content)
                content.NavigationView_ItemClick(destination);
            var scroll = NavigationViewList.GetScrollViewer();
            scroll?.ChangeView(null, 0, null, true);
        }

        private void OnItemClick(object sender, ItemClickEventArgs e)
        {
            // Destination containers handle taps directly, including when a
            // custom container causes ClickedItem to differ from the data item.
            if (e.ClickedItem is ISessionService session && !session.IsActive)
            {
                Switch(session);
                Navigation.IsPaneOpen = false;
            }
        }

        #region Exposed

        public void SetPaneToggleButtonVisibility(Visibility value)
        {
            Navigation.PaneToggleButtonVisibility = value;
        }

        public void SetDrawerEnabled(bool enabled)
        {
            Navigation.SetDrawerEnabled(enabled);
        }

        public void SetSelectedIndex(RootDestination value)
        {
            _navigationViewSelected = value;

            void SetChecked(RootDestination destination, RootDestination target)
            {
                var selector = NavigationViewList.ContainerFromItem(_navigationViewItems.FirstOrDefault(x => x is RootDestination y && y == destination)) as Controls.NavigationViewItem;
                if (selector != null)
                {
                    selector.IsChecked = destination == target;
                }
            }

            SetChecked(RootDestination.Chats, value);
            SetChecked(RootDestination.Contacts, value);
            SetChecked(RootDestination.Calls, value);
            SetChecked(RootDestination.Settings, value);
        }

        #endregion

        public void ShowEditor(ThemeCustomInfo theme)
        {
            var resize = ThemePage == null;

            FindName("ThemePage");
            ThemePage.Load(theme);

            if (resize)
            {
                MainColumn.Width = new GridLength(ActualWidth, GridUnitType.Pixel);

                var view = ApplicationView.GetForCurrentView();
                var size = view.VisibleBounds;

                view.TryResizeView(new Size(size.Width + 320, size.Height));
                ApplicationView.PreferredLaunchViewSize = new Size(size.Width, size.Height);

                MainColumn.Width = new GridLength(1, GridUnitType.Star);
            }
        }

        public void HideEditor()
        {
            UnloadObject(ThemePage);

            var view = ApplicationView.GetForCurrentView();
            view.TryResizeView(ApplicationView.PreferredLaunchViewSize);
        }
    }

    public interface IRootContentPage
    {
        RootPage Root { get; set; }

        void NavigationView_ItemClick(RootDestination destination);

        //Visibility PaneToggleButtonVisibility { get; }

        Visibility EvalutatePaneToggleButtonVisibility();

        void Dispose();
    }

    public enum RootDestination
    {
        AddAccount,

        NewChat,
        NewSecretChat,
        NewChannel,

        Chats,
        Contacts,
        Calls,
        Settings,

        InviteFriends,

        SavedMessages,
        News,

        Separator
    }
}
