using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Entities;
using Amugram.Services;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels.SignIn
{
    public class SignInRecoveryViewModel : TLViewModelBase
    {
        private AuthorizationStateWaitPassword _parameters;
        private bool _isActive;
        private bool _isPromptOpen;
        private int _operationVersion;

        public SignInRecoveryViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            SendCommand = new RelayCommand(SendExecute, () => CanStartOperation && _parameters != null);
            ForgotCommand = new RelayCommand(ForgotExecute, () => CanStartOperation && _parameters != null);
            ResetCommand = new RelayCommand(ResetExecute, () => CanStartOperation && _parameters != null && !_parameters.HasRecoveryEmailAddress && IsResettable);
        }

        public override bool IsLoading
        {
            get { return base.IsLoading; }
            set
            {
                if (base.IsLoading == value)
                {
                    return;
                }

                base.IsLoading = value;
                RaiseCommandsCanExecuteChanged();
            }
        }

        private bool CanStartOperation => _isActive && !IsLoading && !_isPromptOpen;

        public override Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            _operationVersion++;
            _isActive = true;
            _isPromptOpen = false;
            IsLoading = false;
            IsResettable = false;

            var authState = ProtoService.GetAuthorizationState();
            if (authState is AuthorizationStateWaitPassword waitPassword)
            {
                _parameters = waitPassword;
                RecoveryEmailAddressPattern = waitPassword.RecoveryEmailAddressPattern;
            }
            else
            {
                _parameters = null;
                RecoveryEmailAddressPattern = null;
            }

            RaiseCommandsCanExecuteChanged();
            return Task.CompletedTask;
        }

        public override Task OnNavigatedFromAsync(IDictionary<string, object> pageState, bool suspending)
        {
            if (!suspending)
            {
                _operationVersion++;
                _isActive = false;
                _isPromptOpen = false;
                IsLoading = false;
                RaiseCommandsCanExecuteChanged();
            }

            return base.OnNavigatedFromAsync(pageState, suspending);
        }

        private string _recoveryEmailAddressPattern;
        public string RecoveryEmailAddressPattern
        {
            get { return _recoveryEmailAddressPattern; }
            set { Set(ref _recoveryEmailAddressPattern, value); }
        }

        private string _recoveryCode;
        public string RecoveryCode
        {
            get { return _recoveryCode; }
            set { Set(ref _recoveryCode, value); }
        }

        private bool _isResettable;
        public bool IsResettable
        {
            get { return _isResettable; }
            set
            {
                if (Set(ref _isResettable, value))
                {
                    ResetCommand?.RaiseCanExecuteChanged();
                }
            }
        }

        public RelayCommand SendCommand { get; }
        private async void SendExecute()
        {
            await SendCoreAsync();
        }

        private async Task SendCoreAsync()
        {
            if (!CanStartOperation || _parameters == null)
            {
                return;
            }

            var code = _recoveryCode;
            if (string.IsNullOrEmpty(code))
            {
                RaisePropertyChanged("RECOVERY_CODE_INVALID");
                return;
            }

            var operationVersion = _operationVersion;
            IsLoading = true;

            try
            {
                var response = await ProtoService.SendAsync(new RecoverAuthenticationPassword(code, string.Empty, string.Empty));
                if (!IsOperationCurrent(operationVersion))
                {
                    return;
                }

                if (response is Error error)
                {
                    await HandleRecoveryErrorAsync(error, operationVersion);
                }
                else if (!(response is Ok))
                {
                    await ShowMessageAsync(operationVersion, Strings.Resources.ErrorOccurred);
                }
            }
            catch (Exception exception)
            {
                LogError("account.recoverAuthenticationPassword exception ", exception);
                await ShowMessageAsync(operationVersion, Strings.Resources.ErrorOccurred);
            }
            finally
            {
                if (IsOperationCurrent(operationVersion))
                {
                    IsLoading = false;
                }
            }
        }

        public RelayCommand ForgotCommand { get; }
        private async void ForgotExecute()
        {
            await ForgotCoreAsync();
        }

        private async Task ForgotCoreAsync()
        {
            if (!CanStartOperation || _parameters == null)
            {
                return;
            }

            var operationVersion = _operationVersion;
            if (_parameters.HasRecoveryEmailAddress)
            {
                IsLoading = true;
                try
                {
                    var response = await ProtoService.SendAsync(new RequestAuthenticationPasswordRecovery());
                    if (!IsOperationCurrent(operationVersion))
                    {
                        return;
                    }

                    if (response is Error error)
                    {
                        await ShowResponseErrorAsync(operationVersion, error);
                    }
                    else if (!(response is Ok))
                    {
                        await ShowMessageAsync(operationVersion, Strings.Resources.ErrorOccurred);
                    }
                }
                catch (Exception exception)
                {
                    LogError("account.requestAuthenticationPasswordRecovery exception ", exception);
                    await ShowMessageAsync(operationVersion, Strings.Resources.ErrorOccurred);
                }
                finally
                {
                    if (IsOperationCurrent(operationVersion))
                    {
                        IsLoading = false;
                    }
                }

                return;
            }

            _isPromptOpen = true;
            RaiseCommandsCanExecuteChanged();
            try
            {
                await ShowMessageAsync(operationVersion, Strings.Resources.RestorePasswordNoEmailText, Strings.Resources.RestorePasswordNoEmailTitle);
                if (IsOperationCurrent(operationVersion))
                {
                    IsResettable = true;
                }
            }
            finally
            {
                if (IsOperationCurrent(operationVersion))
                {
                    _isPromptOpen = false;
                    RaiseCommandsCanExecuteChanged();
                }
            }
        }

        public RelayCommand ResetCommand { get; }
        private async void ResetExecute()
        {
            await ResetCoreAsync();
        }

        private async Task ResetCoreAsync()
        {
            if (!CanStartOperation || _parameters == null || _parameters.HasRecoveryEmailAddress || !IsResettable)
            {
                return;
            }

            var operationVersion = _operationVersion;
            _isPromptOpen = true;
            RaiseCommandsCanExecuteChanged();

            try
            {
                var confirm = await MessagePopup.ShowAsync(
                    Strings.Resources.ResetMyAccountWarningText,
                    Strings.Resources.ResetMyAccountWarning,
                    Strings.Resources.ResetMyAccountWarningReset,
                    Strings.Resources.Cancel);

                if (!IsOperationCurrent(operationVersion) || confirm != ContentDialogResult.Primary)
                {
                    return;
                }

                IsLoading = true;
                var response = await ProtoService.SendAsync(new DeleteAccount("Forgot password", string.Empty));
                if (!IsOperationCurrent(operationVersion))
                {
                    return;
                }

                if (response is Error error)
                {
                    await HandleResetErrorAsync(error, operationVersion);
                }
                else if (!(response is Ok))
                {
                    await ShowMessageAsync(operationVersion, Strings.Resources.ErrorOccurred);
                }
            }
            catch (Exception exception)
            {
                LogError("account.deleteAccount exception ", exception);
                await ShowMessageAsync(operationVersion, Strings.Resources.ErrorOccurred);
            }
            finally
            {
                if (IsOperationCurrent(operationVersion))
                {
                    IsLoading = false;
                    _isPromptOpen = false;
                    RaiseCommandsCanExecuteChanged();
                }
            }
        }

        private async Task HandleRecoveryErrorAsync(Error error, int operationVersion)
        {
            Logs.Logger.Error(Logs.Target.API, "account.recoverAuthenticationPassword error " + error);

            if (error.TypeEquals(ErrorType.CODE_INVALID) || error.TypeEquals(ErrorType.CODE_EMPTY))
            {
                RecoveryCode = string.Empty;
                RaisePropertyChanged("RECOVERY_CODE_INVALID");
            }
            else if (error.TypeEquals(ErrorType.PASSWORD_RECOVERY_EXPIRED))
            {
                RecoveryCode = string.Empty;
                RaisePropertyChanged("RECOVERY_CODE_INVALID");
                await ShowMessageAsync(operationVersion, Strings.Resources.CodeExpired);
            }
            else if (error.CodeEquals(ErrorCode.FLOOD))
            {
                await ShowMessageAsync(operationVersion, GetFloodWaitText(error.Message));
            }
            else
            {
                await ShowResponseErrorAsync(operationVersion, error);
            }
        }

        private async Task HandleResetErrorAsync(Error error, int operationVersion)
        {
            Logs.Logger.Error(Logs.Target.API, "account.deleteAccount error " + error);

            if (error.Message != null && error.Message.StartsWith("2FA_RECENT_CONFIRM", StringComparison.Ordinal))
            {
                await ShowMessageAsync(operationVersion, Strings.Resources.ResetAccountCancelledAlert);
            }
            else if (TryGetWaitSeconds(error.Message, "2FA_CONFIRM_WAIT_", out int seconds))
            {
                var message = Strings.Resources.ResetAccountStatus + " " + Locale.FormatCallDuration(seconds);
                await ShowMessageAsync(operationVersion, message, Strings.Resources.ResetAccount);
            }
            else if (error.CodeEquals(ErrorCode.FLOOD))
            {
                await ShowMessageAsync(operationVersion, GetFloodWaitText(error.Message));
            }
            else
            {
                await ShowResponseErrorAsync(operationVersion, error);
            }
        }

        private async Task ShowResponseErrorAsync(int operationVersion, Error error)
        {
            var message = error == null || string.IsNullOrWhiteSpace(error.Message)
                ? Strings.Resources.ErrorOccurred
                : error.Message;
            await ShowMessageAsync(operationVersion, message);
        }

        private async Task ShowMessageAsync(int operationVersion, string message, string title = null)
        {
            if (!IsOperationCurrent(operationVersion))
            {
                return;
            }

            try
            {
                await MessagePopup.ShowAsync(
                    string.IsNullOrWhiteSpace(message) ? Strings.Resources.ErrorOccurred : message,
                    title ?? Strings.Resources.AppName,
                    Strings.Resources.OK);
            }
            catch (Exception exception)
            {
                LogError("account.recovery message dialog exception ", exception);
            }
        }

        private bool IsOperationCurrent(int operationVersion)
        {
            return _isActive && operationVersion == _operationVersion;
        }

        private static bool TryGetWaitSeconds(string message, string prefix, out int seconds)
        {
            seconds = 0;
            if (message == null || !message.StartsWith(prefix, StringComparison.Ordinal))
            {
                return false;
            }

            return int.TryParse(message.Substring(prefix.Length), out seconds) && seconds > 0;
        }

        private static string GetFloodWaitText(string message)
        {
            if (TryGetWaitSeconds(message, "FLOOD_WAIT_", out int seconds))
            {
                return string.Format(Strings.Resources.FloodWaitTime, Locale.FormatCallDuration(seconds));
            }

            return Strings.Resources.FloodWait;
        }

        private void RaiseCommandsCanExecuteChanged()
        {
            SendCommand?.RaiseCanExecuteChanged();
            ForgotCommand?.RaiseCanExecuteChanged();
            ResetCommand?.RaiseCanExecuteChanged();
        }

        private static void LogError(string prefix, Exception exception)
        {
            Logs.Logger.Error(Logs.Target.API, prefix + exception);
        }
    }
}
