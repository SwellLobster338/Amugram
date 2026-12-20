using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Entities;
using Amugram.Services;
using Amugram.Views.Settings.Password;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels.Settings
{
    public enum SettingsPasswordState
    {
        Confirm,
        Create,
        Manage,
        Input,
        Recovery
    }

    public class SettingsPasswordViewModel : TLViewModelBase
    {
        private PasswordState _passwordState;
        private string _password;
        private string _verifiedPassword;
        private int _navigationVersion;
        private bool _isActive;

        public SettingsPasswordViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            Input = new InputViewModel(this, protoService, cacheService, settingsService, aggregator);

            SendCommand = new RelayCommand(SendExecute, CanConfirm);
            EnableCommand = new RelayCommand(EnableExecute, CanEnable);
            DisableCommand = new RelayCommand(DisableExecute, CanDisable);
            ChangeRecoveryEmailCommand = new RelayCommand(ChangeRecoveryEmailExecute, CanChangeRecoveryEmail);
            RetryCommand = new RelayCommand(RetryExecute, CanRetryLoadState);
        }

        public override async Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            var navigationVersion = ++_navigationVersion;
            _isActive = true;
            _passwordState = null;
            _password = null;
            _verifiedPassword = null;
            Password = null;
            PasswordHint = null;
            Input.ClearFields();
            await LoadPasswordStateAsync(navigationVersion);
        }

        private async Task LoadPasswordStateAsync(int navigationVersion)
        {
            SetLoading(true);
            try
            {
                var response = await ProtoService.SendAsync(new GetPasswordState());
                if (!IsCurrentPage(navigationVersion))
                {
                    return;
                }

                if (response is PasswordState passwordState)
                {
                    Update(passwordState, false);
                }
                else if (response is Error error)
                {
                    State = SettingsPasswordState.Recovery;
                    await ShowErrorAsync(error, navigationVersion);
                }
                else
                {
                    State = SettingsPasswordState.Recovery;
                    await ShowFailureAsync(Strings.Resources.ErrorOccurred, navigationVersion);
                }
            }
            catch
            {
                if (IsCurrentPage(navigationVersion))
                {
                    State = SettingsPasswordState.Recovery;
                    await ShowFailureAsync(Strings.Resources.ErrorOccurred, navigationVersion);
                }
            }
            finally
            {
                if (IsCurrentPage(navigationVersion))
                {
                    SetLoading(false);
                }
            }
        }

        private bool CanRetryLoadState()
        {
            return _isActive && !IsLoading && State == SettingsPasswordState.Recovery && _passwordState == null;
        }

        private async void RetryExecute()
        {
            if (!CanRetryLoadState())
            {
                return;
            }

            var navigationVersion = ++_navigationVersion;
            await LoadPasswordStateAsync(navigationVersion);
        }

        public override Task OnNavigatedFromAsync(IDictionary<string, object> pageState, bool suspending)
        {
            if (!suspending)
            {
                _isActive = false;
                _navigationVersion++;
                _password = null;
                _verifiedPassword = null;
                Password = null;
                PasswordHint = null;
                Input.ClearFields();
                SetLoading(false);
            }

            return base.OnNavigatedFromAsync(pageState, suspending);
        }

        private void Update(PasswordState passwordState, bool justSet)
        {
            _passwordState = passwordState;
            PasswordHint = passwordState.HasPassword ? passwordState.PasswordHint : null;

            if (!passwordState.HasPassword)
            {
                _verifiedPassword = null;
                State = SettingsPasswordState.Create;
            }
            else if (justSet)
            {
                State = SettingsPasswordState.Manage;
            }
            else
            {
                State = SettingsPasswordState.Confirm;
            }
        }

        private bool IsCurrentPage(int navigationVersion)
        {
            return _isActive && navigationVersion == _navigationVersion;
        }

        private bool IsCurrentInputPage(int navigationVersion)
        {
            return IsCurrentPage(navigationVersion) && State == SettingsPasswordState.Input;
        }

        private bool CanConfirm()
        {
            return _isActive && !IsLoading && State == SettingsPasswordState.Confirm && _passwordState != null && _passwordState.HasPassword;
        }

        private bool CanEnable()
        {
            return _isActive && !IsLoading && _passwordState != null &&
                (State == SettingsPasswordState.Create || State == SettingsPasswordState.Manage);
        }

        private bool CanDisable()
        {
            return _isActive && !IsLoading && State == SettingsPasswordState.Manage &&
                _passwordState != null && _passwordState.HasPassword && !string.IsNullOrEmpty(_verifiedPassword);
        }

        private bool CanChangeRecoveryEmail()
        {
            return _isActive && !IsLoading && State == SettingsPasswordState.Manage &&
                _passwordState != null && _passwordState.HasPassword && !string.IsNullOrEmpty(_verifiedPassword);
        }

        public RelayCommand ChangeRecoveryEmailCommand { get; }
        private async void ChangeRecoveryEmailExecute()
        {
            if (!CanChangeRecoveryEmail())
            {
                return;
            }

            var navigationVersion = _navigationVersion;
            var emailInput = new TextBox
            {
                PlaceholderText = Strings.Resources.RecoveryEmail,
                InputScope = new Windows.UI.Xaml.Input.InputScope
                {
                    Names = { new Windows.UI.Xaml.Input.InputScopeName(Windows.UI.Xaml.Input.InputScopeNameValue.EmailNameOrAddress) }
                },
                MinHeight = 56,
                MaxWidth = 360,
                HorizontalAlignment = Windows.UI.Xaml.HorizontalAlignment.Stretch
            };
            Windows.UI.Xaml.Automation.AutomationProperties.SetName(emailInput, Strings.Resources.RecoveryEmail);

            var dialog = new ContentDialog
            {
                Title = Strings.Resources.ChangeRecoveryEmail,
                Content = emailInput,
                PrimaryButtonText = Strings.Resources.Continue,
                SecondaryButtonText = Strings.Resources.Cancel,
                DefaultButton = ContentDialogButton.Primary
            };

            ContentDialogResult result;
            try
            {
                result = await dialog.ShowAsync();
            }
            catch
            {
                return;
            }

            if (result != ContentDialogResult.Primary || !IsCurrentPage(navigationVersion) || !CanChangeRecoveryEmail())
            {
                emailInput.Text = string.Empty;
                return;
            }

            var address = (emailInput.Text ?? string.Empty).Trim();
            emailInput.Text = string.Empty;
            if (string.IsNullOrEmpty(address) || !new EmailAddressAttribute().IsValid(address))
            {
                await ShowFailureAsync(Strings.Resources.PasswordEmailInvalid, navigationVersion);
                return;
            }

            SetLoading(true);
            try
            {
                var response = await ProtoService.SendAsync(new SetRecoveryEmailAddress(_verifiedPassword, address));
                if (!IsCurrentPage(navigationVersion))
                {
                    return;
                }

                if (response is PasswordState passwordState)
                {
                    if (passwordState.RecoveryEmailAddressCodeInfo != null)
                    {
                        var state = new Dictionary<string, object>
                        {
                            { "pattern", passwordState.RecoveryEmailAddressCodeInfo.EmailAddressPattern },
                            { "length", passwordState.RecoveryEmailAddressCodeInfo.Length }
                        };
                        NavigationService.Navigate(typeof(SettingsPasswordConfirmPage), state: state);
                    }
                    else
                    {
                        Update(passwordState, true);
                    }
                }
                else if (response is Error error)
                {
                    await ShowErrorAsync(error, navigationVersion);
                }
                else
                {
                    await ShowFailureAsync(Strings.Resources.ErrorOccurred, navigationVersion);
                }
            }
            catch
            {
                await ShowFailureAsync(Strings.Resources.ErrorOccurred, navigationVersion);
            }
            finally
            {
                if (IsCurrentPage(navigationVersion))
                {
                    SetLoading(false);
                }
            }
        }

        private bool CanSendInput()
        {
            return _isActive && State == SettingsPasswordState.Input && !IsLoading;
        }

        private void SetLoading(bool value)
        {
            IsLoading = value;
            SendCommand?.RaiseCanExecuteChanged();
            EnableCommand?.RaiseCanExecuteChanged();
            DisableCommand?.RaiseCanExecuteChanged();
            ChangeRecoveryEmailCommand?.RaiseCanExecuteChanged();
            RetryCommand?.RaiseCanExecuteChanged();
            Input?.SendCommand?.RaiseCanExecuteChanged();
        }

        private async Task ShowFailureAsync(string message, int navigationVersion)
        {
            if (IsCurrentPage(navigationVersion))
            {
                await MessagePopup.ShowAsync(message, Strings.Resources.AppName, Strings.Resources.OK);
            }
        }

        private async Task ShowErrorAsync(Error error, int navigationVersion)
        {
            var message = error.CodeEquals(ErrorCode.FLOOD)
                ? Strings.Resources.FloodWait
                : error.TypeEquals(ErrorType.EMAIL_INVALID)
                    ? Strings.Resources.PasswordEmailInvalid
                    : string.IsNullOrWhiteSpace(error.Message)
                        ? Strings.Resources.ErrorOccurred
                        : error.Message;

            await ShowFailureAsync(message, navigationVersion);
        }

        public InputViewModel Input { get; private set; }

        private SettingsPasswordState _state;
        public SettingsPasswordState State
        {
            get { return _state; }
            set
            {
                if (Set(ref _state, value))
                {
                    SendCommand?.RaiseCanExecuteChanged();
                    EnableCommand?.RaiseCanExecuteChanged();
                    DisableCommand?.RaiseCanExecuteChanged();
                    ChangeRecoveryEmailCommand?.RaiseCanExecuteChanged();
                    RetryCommand?.RaiseCanExecuteChanged();
                    Input?.SendCommand?.RaiseCanExecuteChanged();
                }
            }
        }

        private string _passwordHint;
        public string PasswordHint
        {
            get { return _passwordHint; }
            set { Set(ref _passwordHint, value); }
        }

        public string Password
        {
            get { return _password; }
            set
            {
                if (Set(ref _password, value))
                {
                    SendCommand?.RaiseCanExecuteChanged();
                }
            }
        }

        public RelayCommand SendCommand { get; }
        private async void SendExecute()
        {
            if (!CanConfirm())
            {
                return;
            }

            var password = Password;
            if (string.IsNullOrWhiteSpace(password))
            {
                await MessagePopup.ShowAsync(Strings.Resources.PleaseEnterCurrentPassword);
                return;
            }

            var navigationVersion = _navigationVersion;
            SetLoading(true);
            try
            {
                var response = await ProtoService.SendAsync(new GetRecoveryEmailAddress(password));
                if (!IsCurrentPage(navigationVersion))
                {
                    return;
                }

                if (response is RecoveryEmailAddress)
                {
                    _verifiedPassword = password;
                    Password = string.Empty;
                    State = SettingsPasswordState.Manage;
                }
                else if (response is Error error)
                {
                    if (error.TypeEquals(ErrorType.PASSWORD_HASH_INVALID))
                    {
                        Password = string.Empty;
                    }

                    await ShowErrorAsync(error, navigationVersion);
                }
                else
                {
                    await ShowFailureAsync(Strings.Resources.ErrorOccurred, navigationVersion);
                }
            }
            catch
            {
                await ShowFailureAsync(Strings.Resources.ErrorOccurred, navigationVersion);
            }
            finally
            {
                if (IsCurrentPage(navigationVersion))
                {
                    SetLoading(false);
                }
            }
        }

        #region Manage

        public RelayCommand EnableCommand { get; }
        private void EnableExecute()
        {
            if (CanEnable())
            {
                State = SettingsPasswordState.Input;
            }
        }

        public RelayCommand DisableCommand { get; }
        private async void DisableExecute()
        {
            if (!CanDisable())
            {
                return;
            }

            var navigationVersion = _navigationVersion;
            var state = _passwordState;
            var oldPassword = _verifiedPassword;

            var message = Strings.Resources.TurnPasswordOffQuestion;
            if (state.HasPassportData)
            {
                message += Environment.NewLine + Environment.NewLine + Strings.Resources.TurnPasswordOffPassport;
            }

            SetLoading(true);
            try
            {
                var confirm = await MessagePopup.ShowAsync(message, Strings.Resources.AppName, Strings.Resources.OK, Strings.Resources.Cancel);
                if (!IsCurrentPage(navigationVersion) || confirm != ContentDialogResult.Primary)
                {
                    return;
                }

                var response = await ProtoService.SendAsync(new SetPassword(oldPassword, string.Empty, string.Empty, false, string.Empty));
                if (!IsCurrentPage(navigationVersion))
                {
                    return;
                }

                if (response is PasswordState passwordState)
                {
                    if (!passwordState.HasPassword)
                    {
                        Update(passwordState, false);
                        _verifiedPassword = null;
                        Input.ClearFields();
                        NavigationService.GoBack();
                    }
                    else
                    {
                        Update(passwordState, false);
                        await ShowFailureAsync(Strings.Resources.ErrorOccurred, navigationVersion);
                    }
                }
                else if (response is Error error)
                {
                    if (error.TypeEquals(ErrorType.PASSWORD_HASH_INVALID))
                    {
                        _verifiedPassword = null;
                        Password = null;
                        State = SettingsPasswordState.Confirm;
                    }

                    await ShowErrorAsync(error, navigationVersion);
                }
                else
                {
                    await ShowFailureAsync(Strings.Resources.ErrorOccurred, navigationVersion);
                }
            }
            catch
            {
                await ShowFailureAsync(Strings.Resources.ErrorOccurred, navigationVersion);
            }
            finally
            {
                if (IsCurrentPage(navigationVersion))
                {
                    SetLoading(false);
                }
            }
        }

        public RelayCommand RetryCommand { get; }

        #endregion

        public class InputViewModel : TLViewModelBase
        {
            private SettingsPasswordViewModel _viewModel;

            public InputViewModel(SettingsPasswordViewModel viewModel, IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
                : base(protoService, cacheService, settingsService, aggregator)
            {
                _viewModel = viewModel;

                SendCommand = new RelayCommand(SendExecute, _viewModel.CanSendInput);
            }

            private string _password;
            public string Password
            {
                get { return _password; }
                set
                {
                    if (Set(ref _password, value))
                    {
                        SendCommand?.RaiseCanExecuteChanged();
                    }
                }
            }

            private string _passwordRetype;
            public string PasswordRetype
            {
                get { return _passwordRetype; }
                set
                {
                    if (Set(ref _passwordRetype, value))
                    {
                        SendCommand?.RaiseCanExecuteChanged();
                    }
                }
            }

            private string _passwordHint;
            public string PasswordHint
            {
                get { return _passwordHint; }
                set
                {
                    if (Set(ref _passwordHint, value))
                    {
                        SendCommand?.RaiseCanExecuteChanged();
                    }
                }
            }

            private string _emailAddress;
            public string EmailAddress
            {
                get { return _emailAddress; }
                set
                {
                    if (Set(ref _emailAddress, value))
                    {
                        SendCommand?.RaiseCanExecuteChanged();
                    }
                }
            }

            public void ClearFields()
            {
                Password = null;
                PasswordRetype = null;
                PasswordHint = null;
                EmailAddress = null;
            }

            public RelayCommand SendCommand { get; }
            private async void SendExecute()
            {
                if (!_viewModel.CanSendInput())
                {
                    return;
                }

                var navigationVersion = _viewModel._navigationVersion;
                _viewModel.SetLoading(true);
                try
                {
                    var oldPassword = _viewModel._verifiedPassword ?? string.Empty;
                    var password = _password ?? string.Empty;
                    var passwordRetype = _passwordRetype ?? string.Empty;
                    var passwordHint = _passwordHint ?? string.Empty;
                    var enteredEmailAddress = _emailAddress ?? string.Empty;
                    var emailAddress = enteredEmailAddress;
                    var emailValid = true;

                    if (string.IsNullOrWhiteSpace(password))
                    {
                        return;
                    }

                    if (!string.Equals(password, passwordRetype))
                    {
                        await MessagePopup.ShowAsync(Strings.Resources.PasswordDoNotMatch, Strings.Resources.AppName, Strings.Resources.OK);
                        return;
                    }

                    if (string.Equals(password, passwordHint, StringComparison.Ordinal))
                    {
                        await MessagePopup.ShowAsync(Strings.Resources.PasswordAsHintError, Strings.Resources.AppName, Strings.Resources.OK);
                        return;
                    }

                    if (string.IsNullOrEmpty(emailAddress) || !new EmailAddressAttribute().IsValid(emailAddress))
                    {
                        emailValid = false;
                        emailAddress = string.Empty;

                        var confirm = await MessagePopup.ShowAsync(Strings.Resources.YourEmailSkipWarningText, Strings.Resources.YourEmailSkipWarning, Strings.Resources.YourEmailSkip, Strings.Resources.Cancel);
                        if (!_viewModel.IsCurrentInputPage(navigationVersion) || confirm != ContentDialogResult.Primary)
                        {
                            return;
                        }
                    }

                    if (!_viewModel.IsCurrentInputPage(navigationVersion) ||
                        !string.Equals(password, _password, StringComparison.Ordinal) ||
                        !string.Equals(passwordRetype, _passwordRetype, StringComparison.Ordinal) ||
                        !string.Equals(passwordHint, _passwordHint, StringComparison.Ordinal) ||
                        !string.Equals(enteredEmailAddress, _emailAddress, StringComparison.Ordinal))
                    {
                        return;
                    }

                    var response = await ProtoService.SendAsync(new SetPassword(oldPassword, password, passwordHint, emailValid, emailAddress));
                    if (!_viewModel.IsCurrentInputPage(navigationVersion))
                    {
                        return;
                    }

                    if (response is PasswordState passwordState)
                    {
                        if (passwordState.RecoveryEmailAddressCodeInfo != null)
                        {
                            var confirmationState = new Dictionary<string, object>
                            {
                                { "pattern", passwordState.RecoveryEmailAddressCodeInfo.EmailAddressPattern },
                                { "length", passwordState.RecoveryEmailAddressCodeInfo.Length }
                            };
                            NavigationService.Navigate(typeof(SettingsPasswordConfirmPage), state: confirmationState);
                        }
                        else if (passwordState.HasPassword)
                        {
                            _viewModel._verifiedPassword = password;
                            _viewModel.Update(passwordState, true);
                            ClearFields();
                        }
                        else
                        {
                            _viewModel._verifiedPassword = null;
                            _viewModel.Update(passwordState, false);
                            await _viewModel.ShowFailureAsync(Strings.Resources.ErrorOccurred, navigationVersion);
                        }
                    }
                    else if (response is Error error)
                    {
                        if (error.TypeEquals(ErrorType.PASSWORD_HASH_INVALID))
                        {
                            _viewModel._verifiedPassword = null;
                            _viewModel.Password = null;
                            _viewModel.State = SettingsPasswordState.Confirm;
                        }

                        await _viewModel.ShowErrorAsync(error, navigationVersion);
                    }
                    else
                    {
                        await _viewModel.ShowFailureAsync(Strings.Resources.ErrorOccurred, navigationVersion);
                    }
                }
                catch
                {
                    await _viewModel.ShowFailureAsync(Strings.Resources.ErrorOccurred, navigationVersion);
                }
                finally
                {
                    if (_viewModel.IsCurrentPage(navigationVersion))
                    {
                        _viewModel.SetLoading(false);
                    }
                }
            }
        }
    }
}
