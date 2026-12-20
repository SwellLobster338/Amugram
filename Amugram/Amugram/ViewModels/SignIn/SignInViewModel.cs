using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Entities;
using Amugram.Services;
using Amugram.ViewModels.Delegates;
using Amugram.Views.Settings;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels.SignIn
{
    public class SignInViewModel : TLViewModelBase, IDelegable<ISignInDelegate>
    {
        private readonly ISessionService _sessionService;
        private readonly ILifetimeService _lifetimeService;
        private readonly INotificationsService _notificationsService;
        private bool _sendingPhoneNumber;
        private int _signInViewGeneration;

        public ISignInDelegate Delegate { get; set; }

        public SignInViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator, ISessionService sessionService, ILifetimeService lifecycleService, INotificationsService notificationsService)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            _sessionService = sessionService;
            _lifetimeService = lifecycleService;
            _notificationsService = notificationsService;

            SwitchCommand = new RelayCommand(SwitchExecute);
            SendCommand = new RelayCommand(SendExecute, CanSendPhoneNumber);
            ProxyCommand = new RelayCommand(ProxyExecute);
        }

        public override Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            ProtoService.Send(new GetCountryCode(), result =>
            {
                if (result is Text text)
                {
                    BeginOnUIThread(() => GotUserCountry(text.TextValue));
                }
            });

            var authState = ProtoService.GetAuthorizationState();
            var waitState = authState is AuthorizationStateWaitPhoneNumber
                || authState is AuthorizationStateWaitPremiumPurchase
                || authState is AuthorizationStateWaitEmailAddress
                || authState is AuthorizationStateWaitEmailCode
                || authState is AuthorizationStateWaitCode
                || authState is AuthorizationStateWaitPassword;

            // A new account can reach the phone page while TDLib is still
            // accepting SetTdlibParameters. Keep the form visible but don't
            // allow a phone request until the client reaches an auth state.
            if (authState is AuthorizationStateWaitTdlibParameters)
            {
                IsLoading = true;
            }

            // Tokens rotate even while the phone form is selected. Keep the
            // latest link without switching the user's selected login method.
            if (authState is AuthorizationStateWaitOtherDeviceConfirmation rotating)
            {
                Token = rotating.Link;
                Delegate?.UpdateQrCode(rotating.Link);
                Delegate?.UpdateQrCodeMode(PreferPhone ? QrCodeMode.Secondary : QrCodeMode.Primary);
            }
            else if (PreferPhone || waitState)
            {
                IsLoading = false;

                // QR authentication is a supported TDLib action, not a server UI experiment.
                Delegate?.UpdateQrCodeMode(QrCodeMode.Secondary);
            }

            SendCommand?.RaiseCanExecuteChanged();

            return Task.CompletedTask;
        }

        private void GotUserCountry(string code)
        {
            Country country = null;
            foreach (var local in Country.Countries)
            {
                if (string.Equals(local.Code, code, StringComparison.OrdinalIgnoreCase))
                {
                    country = local;
                    break;
                }
            }

            if (country != null && SelectedCountry == null && string.IsNullOrEmpty(PhoneNumber))
            {
                BeginOnUIThread(() =>
                {
                    SelectedCountry = country;
                });
            }
        }

        public override Task OnNavigatedFromAsync(IDictionary<string, object> pageState, bool suspending)
        {
            if (!suspending)
            {
                _signInViewGeneration++;
            }

            return base.OnNavigatedFromAsync(pageState, suspending);
        }

        private string _token;
        public string Token
        {
            get => _token;
            set => Set(ref _token, value);
        }

        private Country _selectedCountry;
        public Country SelectedCountry
        {
            get => _selectedCountry;
            set => Set(ref _selectedCountry, value);
        }

        private string _phoneNumber;
        public string PhoneNumber
        {
            get => _phoneNumber;
            set => Set(ref _phoneNumber, value);
        }

        public IList<Country> Countries { get; } = Country.Countries.OrderBy(x => x.DisplayName).ToList();

        public override bool IsLoading
        {
            get => base.IsLoading;
            set
            {
                if (base.IsLoading != value)
                {
                    base.IsLoading = value;
                    SendCommand?.RaiseCanExecuteChanged();
                }
            }
        }

        public RelayCommand SwitchCommand { get; }
        public bool PreferPhone { get; set; }
        private bool _requestingQr;
        private async void SwitchExecute()
        {
            if (_requestingQr) return;
            _requestingQr = true;
            try
            {
                StartupDiagnostics.Stage("signin.qr.request.begin:state=" + ProtoService.GetAuthorizationState()?.GetType().Name);
                PreferPhone = false;
                Token = null;
                Delegate?.UpdateQrCodeMode(QrCodeMode.Primary);
                if (ProtoService.AuthorizationState is AuthorizationStateWaitOtherDeviceConfirmation existing)
                {
                    Token = existing.Link;
                    Delegate?.UpdateQrCode(existing.Link);
                    return;
                }
                var response = await ProtoService.SendAsync(new RequestQrCodeAuthentication(new long[0]));
                if (response is Error error)
                {
                    StartupDiagnostics.Stage("signin.qr.request.error:code=" + error.Code);
                    Delegate?.UpdateQrCodeMode(QrCodeMode.Secondary);
                    await MessagePopup.ShowAsync(error.Message, Strings.Resources.AppName, Strings.Resources.OK);
                }
                else
                {
                    StartupDiagnostics.Stage("signin.qr.request.response:" + (response?.GetType().Name ?? "null"));
                }
            }
            catch (Exception ex)
            {
                StartupDiagnostics.Failure(ex, "QR authentication");
                Delegate?.UpdateQrCodeMode(QrCodeMode.Secondary);
                try { await MessagePopup.ShowAsync(ex.Message, Strings.Resources.AppName, Strings.Resources.OK); }
                catch (Exception popupError) { StartupDiagnostics.Failure(popupError, "QR error dialog"); }
            }
            finally { _requestingQr = false; }
        }

        public RelayCommand SendCommand { get; }
        private bool CanSendPhoneNumber()
        {
            return !IsLoading && !_sendingPhoneNumber
                && !(ProtoService.GetAuthorizationState() is AuthorizationStateWaitTdlibParameters);
        }

        private async void SendExecute()
        {
            await SendCoreAsync();
        }

        private async Task SendCoreAsync()
        {
            if (!CanSendPhoneNumber())
            {
                return;
            }

            _sendingPhoneNumber = true;
            var viewGeneration = _signInViewGeneration;
            var requestAccepted = false;
            SendCommand.RaiseCanExecuteChanged();

            try
            {
                var phoneNumber = _phoneNumber?.Trim('+').Replace(" ", string.Empty);
                if (string.IsNullOrEmpty(_phoneNumber))
                {
                    RaisePropertyChanged("PHONE_NUMBER_INVALID");
                    return;
                }

                foreach (var session in _lifetimeService.Items)
                {
                    // We don't want to check other accounts if current one is test
                    if (Settings.UseTestDC || session.Settings.UseTestDC)
                    {
                        continue;
                    }

                    var user = session.ProtoService.GetUser(session.UserId);
                    if (user == null)
                    {
                        continue;
                    }

                    if (user.PhoneNumber.Contains(phoneNumber) || phoneNumber.Contains(user.PhoneNumber))
                    {
                        var confirm = await MessagePopup.ShowAsync(Strings.Resources.AccountAlreadyLoggedIn, Strings.Resources.AppName, Strings.Resources.AccountSwitch, Strings.Resources.OK);
                        if (!IsCurrentSignInView(viewGeneration))
                        {
                            return;
                        }

                        if (confirm == ContentDialogResult.Primary)
                        {
                            _lifetimeService.PreviousItem = session;
                            ProtoService.Send(new Destroy());
                        }

                        return;
                    }
                }

                IsLoading = true;

                await _notificationsService.CloseAsync();
                if (!IsCurrentSignInView(viewGeneration))
                {
                    return;
                }

                var function = new SetAuthenticationPhoneNumber(phoneNumber, new PhoneNumberAuthenticationSettings(false, false, false, false, false, null, new string[0]));
                var request = default(Task<BaseObject>);

                if (ProtoService.AuthorizationState is AuthorizationStateWaitOtherDeviceConfirmation)
                {
                    request = _sessionService.SetAuthenticationPhoneNumberAsync(function);
                }
                else
                {
                    request = ProtoService.SendAsync(function);
                }

                var response = await request;
                if (response is Ok)
                {
                    // Keep the command locked until the authorization update routes to the next step.
                    requestAccepted = true;
                }
                else if (response is Error error)
                {
                    IsLoading = false;

                    if (IsCurrentSignInView(viewGeneration))
                    {
                        if (error.TypeEquals(ErrorType.PHONE_NUMBER_INVALID))
                        {
                            //needShowInvalidAlert(req.phone_number, false);
                            await ShowSignInMessageAsync(Strings.Resources.InvalidPhoneNumber, viewGeneration);
                        }
                        else if (error.TypeEquals(ErrorType.PHONE_PASSWORD_FLOOD))
                        {
                            await ShowSignInMessageAsync(Strings.Resources.FloodWait, viewGeneration);
                        }
                        else if (error.TypeEquals(ErrorType.PHONE_NUMBER_FLOOD))
                        {
                            await ShowSignInMessageAsync(Strings.Resources.PhoneNumberFlood, viewGeneration);
                        }
                        else if (error.TypeEquals(ErrorType.PHONE_NUMBER_BANNED))
                        {
                            //needShowInvalidAlert(req.phone_number, true);
                            await ShowSignInMessageAsync(Strings.Resources.BannedPhoneNumber, viewGeneration);
                        }
                        else if (error.TypeEquals(ErrorType.PHONE_CODE_EMPTY) || error.TypeEquals(ErrorType.PHONE_CODE_INVALID))
                        {
                            await ShowSignInMessageAsync(Strings.Resources.InvalidCode, viewGeneration);
                        }
                        else if (error.TypeEquals(ErrorType.PHONE_CODE_EXPIRED))
                        {
                            await ShowSignInMessageAsync(Strings.Resources.CodeExpired, viewGeneration);
                        }
                        else if (error.Message.StartsWith("FLOOD_WAIT"))
                        {
                            await ShowSignInMessageAsync(Strings.Resources.FloodWait, viewGeneration);
                        }
                        else if (error.Code != -1000)
                        {
                            await ShowSignInMessageAsync(error.Message, viewGeneration);
                        }
                    }
                }
                else if (IsCurrentSignInView(viewGeneration))
                {
                    IsLoading = false;
                    await ShowSignInMessageAsync(Strings.Resources.ErrorOccurred, viewGeneration);
                }
            }
            catch (Exception ex)
            {
                StartupDiagnostics.Failure(ex, "Sign-in phone number");
                IsLoading = false;
                await ShowSignInMessageAsync(Strings.Resources.ErrorOccurred, viewGeneration);
            }
            finally
            {
                _sendingPhoneNumber = false;
                if (!requestAccepted || !IsCurrentSignInView(viewGeneration))
                {
                    IsLoading = false;
                }

                SendCommand.RaiseCanExecuteChanged();
            }
        }

        private bool IsCurrentSignInView(int generation)
        {
            return generation == _signInViewGeneration;
        }

        private async Task ShowSignInMessageAsync(string message, int generation)
        {
            if (!IsCurrentSignInView(generation))
            {
                return;
            }

            try
            {
                await MessagePopup.ShowAsync(message, Strings.Resources.AppName, Strings.Resources.OK);
            }
            catch (Exception ex)
            {
                StartupDiagnostics.Failure(ex, "Sign-in error dialog");
            }
        }

        public RelayCommand ProxyCommand { get; }
        private void ProxyExecute()
        {
            NavigationService.Navigate(typeof(SettingsProxiesPage));
        }
    }
}
