using Telegram.Td.Api;
using Amugram.Controls;
using Amugram.Navigation.Services;
using Amugram.Services;
using Amugram.ViewModels.SignIn;
using Amugram.Views;
using Amugram.Views.Host;
using Amugram.Views.SignIn;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media.Animation;
using Windows.UI.Xaml.Navigation;
using Windows.UI.Xaml;

namespace Amugram.Common
{
    public class TLRootNavigationService : NavigationService, IHandle<UpdateAuthorizationState>
    {
        private readonly ILifetimeService _lifetimeService;
        private readonly ISessionService _sessionService;
        private bool _startupReadyNavigationPending;
        private bool _startupReadySuppressTransition;
        private RootPage _rootPage;

        public TLRootNavigationService(ISessionService sessionService, Frame frame, int session, string id)
            : base(frame, session, id)
        {
            _lifetimeService = TLContainer.Current.Lifetime;
            _sessionService = sessionService;
        }

        public void AttachRootPage(RootPage rootPage)
        {
            _rootPage = rootPage;
        }

        public void Handle(UpdateAuthorizationState update)
        {
            Handle(update.AuthorizationState);
        }

        // Authorization updates can arrive before the root navigation frame exists.
        // Replaying the current state when the frame is attached prevents an empty shell
        // on cold start (for example when TDLib is already waiting for a phone number).
        public async void Handle(AuthorizationState state)
        {
            // TDLib parameters are an internal initialization step. It can be
            // queued on the UI thread after TDLib has already reached Ready.
            // Keep the loading shell until an actionable authorization state
            // arrives instead of constructing a SignInPage that is discarded.
            if (state is AuthorizationStateWaitTdlibParameters) return;

            // Authorization updates may wait in the dispatcher queue while
            // TDLib advances. Never navigate for a state already superseded
            // by the active session's current state.
            var current = _sessionService.ProtoService?.GetAuthorizationState();
            if (state != null && current != null && state.GetType() != current.GetType()) return;

            // Any newer authorization state invalidates a deferred Ready. This is
            // intentionally outside the switch so newly added TDLib states also
            // supersede an earlier Ready before layout completes.
            if (!(state is AuthorizationStateReady))
            {
                _startupReadyNavigationPending = false;
            }

            StartupDiagnostics.Stage("Navigation.auth:" + state?.GetType().Name);
            switch (state)
            {
                case AuthorizationStateReady ready:
                    // This is the first content shown after startup. Do not spend
                    // time animating the full chat-list page in from the loading
                    // shell; keep the normal transitions for in-app navigation.
                    if (!(Frame.Content is MainPage) && !TryDeferStartupReadyNavigation(true))
                        Navigate(typeof(MainPage), infoOverride: new SuppressNavigationTransitionInfo());
                    break;
                case AuthorizationStateWaitPhoneNumber waitPhoneNumber:
                case AuthorizationStateWaitOtherDeviceConfirmation waitOtherDeviceConfirmation:
                case AuthorizationStateWaitPremiumPurchase waitPremiumPurchase:
                case AuthorizationStateWaitEmailAddress waitEmailAddress:
                case AuthorizationStateWaitEmailCode waitEmailCode:
                    _startupReadyNavigationPending = false;
                    // Token rotation while editing a proxy must not replace the page
                    // or erase its return entry. Replay authorization on return instead.
                    if (Frame.Content is Amugram.Views.Settings.SettingsProxiesPage)
                        break;
                    // Modern TDLib has extra pre-authorization states (email/premium).
                    // SetAuthenticationPhoneNumber and RequestQrCodeAuthentication are valid from
                    // these states too, so always show the real sign-in page instead of the legacy intro shell.
                    if (Frame.Content is SignInPage page && page.DataContext is SignInViewModel viewModel)
                    {
                        await viewModel.OnNavigatedToAsync(null, NavigationMode.Refresh, null);
                    }
                    else
                    {
                        Navigate(typeof(SignInPage));
                    }

                    Frame.BackStack.Clear();
                    if (_lifetimeService.Items.Count > 1)
                    {
                        Frame.BackStack.Add(new PageStackEntry(typeof(BlankPage), null, null));
                    }
                    break;
                case AuthorizationStateWaitCode waitCode:
                    _startupReadyNavigationPending = false;
                    Navigate(typeof(SignInSentCodePage));
                    break;
                case AuthorizationStateWaitRegistration waitRegistration:
                    _startupReadyNavigationPending = false;
                    Navigate(typeof(SignUpPage));
                    break;
                case AuthorizationStateWaitPassword waitPassword:
                    _startupReadyNavigationPending = false;
                    if (!string.IsNullOrEmpty(waitPassword.RecoveryEmailAddressPattern))
                    {
                        await MessagePopup.ShowAsync(string.Format(Strings.Resources.RestoreEmailSent, waitPassword.RecoveryEmailAddressPattern), Strings.Resources.AppName, Strings.Resources.OK);
                    }

                    Navigate(string.IsNullOrEmpty(waitPassword.RecoveryEmailAddressPattern) ? typeof(SignInPasswordPage) : typeof(SignInRecoveryPage));
                    break;
            }
        }

        public bool TryDeferStartupReadyNavigation(bool suppressTransition)
        {
            if (Frame.Content is MainPage)
            {
                _startupReadyNavigationPending = false;
                return true;
            }

            // RootPage reports its first nonzero layout directly. Avoid probing
            // WinRT Frame/Window.Content types here; those casts can fail in the
            // ARM32 .NET Native metadata projection during cold launch.
            var rootLayoutPending = _rootPage == null || !_rootPage.IsStartupLayoutReady;
            if (!rootLayoutPending) return false;

            _startupReadySuppressTransition = suppressTransition;
            _startupReadyNavigationPending = true;
            return true;
        }

        public void CancelDeferredStartupReadyNavigation()
        {
            _startupReadyNavigationPending = false;
        }

        public void ReplayDeferredStartupReadyNavigation()
        {
            if (!_startupReadyNavigationPending) return;

            // WindowContext guards queued updates by generation. Recheck the live
            // session and TDLib state as layout can complete after newer updates.
            if (!_sessionService.IsActive || !ReferenceEquals(_lifetimeService.ActiveItem, _sessionService))
            {
                _startupReadyNavigationPending = false;
                return;
            }

            var currentState = _sessionService.ProtoService?.GetAuthorizationState();
            if (!(currentState is AuthorizationStateReady))
            {
                _startupReadyNavigationPending = false;
                if (currentState != null) Handle(currentState);
                return;
            }

            _startupReadyNavigationPending = false;
            if (Frame.Content is MainPage) return;

            var transition = _startupReadySuppressTransition
                ? (NavigationTransitionInfo)new SuppressNavigationTransitionInfo()
                : null;
            Navigate(typeof(MainPage), infoOverride: transition);
        }
    }
}
