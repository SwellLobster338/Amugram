using System;
using System.Globalization;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Navigation.Services;
using Amugram.Services;
using Windows.UI.Xaml.Controls;

namespace Amugram.ViewModels.SignIn
{
    public class SignUpViewModel : TLViewModelBase
    {
        private int _operationVersion;

        public SignUpViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            SendCommand = new RelayCommand(SendExecute, () => !IsLoading);
        }

        private string _firstName;
        public string FirstName
        {
            get { return _firstName; }
            set { Set(ref _firstName, value); }
        }

        private string _lastName;
        public string LastName
        {
            get { return _lastName; }
            set { Set(ref _lastName, value); }
        }

        public RelayCommand SendCommand { get; }

        private async void SendExecute()
        {
            await SendCoreAsync();
        }

        private async Task SendCoreAsync()
        {
            if (IsLoading)
            {
                return;
            }

            if (string.IsNullOrEmpty(_firstName))
            {
                RaisePropertyChanged("FIRSTNAME_INVALID");
                return;
            }

            var operationVersion = _operationVersion;
            IsLoading = true;
            SendCommand.RaiseCanExecuteChanged();

            try
            {
                var state = ProtoService.GetAuthorizationState();
                if (state is AuthorizationStateWaitRegistration waitRegistration &&
                    waitRegistration.TermsOfService != null && waitRegistration.TermsOfService.ShowPopup)
                {
                    if (!await ConfirmTermsAsync(waitRegistration, operationVersion))
                    {
                        return;
                    }
                }

                if (!IsCurrent(operationVersion))
                {
                    return;
                }

                var response = await ProtoService.SendAsync(new RegisterUser(_firstName, _lastName ?? string.Empty, false));
                if (!IsCurrent(operationVersion))
                {
                    return;
                }

                if (response is Ok)
                {
                    // The authorization update owns navigation after successful registration.
                    return;
                }

                if (response is Error error)
                {
                    Logs.Logger.Error(Logs.Target.API, "account.registerUser error code=" + error.Code);
                    var message = GetRegistrationErrorMessage(error);
                    if (!string.IsNullOrWhiteSpace(message))
                    {
                        await ShowRegistrationMessageAsync(message, operationVersion);
                    }

                    return;
                }

                await ShowRegistrationMessageAsync(Strings.Resources.ErrorOccurred, operationVersion);
            }
            catch (Exception exception)
            {
                Logs.Logger.Error(Logs.Target.API, "account.registerUser exception " + exception.GetType().Name);
                await ShowRegistrationMessageAsync(Strings.Resources.ErrorOccurred, operationVersion);
            }
            finally
            {
                IsLoading = false;
                SendCommand.RaiseCanExecuteChanged();
            }
        }

        private async Task<bool> ConfirmTermsAsync(AuthorizationStateWaitRegistration waitRegistration, int operationVersion)
        {
            var terms = waitRegistration.TermsOfService;
            while (IsCurrent(operationVersion))
            {
                var confirm = await MessagePopup.ShowAsync(terms.Text, Strings.Resources.TermsOfService, Strings.Resources.SignUp, Strings.Resources.Decline);
                if (!IsCurrent(operationVersion))
                {
                    return false;
                }

                if (confirm == ContentDialogResult.Primary)
                {
                    if (terms.MinUserAge <= 0)
                    {
                        return true;
                    }

                    var age = await MessagePopup.ShowAsync(string.Format(Strings.Resources.TosAgeText, terms.MinUserAge), Strings.Resources.TosAgeTitle, Strings.Resources.Agree, Strings.Resources.Cancel);
                    if (!IsCurrent(operationVersion))
                    {
                        return false;
                    }

                    if (age == ContentDialogResult.Primary)
                    {
                        return true;
                    }
                }

                var decline = await MessagePopup.ShowAsync(Strings.Resources.TosUpdateDecline, Strings.Resources.TermsOfService, Strings.Resources.DeclineDeactivate, Strings.Resources.Back);
                if (!IsCurrent(operationVersion))
                {
                    return false;
                }

                if (decline != ContentDialogResult.Primary)
                {
                    continue;
                }

                var delete = await MessagePopup.ShowAsync(Strings.Resources.TosDeclineDeleteAccount, Strings.Resources.AppName, Strings.Resources.Deactivate, Strings.Resources.Cancel);
                if (!IsCurrent(operationVersion))
                {
                    return false;
                }

                if (delete != ContentDialogResult.Primary)
                {
                    continue;
                }

                ProtoService.Send(new LogOut());
                return false;
            }

            return false;
        }

        private string GetRegistrationErrorMessage(Error error)
        {
            if (error.TypeEquals(ErrorType.FIRSTNAME_INVALID))
            {
                RaisePropertyChanged("FIRSTNAME_INVALID");
                return Strings.Resources.InvalidFirstName;
            }

            if (error.TypeEquals(ErrorType.LASTNAME_INVALID))
            {
                return Strings.Resources.InvalidLastName;
            }

            if (error.TypeEquals(ErrorType.PHONE_NUMBER_INVALID))
            {
                return Strings.Resources.InvalidPhoneNumber;
            }

            if (error.TypeEquals(ErrorType.PHONE_CODE_EMPTY) || error.TypeEquals(ErrorType.PHONE_CODE_INVALID))
            {
                return Strings.Resources.InvalidCode;
            }

            if (error.TypeEquals(ErrorType.PHONE_CODE_EXPIRED))
            {
                return Strings.Resources.CodeExpired;
            }

            if (error.Message != null && error.Message.StartsWith("FLOOD_WAIT", StringComparison.Ordinal))
            {
                return GetFloodWaitText(error.Message);
            }

            if (error.Code == -1000)
            {
                return null;
            }

            return string.IsNullOrWhiteSpace(error.Message) ? Strings.Resources.ErrorOccurred : error.Message;
        }

        private async Task ShowRegistrationMessageAsync(string message, int operationVersion)
        {
            if (!IsCurrent(operationVersion) || string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            try
            {
                await MessagePopup.ShowAsync(message, Strings.Resources.AppName, Strings.Resources.OK);
            }
            catch (Exception exception)
            {
                Logs.Logger.Error(Logs.Target.API, "account.registerUser error dialog " + exception.GetType().Name);
            }
        }

        private bool IsCurrent(int operationVersion)
        {
            return operationVersion == _operationVersion;
        }

        public override void OnNavigatingFrom(NavigatingEventArgs args)
        {
            base.OnNavigatingFrom(args);
            if (args != null && !args.Suspending)
            {
                _operationVersion++;
            }
        }

        private static string GetFloodWaitText(string message)
        {
            var separator = message == null ? -1 : message.LastIndexOf('_');
            int seconds;
            if (separator >= 0 && separator < message.Length - 1 &&
                int.TryParse(message.Substring(separator + 1), NumberStyles.None, CultureInfo.InvariantCulture, out seconds) &&
                seconds > 0)
            {
                return string.Format(Strings.Resources.FloodWaitTime, Locale.FormatCallDuration(seconds));
            }

            return Strings.Resources.FloodWait;
        }
    }
}
