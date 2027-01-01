using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Amugram.Common;
using Amugram.Services.ViewService;
using Amugram.Views;
using Windows.ApplicationModel.Core;
using Windows.Foundation;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media.Animation;
using Windows.UI.Xaml.Navigation;

namespace Amugram.Navigation.Services
{
    // DOCS: https://github.com/Windows-XAML/Template10/wiki/Docs-%7C-NavigationService
    public partial class NavigationService : INavigationService
    {
        private readonly IViewService viewService = new ViewService();
        public FrameFacade FrameFacade { get; }
        public bool IsInMainView { get; }
        public Frame Frame => FrameFacade.Frame;
        public object Content => Frame.Content;

        public DispatcherWrapper Dispatcher => this.GetDispatcherWrapper() as DispatcherWrapper;


        public string NavigationState
        {
            get { return Frame.GetNavigationState(); }
            set { Frame.SetNavigationState(value); }
        }

#if DEBUG || AMUGRAM_DIAGNOSTICS
        private object _diagnosticChatParameter;
        private long _diagnosticChatRequested;
#endif
        public int SessionId { get; private set; }

        public IDictionary<string, long> CacheKeyToChatId { get; } = new Dictionary<string, long>();

        #region Debug

        [Conditional("DEBUG")]
        static void DebugWrite(string text = null, Amugram.Services.Logging.Severities severity = Amugram.Services.Logging.Severities.Template10, [CallerMemberName] string caller = null) =>
            Amugram.Services.Logging.LoggingService.WriteLine(text, severity, caller: $"NavigationService.{caller}");

        #endregion

        public static INavigationService GetForFrame(Frame frame) =>
            WindowContext.ActiveWrappers.SelectMany(x => x.NavigationServices).FirstOrDefault(x => x.FrameFacade.Frame.Equals(frame));

        public NavigationService(Frame frame, int session, string id)
        {
            IsInMainView = CoreApplication.MainView == CoreApplication.GetCurrentView();
            SessionId = session;
            FrameFacade = new FrameFacade(this, frame, id);
            FrameFacade.Navigating += async (s, e) =>
            {
               if (e.Suspending)
                    return;

                var page = FrameFacade.Content as Page;
                if (page != null)
                {
                    // call navagable override (navigating)
                    var dataContext = ResolveForPage(page);
                    if (dataContext != null)
                    {
                        // allow the viewmodel to cancel navigation
                        e.Cancel = !NavigatingFrom(page, e.SourcePageType, e.Parameter, dataContext, false, e.NavigationMode);
                        if (!e.Cancel)
                        {
                            await NavigateFromAsync(page, dataContext, false).ConfigureAwait(false);
                        }
                    }

                    if (page is IDisposable disposable)
                    {
                        disposable.Dispose();
                    }
                }
            };
            FrameFacade.Navigated += async (s, e) =>
            {
                var parameter = e.Parameter;
                if (parameter is string cacheKey && e.SourcePageType == typeof(ChatPage))
                {
                    parameter = CacheKeyToChatId[cacheKey];
                }

                var currentContent = FrameFacade.Frame.Content;
                //await this.GetDispatcherWrapper().DispatchAsync(async () =>
                //{
                try
                {
                    if (currentContent == FrameFacade.Frame.Content)
                    {
#if DEBUG || AMUGRAM_DIAGNOSTICS
                        await NavigateToAsync(e.NavigationMode, parameter, FrameFacade.Frame.Content, e.Parameter).ConfigureAwait(false);
#else
                        await NavigateToAsync(e.NavigationMode, parameter, FrameFacade.Frame.Content).ConfigureAwait(false);
#endif
                    }
                }
                catch (Exception ex)
                {
                    DebugWrite($"DispatchAsync/NavigateToAsync {ex.Message}");
                    throw;
                }
                //}, 1).ConfigureAwait(false);
            };
        }

        private INavigable ResolveForPage(Page page)
        {
            if (!(page.DataContext is INavigable) | page.DataContext == null)
            {
                // to support dependency injection, but keeping it optional.
                var viewModel = BootStrapper.Current.ResolveForPage(page, this);
                if (viewModel != null)
                {
                    page.DataContext = viewModel;
                    return viewModel;
                }
            }
            return page.DataContext as INavigable;
        }

        // before navigate (cancellable)
        bool NavigatingFrom(Page page, Type targetPageType, object targetPageParameter, INavigable dataContext, bool suspending, NavigationMode mode)
        {
            DebugWrite($"Suspending: {suspending}");

            dataContext.NavigationService = this;
            dataContext.Dispatcher = this.GetDispatcherWrapper();
            dataContext.SessionState = BootStrapper.Current.SessionState;

            var args = new NavigatingEventArgs
            {
                NavigationMode = mode,
                SourcePageType = FrameFacade.CurrentPageType,
                Parameter = FrameFacade.CurrentPageParam,
                Suspending = suspending,
                TargetPageType = targetPageType,
                TargetPageParameter = targetPageParameter
            };
            dataContext.OnNavigatingFrom(args);
            return !args.Cancel;
        }

        // after navigate
        async Task NavigateFromAsync(Page page, INavigable dataContext, bool suspending)
        {
            DebugWrite($"Suspending: {suspending}");

            dataContext.NavigationService = this;
            dataContext.Dispatcher = this.GetDispatcherWrapper();
            dataContext.SessionState = BootStrapper.Current.SessionState;

            var pageState = FrameFacade.PageStateSettingsService(page.GetType()).Values;
            await dataContext.OnNavigatedFromAsync(pageState, suspending).ConfigureAwait(false);
        }

        async Task NavigateToAsync(NavigationMode mode, object parameter, object frameContent = null
#if DEBUG || AMUGRAM_DIAGNOSTICS
            , object frameParameter = null
#endif
        )
        {
            DebugWrite($"Mode: {mode}, Parameter: {parameter} FrameContent: {frameContent}");

            frameContent = frameContent ?? FrameFacade.Frame.Content;

            var page = frameContent as Page;
            if (page != null)
            {
                var cleaned = false;
                if (page is IActivablePage cleanup)
                {
                    cleaned = true;
                    cleanup.Activate();
                }

                //if (mode == NavigationMode.New)
                //{
                //    var pageState = FrameFacadeInternal.PageStateSettingsService(page.GetType()).Values;
                //    pageState?.Clear();
                //}

                var dataContext = ResolveForPage(page);
                if (dataContext != null)
                {
                    // prepare for state load
                    dataContext.NavigationService = this;
                    dataContext.Dispatcher = this.GetDispatcherWrapper();
                    dataContext.SessionState = BootStrapper.Current.SessionState;
                    var pageState = FrameFacade.PageStateSettingsService(page.GetType(), parameter: parameter).Values;
#if DEBUG || AMUGRAM_DIAGNOSTICS
                    var diagnosticChat = dataContext as Amugram.ViewModels.DialogViewModel;
                    if (diagnosticChat != null)
                    {
                        // ChatPage navigation resolves the frame cache key to a chat ID
                        // before this method. Correlate with the original frame key.
                        diagnosticChat.DiagnosticNavigationRequested = Equals(frameParameter, _diagnosticChatParameter)
                            ? _diagnosticChatRequested : 0;
                        _diagnosticChatRequested = 0;
                        _diagnosticChatParameter = null;
                    }
                    var diagnosticNavStarted = Stopwatch.GetTimestamp();
#endif
                    await dataContext.OnNavigatedToAsync(parameter, mode, pageState);
#if DEBUG || AMUGRAM_DIAGNOSTICS
                    if (diagnosticChat != null)
                        StartupDiagnostics.Trace("chat.navigation.vm.ms=" + ((Stopwatch.GetTimestamp() - diagnosticNavStarted) * 1000L / Stopwatch.Frequency));
#endif

                    // update bindings after NavTo initializes data
                    //XamlUtils.InitializeBindings(page);
                    if (page.Content is UserControl pageWith && !cleaned)
                    {
                        XamlUtils.UpdateBindings(pageWith);
                    }
                    else
                    {
                        XamlUtils.UpdateBindings(page);
                    }
                }
            }
        }

        public Task<ViewLifetimeControl> OpenAsync(Type page, object parameter = null, string title = null, ViewSizePreference size = ViewSizePreference.UseHalf)
        {
            DebugWrite($"Page: {page}, Parameter: {parameter}, Title: {title}, Size: {size}");
            return viewService.OpenAsync(page, parameter, title, size, SessionId);
        }

        public Task<ViewLifetimeControl> OpenAsync(Func<UIElement> content, object parameter)
        {
            DebugWrite($"Content: {content}, Parameter: {parameter}");
            return viewService.OpenAsync(content, parameter);
        }

        public bool Navigate(Type page, object parameter = null, IDictionary<string, object> state = null, NavigationTransitionInfo infoOverride = null)
        {
            var traceFeaturePage = page == typeof(ModernFeaturePage);
            if (traceFeaturePage) MediaTrace.WriteImmediate("feature.navigation-service.begin", "parameter=" + (parameter == null ? "null" : parameter.GetType().Name));
            DebugWrite($"Page: {page}, Parameter: {parameter}, NavigationTransitionInfo: {infoOverride}");

            if (page == null)
                throw new ArgumentNullException(nameof(page));

            // use CurrentPageType/Param instead of LastNavigationType/Parameter to avoid new navigation to the current
            // page in some race conditions.
            if ((page.FullName == CurrentPageType?.FullName) && (parameter == CurrentPageParam))
                return false;

            if ((page.FullName == CurrentPageType?.FullName) && (parameter?.Equals(CurrentPageParam) ?? false))
                return false;

            if (state != null)
            {
                var pageState = FrameFacade.PageStateSettingsService(page, 1, parameter).Values;
                foreach (var item in state)
                {
                    pageState[item.Key] = item.Value;
                }
            }

            if (page == typeof(ChatPage))
            {
                var cacheKey = Guid.NewGuid().ToString();
                var chatId = (long)parameter;

                parameter = cacheKey;
                CacheKeyToChatId[cacheKey] = chatId;
            }

            if (!Amugram.Common.DesktopPowerSavingPolicy.AreSmoothTransitionsEnabled) infoOverride = new SuppressNavigationTransitionInfo();
            if (traceFeaturePage) MediaTrace.WriteImmediate("feature.navigation-service.frame.begin", "page=ModernFeaturePage");
            if (page == typeof(MiniAppPage)) MiniAppPage.PrepareMemoryForNavigation();
            // A cached chat retains its message visuals while the web engine
            // is running. On low-memory phones recreate that page on return.
            var chatPage = page == typeof(MiniAppPage) ? FrameFacade.Frame.Content as ChatPage : null;
            var previousCacheMode = chatPage?.NavigationCacheMode;
            var oldChatViewModel = chatPage?.ViewModel;
            var frame = FrameFacade.Frame;
            var cacheSize = frame.CacheSize;
            var trimCache = page == typeof(MiniAppPage) && MiniAppPage.NeedsMemoryRelief();
            if (trimCache)
            {
                frame.CacheSize = 0;
                // A transition keeps the outgoing chat's visual surface alive
                // while Chromium is starting on phones with a small quota.
                infoOverride = new SuppressNavigationTransitionInfo();
            }
            if (chatPage != null && Windows.System.MemoryManager.AppMemoryUsageLimit > 0 &&
                Windows.System.MemoryManager.AppMemoryUsageLimit <= 512UL * 1024 * 1024)
                chatPage.NavigationCacheMode = NavigationCacheMode.Disabled;
            bool result;
#if DEBUG || AMUGRAM_DIAGNOSTICS
            if (page == typeof(ChatPage))
            {
                _diagnosticChatParameter = parameter;
                _diagnosticChatRequested = Stopwatch.GetTimestamp();
                StartupDiagnostics.Trace("chat.navigation.request");
            }
#endif
            try { result = FrameFacade.Navigate(page, parameter, infoOverride); }
            finally
            {
                if (trimCache) frame.CacheSize = cacheSize;
                if (chatPage != null && FrameFacade.Frame.Content == chatPage && previousCacheMode.HasValue)
                    chatPage.NavigationCacheMode = previousCacheMode.Value;
            }
#if DEBUG || AMUGRAM_DIAGNOSTICS
            if (!result && page == typeof(ChatPage))
            {
                _diagnosticChatParameter = null;
                _diagnosticChatRequested = 0;
            }
#endif
            // A cancelled navigation must leave the current chat untouched.
            if (result && trimCache && chatPage != null &&
                chatPage.NavigationCacheMode == NavigationCacheMode.Disabled &&
                FrameFacade.Frame.Content != chatPage)
            {
                oldChatViewModel?.Items.ReleaseForMiniApp();
                // The disabled page cannot be reused on back navigation. Drop
                // its XAML roots as well as its messages so the outgoing chat
                // does not retain image surfaces during engine startup.
                chatPage.Header = null;
                chatPage.Content = null;
                chatPage.DataContext = null;
            }
            if (traceFeaturePage) MediaTrace.WriteImmediate("feature.navigation-service.frame.returned", "result=" + result);
            return result;
        }

        public event EventHandler<CancelEventArgs<Type>> BeforeSavingNavigation;

        public async Task SaveAsync()
        {
            DebugWrite($"Frame: {FrameFacade.FrameId}");

            if (CurrentPageType == null)
                return;
            var args = new CancelEventArgs<Type>(FrameFacade.CurrentPageType);
            BeforeSavingNavigation?.Invoke(this, args);
            if (args.Cancel)
                return;

            var state = FrameFacade.PageStateSettingsService(GetType().ToString());
            if (state == null)
            {
                throw new InvalidOperationException("State container is unexpectedly null");
            }

            state.Write<string>("CurrentPageType", CurrentPageType.AssemblyQualifiedName);
            state.Write<object>("CurrentPageParam", CurrentPageParam);
            state.Write<string>("NavigateState", FrameFacade?.NavigationService.NavigationState);

            await Task.CompletedTask;
        }

        public event TypedEventHandler<INavigationService, Type> AfterRestoreSavedNavigation;


        public async Task<bool> LoadAsync()
        {
            DebugWrite($"Frame: {FrameFacade.FrameId}");

            try
            {
                var state = FrameFacade.PageStateSettingsService(GetType().ToString());
                if (state == null || !state.Exists("CurrentPageType"))
                {
                    return false;
                }

                FrameFacade.CurrentPageType = Type.GetType(state.Read<string>("CurrentPageType"));
                FrameFacade.CurrentPageParam = state.Read<object>("CurrentPageParam");
                FrameFacade.NavigationService.NavigationState = state.Read<string>("NavigateState");

                await NavigateToAsync(NavigationMode.Refresh, FrameFacade.CurrentPageParam);
                while (FrameFacade.Frame.Content == null)
                {
                    await Task.Delay(1);
                }
                AfterRestoreSavedNavigation?.Invoke(this, FrameFacade.CurrentPageType);
                return true;
            }
            catch { return false; }
        }

        public void Refresh() { FrameFacade.Refresh(); }
        public void Refresh(object param) { FrameFacade.Refresh(param); }

        public void GoBack(NavigationTransitionInfo infoOverride = null)
        {
            if (!Amugram.Common.DesktopPowerSavingPolicy.AreSmoothTransitionsEnabled) infoOverride = new SuppressNavigationTransitionInfo();
            if (FrameFacade.CanGoBack) FrameFacade.GoBack(infoOverride);
        }

        public bool CanGoBack => FrameFacade.CanGoBack;

        public void GoForward() { FrameFacade.GoForward(); }

        public bool CanGoForward => FrameFacade.CanGoForward;

        public void ClearCache(bool removeCachedPagesInBackStack = false)
        {
            DebugWrite($"Frame: {FrameFacade.FrameId}");

            int currentSize = FrameFacade.Frame.CacheSize;

            if (removeCachedPagesInBackStack)
            {
                FrameFacade.Frame.CacheSize = 0;
            }
            else
            {
                if (FrameFacade.Frame.BackStackDepth == 0)
                    FrameFacade.Frame.CacheSize = 1;
                else
                    FrameFacade.Frame.CacheSize = FrameFacade.Frame.BackStackDepth;
            }

            FrameFacade.Frame.CacheSize = currentSize;
        }

        public void ClearHistory() { FrameFacade.Frame.BackStack.Clear(); }

        public async void Resuming()
        {
            DebugWrite($"Frame: {FrameFacade.FrameId}");

            var page = FrameFacade.Content as Page;
            if (page != null)
            {
                var dataContext = ResolveForPage(page);
                if (dataContext != null)
                {
                    dataContext.NavigationService = this;
                    dataContext.Dispatcher = this.GetDispatcherWrapper();
                    dataContext.SessionState = BootStrapper.Current.SessionState;
                    var pageState = FrameFacade.PageStateSettingsService(page.GetType(), parameter: FrameFacade.CurrentPageParam).Values;
                    await dataContext.OnNavigatedToAsync(FrameFacade.CurrentPageParam, NavigationMode.Refresh, pageState);

                    // update bindings after NavTo initializes data
                    //XamlUtils.InitializeBindings(page);
                    if (page.Content is UserControl pageWith)
                    {
                        XamlUtils.UpdateBindings(pageWith);
                    }
                    else
                    {
                        XamlUtils.UpdateBindings(page);
                    }
                }
            }
        }

        public async Task SuspendingAsync()
        {
            DebugWrite($"Frame: {FrameFacade.FrameId}");

            await SaveAsync();

            var page = FrameFacade.Content as Page;
            if (page != null)
            {
                var dataContext = ResolveForPage(page);
                if (dataContext != null)
                {
                    await NavigateFromAsync(page, dataContext, true).ConfigureAwait(false);
                }
            }
        }

        public Type CurrentPageType => FrameFacade.CurrentPageType;
        public object CurrentPageParam => FrameFacade.CurrentPageParam;
    }
}

