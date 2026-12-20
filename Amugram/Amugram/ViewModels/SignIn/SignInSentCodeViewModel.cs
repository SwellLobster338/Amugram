using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels.SignIn
{
    public class SignInSentCodeViewModel : TLViewModelBase
    {
        public SignInSentCodeViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            SendCommand = new RelayCommand(SendExecute, () => !IsLoading);
            ResendCommand = new RelayCommand(ResendExecute, () => !IsLoading);
        }

        public override Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            var authState = ProtoService.GetAuthorizationState();
            if (authState is AuthorizationStateWaitCode waitCode)
            {
                _codeInfo = waitCode.CodeInfo;

                RaisePropertyChanged(() => CodeInfo);
            }

            return Task.CompletedTask;
        }

        private AuthenticationCodeInfo _codeInfo;
        public AuthenticationCodeInfo CodeInfo
        {
            get
            {
                return _codeInfo;
            }
            set
            {
                Set(ref _codeInfo, value);
            }
        }

        private string _phoneCode;
        public string PhoneCode
        {
            get
            {
                return _phoneCode;
            }
            set
            {
                Set(ref _phoneCode, value);

                var length = 5;

                if (_codeInfo != null && _codeInfo.Type is AuthenticationCodeTypeTelegramMessage appType)
                {
                    length = appType.Length;
                }
                else if (_codeInfo != null && _codeInfo.Type is AuthenticationCodeTypeSms smsType)
                {
                    length = smsType.Length;
                }

                if (_phoneCode.Length == length)
                {
                    SendExecute();
                }
            }
        }

        public string PhoneNumber
        {
            get
            {
                return _codeInfo?.PhoneNumber;
            }
        }

        public RelayCommand SendCommand { get; }
        private async void SendExecute()
        {
            // PhoneCode invokes this directly when the final digit is entered;
            // the RelayCommand's CanExecute guard alone cannot prevent an
            // automatic second request while a resend is still pending.
            if (_codeInfo == null || IsLoading)
            {
                return;
            }

            if (string.IsNullOrEmpty(_phoneCode))
            {
                RaisePropertyChanged("SENT_CODE_INVALID");
                return;
            }

            IsLoading = true;

            var response = await ProtoService.SendAsync(new CheckAuthenticationCode(_phoneCode));
            if (response is Error error)
            {
                IsLoading = false;

                if (error.TypeEquals(ErrorType.PHONE_NUMBER_INVALID))
                {
                    await MessagePopup.ShowAsync(error.Message, Strings.Resources.InvalidPhoneNumber, Strings.Resources.OK);
                }
                else if (error.TypeEquals(ErrorType.PHONE_CODE_EMPTY) || error.TypeEquals(ErrorType.PHONE_CODE_INVALID))
                {
                    await MessagePopup.ShowAsync(error.Message, Strings.Resources.InvalidCode, Strings.Resources.OK);
                }
                else if (error.TypeEquals(ErrorType.PHONE_CODE_EXPIRED))
                {
                    NavigationService.GoBack();
                    NavigationService.Frame.ForwardStack.Clear();

                    await MessagePopup.ShowAsync(error.Message, Strings.Resources.CodeExpired, Strings.Resources.OK);
                }
                else if (error.TypeEquals(ErrorType.FIRSTNAME_INVALID))
                {
                    NavigationService.GoBack();
                    NavigationService.Frame.ForwardStack.Clear();

                    await MessagePopup.ShowAsync(error.Message, Strings.Resources.InvalidFirstName, Strings.Resources.OK);
                }
                else if (error.TypeEquals(ErrorType.LASTNAME_INVALID))
                {
                    NavigationService.GoBack();
                    NavigationService.Frame.ForwardStack.Clear();

                    await MessagePopup.ShowAsync(error.Message, Strings.Resources.InvalidLastName, Strings.Resources.OK);
                }
                else if (error.Message.StartsWith("FLOOD_WAIT"))
                {
                    await MessagePopup.ShowAsync(Strings.Resources.FloodWait, Strings.Resources.AppName, Strings.Resources.OK);
                }
                else if (error.Code != -1000)
                {
                    await MessagePopup.ShowAsync(error.Message, Strings.Resources.AppName, Strings.Resources.OK);
                }

                Logs.Logger.Error(Logs.Target.API, "account.signIn error " + error);
            }
        }

        public RelayCommand ResendCommand { get; }
        private async void ResendExecute()
        {
            if (_codeInfo == null || _codeInfo.NextType == null || IsLoading)
            {
                return;
            }

            IsLoading = true;
            SendCommand.RaiseCanExecuteChanged();
            ResendCommand.RaiseCanExecuteChanged();

            try
            {
                var response = await ProtoService.SendAsync(new ResendAuthenticationCode(new ResendCodeReasonUserRequest()));
                if (response is Ok)
                {
                    // TDLib publishes the resulting authorization state before returning Ok.
                    // Let the root navigation refresh CodeInfo; don't replace the user's code here.
                    return;
                }

                if (response is Error error)
                {
                    // TDLib requires error 406 to be ignored without inspecting its message.
                    if (error.Code == 406)
                    {
                        return;
                    }

                    string message = null;
                    if (error.TypeEquals(ErrorType.PHONE_NUMBER_INVALID))
                    {
                        message = Strings.Resources.InvalidPhoneNumber;
                    }
                    else if (error.TypeEquals(ErrorType.PHONE_CODE_EMPTY) || error.TypeEquals(ErrorType.PHONE_CODE_INVALID))
                    {
                        message = Strings.Resources.InvalidCode;
                    }
                    else if (error.TypeEquals(ErrorType.PHONE_CODE_EXPIRED))
                    {
                        message = Strings.Resources.CodeExpired;
                    }
                    else if (error.Message != null && error.Message.StartsWith("FLOOD_WAIT", StringComparison.Ordinal))
                    {
                        message = GetFloodWaitText(error.Message);
                    }
                    else if (error.Code != -1000)
                    {
                        message = string.IsNullOrWhiteSpace(error.Message)
                            ? Strings.Resources.ErrorOccurred
                            : error.Message;
                    }

                    Logs.Logger.Error(Logs.Target.API, "account.resendAuthenticationCode error " + error);
                    if (!string.IsNullOrWhiteSpace(message))
                    {
                        await MessagePopup.ShowAsync(message, Strings.Resources.AppName, Strings.Resources.OK);
                    }

                    return;
                }

                // The shipped TDLib schema returns Ok; surface unexpected objects as a retryable failure.
                await MessagePopup.ShowAsync(Strings.Resources.ErrorOccurred, Strings.Resources.AppName, Strings.Resources.OK);
            }
            catch (Exception exception)
            {
                Logs.Logger.Error(Logs.Target.API, "account.resendAuthenticationCode exception " + exception);
                try
                {
                    await MessagePopup.ShowAsync(Strings.Resources.ErrorOccurred, Strings.Resources.AppName, Strings.Resources.OK);
                }
                catch (Exception popupException)
                {
                    Logs.Logger.Error(Logs.Target.API, "account.resendAuthenticationCode error dialog " + popupException);
                }
            }
            finally
            {
                IsLoading = false;
                SendCommand.RaiseCanExecuteChanged();
                ResendCommand.RaiseCanExecuteChanged();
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
