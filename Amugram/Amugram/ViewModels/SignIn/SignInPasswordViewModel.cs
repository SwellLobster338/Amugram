using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Entities;
using Amugram.Navigation.Services;
using Amugram.Services;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels.SignIn
{
    public class SignInPasswordViewModel : TLViewModelBase
    {
        private AuthorizationStateWaitPassword _parameters;
        private int _operationVersion;
        private bool _isActive;

        public SignInPasswordViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            SendCommand = new RelayCommand(SendExecute, () => CanStartOperation);
            ForgotCommand = new RelayCommand(ForgotExecute, () => CanStartOperation);
            ResetCommand = new RelayCommand(ResetExecute, () => CanStartOperation && IsResettable);
        }

        private bool CanStartOperation => _isActive && _parameters != null && !IsLoading;

        public override Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            _operationVersion++;
            _isActive = true;
            _parameters = null;
            Password = string.Empty;
            PasswordHint = null;
            IsResettable = false;
            IsLoading = false;

            var authState = ProtoService.GetAuthorizationState();
            if (authState is AuthorizationStateWaitPassword waitPassword)
            {
                _parameters = waitPassword;
                PasswordHint = waitPassword.PasswordHint;
            }

            RaiseCommandsCanExecuteChanged();
            return Task.CompletedTask;
        }

        private string _passwordHint;
        public string PasswordHint
        {
            get { return _passwordHint; }
            set { Set(ref _passwordHint, value); }
        }

        private string _password;
        public string Password
        {
            get { return _password; }
            set { Set(ref _password, value); }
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
            if (!CanStartOperation)
            {
                return;
            }

            if (string.IsNullOrEmpty(_password))
            {
                RaisePropertyChanged("PASSWORD_INVALID");
                return;
            }

            var operationVersion = _operationVersion;
            SetBusy(true);

            try
            {
                var response = await ProtoService.SendAsync(new CheckAuthenticationPassword(_password));
                if (!IsCurrent(operationVersion))
                {
                    return;
                }

                if (response is Ok)
                {
                    // The authorization update owns navigation after a correct password.
                    return;
                }

                if (response is Error error)
                {
                    Logs.Logger.Error(Logs.Target.API, "account.checkPassword error code=" + error.Code);
                    if (error.TypeEquals(ErrorType.PASSWORD_HASH_INVALID) || error.TypeEquals(ErrorType.PASSWORD_EMPTY))
                    {
                        Password = string.Empty;
                        RaisePropertyChanged("PASSWORD_INVALID");
                    }
                    else if (error.CodeEquals(ErrorCode.FLOOD))
                    {
                        AlertsService.ShowFloodWaitAlert(error.Message);
                    }
                    else if (error.Code != -1000)
                    {
                        await ShowMessageAsync(GetErrorMessage(error), operationVersion);
                    }

                    return;
                }

                await ShowMessageAsync(Strings.Resources.ErrorOccurred, operationVersion);
            }
            catch (Exception exception)
            {
                Logs.Logger.Error(Logs.Target.API, "account.checkPassword exception " + exception.GetType().Name);
                await ShowMessageAsync(Strings.Resources.ErrorOccurred, operationVersion);
            }
            finally
            {
                if (IsCurrent(operationVersion))
                {
                    SetBusy(false);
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
            if (!CanStartOperation)
            {
                return;
            }

            var operationVersion = _operationVersion;
            SetBusy(true);
            try
            {
                if (_parameters.HasRecoveryEmailAddress)
                {
                    var response = await ProtoService.SendAsync(new RequestAuthenticationPasswordRecovery());
                    if (!IsCurrent(operationVersion))
                    {
                        return;
                    }

                    if (response is Ok)
                    {
                        // TDLib publishes the next authorization state and the root handles navigation.
                        return;
                    }

                    if (response is Error error)
                    {
                        Logs.Logger.Error(Logs.Target.API, "account.requestPasswordRecovery error code=" + error.Code);
                        if (error.Code != -1000)
                        {
                            await ShowMessageAsync(GetErrorMessage(error), operationVersion);
                        }

                        return;
                    }

                    await ShowMessageAsync(Strings.Resources.ErrorOccurred, operationVersion);
                    return;
                }

                await MessagePopup.ShowAsync(Strings.Resources.RestorePasswordNoEmailText, Strings.Resources.RestorePasswordNoEmailTitle, Strings.Resources.OK);
                if (IsCurrent(operationVersion))
                {
                    IsResettable = true;
                }
            }
            catch (Exception exception)
            {
                Logs.Logger.Error(Logs.Target.API, "account.requestPasswordRecovery exception " + exception.GetType().Name);
                await ShowMessageAsync(Strings.Resources.ErrorOccurred, operationVersion);
            }
            finally
            {
                if (IsCurrent(operationVersion))
                {
                    SetBusy(false);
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
            if (!CanStartOperation || !IsResettable)
            {
                return;
            }

            var operationVersion = _operationVersion;
            SetBusy(true);
            try
            {
                var confirm = await MessagePopup.ShowAsync(Strings.Resources.ResetMyAccountWarningText, Strings.Resources.ResetMyAccountWarning, Strings.Resources.ResetMyAccountWarningReset, Strings.Resources.Cancel);
                if (!IsCurrent(operationVersion) || confirm != ContentDialogResult.Primary)
                {
                    return;
                }

                var response = await ProtoService.SendAsync(new DeleteAccount("Forgot password", string.Empty));
                if (!IsCurrent(operationVersion))
                {
                    return;
                }

                if (response is Ok)
                {
                    // TDLib updates authorization state; the root owns navigation back to sign-in.
                    return;
                }

                if (response is Error error)
                {
                    Logs.Logger.Error(Logs.Target.API, "account.deleteAccount error code=" + error.Code);
                    await ShowMessageAsync(GetResetErrorMessage(error), operationVersion);
                    return;
                }

                await ShowMessageAsync(Strings.Resources.ErrorOccurred, operationVersion);
            }
            catch (Exception exception)
            {
                Logs.Logger.Error(Logs.Target.API, "account.deleteAccount exception " + exception.GetType().Name);
                await ShowMessageAsync(Strings.Resources.ErrorOccurred, operationVersion);
            }
            finally
            {
                if (IsCurrent(operationVersion))
                {
                    SetBusy(false);
                }
            }
        }

        private void SetBusy(bool busy)
        {
            IsLoading = busy;
            RaiseCommandsCanExecuteChanged();
        }

        private void RaiseCommandsCanExecuteChanged()
        {
            SendCommand.RaiseCanExecuteChanged();
            ForgotCommand.RaiseCanExecuteChanged();
            ResetCommand.RaiseCanExecuteChanged();
        }

        private async Task ShowMessageAsync(string message, int operationVersion)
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
                Logs.Logger.Error(Logs.Target.API, "account.password error dialog " + exception.GetType().Name);
            }
        }

        private string GetErrorMessage(Error error)
        {
            return string.IsNullOrWhiteSpace(error.Message) ? Strings.Resources.ErrorOccurred : error.Message;
        }

        private string GetResetErrorMessage(Error error)
        {
            if (error.Message != null && error.Message.Contains("2FA_RECENT_CONFIRM"))
            {
                return Strings.Resources.ResetAccountCancelledAlert;
            }

            // TDLib's wait code includes the remaining delay (2FA_CONFIRM_WAIT_<seconds>).
            // Show it so the user knows why reset did not run and can retry later.
            return GetErrorMessage(error);
        }

        private bool IsCurrent(int operationVersion)
        {
            return _isActive && _parameters != null && operationVersion == _operationVersion;
        }

        public override void OnNavigatingFrom(NavigatingEventArgs args)
        {
            base.OnNavigatingFrom(args);
            if (args != null && !args.Suspending)
            {
                _operationVersion++;
                _isActive = false;
                _parameters = null;
                Password = string.Empty;
                IsResettable = false;
                IsLoading = false;
                RaiseCommandsCanExecuteChanged();
            }
        }
    }
}
