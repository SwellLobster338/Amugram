using Telegram.Td.Api;
using Unigram.Controls;
using Unigram.Navigation.Services;
using Unigram.Services;
using Unigram.ViewModels.SignIn;
using Unigram.Views;
using Unigram.Views.SignIn;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Unigram.Common
{
    public class TLRootNavigationService : NavigationService, IHandle<UpdateAuthorizationState>
    {
        private readonly ILifetimeService _lifetimeService;
        private readonly ISessionService _sessionService;

        public TLRootNavigationService(ISessionService sessionService, Frame frame, int session, string id)
            : base(frame, session, id)
        {
            _lifetimeService = TLContainer.Current.Lifetime;
            _sessionService = sessionService;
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
            switch (state)
            {
                case AuthorizationStateReady ready:
                    Navigate(typeof(MainPage));
                    break;
                case AuthorizationStateWaitPhoneNumber waitPhoneNumber:
                case AuthorizationStateWaitOtherDeviceConfirmation waitOtherDeviceConfirmation:
                case AuthorizationStateWaitPremiumPurchase waitPremiumPurchase:
                case AuthorizationStateWaitEmailAddress waitEmailAddress:
                case AuthorizationStateWaitEmailCode waitEmailCode:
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
                    Navigate(typeof(SignInSentCodePage));
                    break;
                case AuthorizationStateWaitRegistration waitRegistration:
                    Navigate(typeof(SignUpPage));
                    break;
                case AuthorizationStateWaitPassword waitPassword:
                    if (!string.IsNullOrEmpty(waitPassword.RecoveryEmailAddressPattern))
                    {
                        await MessagePopup.ShowAsync(string.Format(Strings.Resources.RestoreEmailSent, waitPassword.RecoveryEmailAddressPattern), Strings.Resources.AppName, Strings.Resources.OK);
                    }

                    Navigate(string.IsNullOrEmpty(waitPassword.RecoveryEmailAddressPattern) ? typeof(SignInPasswordPage) : typeof(SignInRecoveryPage));
                    break;
            }
        }
    }
}
