using System.Collections.Generic;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Amugram.Views.Settings.Password;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels.Settings.Password
{
    public class SettingsPasswordConfirmViewModel : TLViewModelBase
    {
        public SettingsPasswordConfirmViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            ResendCommand = new RelayCommand(ResendExecute, () => !IsLoading);
            SendCommand = new RelayCommand(SendExecute, () => !IsLoading);
        }

        private int _length;
        private int _navigationVersion;
        private bool _isActive;

        private string _pattern;
        public string Pattern
        {
            get => _pattern;
            set => Set(ref _pattern, value);
        }

        private string _code;
        public string Code
        {
            get => _code;
            set
            {
                Set(ref _code, value);

                if (!string.IsNullOrEmpty(_code) && _code.Length == _length && _length > 0 && _isActive && !IsLoading)
                {
                    SendExecute();
                }
            }
        }

        public override Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            _navigationVersion++;
            _isActive = true;

            if (state.TryGet("email", out string email))
            {
                Pattern = email;
            }
            else if (state.TryGet("pattern", out string pattern))
            {
                Pattern = pattern;
            }

            if (state.TryGet("length", out int length))
            {
                _length = length;
            }

            return base.OnNavigatedToAsync(parameter, mode, state);
        }

        public override Task OnNavigatedFromAsync(IDictionary<string, object> pageState, bool suspending)
        {
            if (!suspending)
            {
                _isActive = false;
                _navigationVersion++;
            }
            return base.OnNavigatedFromAsync(pageState, suspending);
        }

        public RelayCommand ResendCommand { get; }
        private async void ResendExecute()
        {
            if (!_isActive || IsLoading)
            {
                return;
            }

            var navigationVersion = _navigationVersion;
            SetLoading(true);
            try
            {
                var response = await ProtoService.SendAsync(new ResendRecoveryEmailAddressCode());
                if (!IsCurrentPage(navigationVersion))
                {
                    return;
                }

                if (response is PasswordState passwordState && passwordState.RecoveryEmailAddressCodeInfo != null)
                {
                    Pattern = passwordState.RecoveryEmailAddressCodeInfo.EmailAddressPattern;
                    _length = passwordState.RecoveryEmailAddressCodeInfo.Length > 0
                        ? passwordState.RecoveryEmailAddressCodeInfo.Length
                        : 0;
                    Code = string.Empty;
                }
                else if (response is PasswordState)
                {
                    var resendState = (PasswordState)response;
                    await ShowFailureAsync(resendState.HasPassword
                        ? Strings.Resources.ErrorOccurred
                        : Strings.Resources.CodeExpired, navigationVersion);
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
                if (IsCurrentPage(navigationVersion))
                {
                    await ShowFailureAsync(Strings.Resources.ErrorOccurred, navigationVersion);
                }
            }
            finally
            {
                SetLoading(false);
            }
        }

        public RelayCommand SendCommand { get; }
        private async void SendExecute()
        {
            if (!_isActive || IsLoading)
            {
                return;
            }

            var code = _code;
            if (string.IsNullOrEmpty(code))
            {
                return;
            }

            var navigationVersion = _navigationVersion;
            SetLoading(true);
            try
            {
                var response = await ProtoService.SendAsync(new CheckRecoveryEmailAddressCode(code));
                if (!IsCurrentPage(navigationVersion))
                {
                    return;
                }

                if (response is PasswordState passwordState)
                {
                    if (passwordState.RecoveryEmailAddressCodeInfo != null)
                    {
                        Code = string.Empty;
                        await ShowFailureAsync(Strings.Resources.InvalidCode, navigationVersion);
                    }
                    else if (!passwordState.HasPassword)
                    {
                        Code = string.Empty;
                        await ShowFailureAsync(Strings.Resources.CodeExpired, navigationVersion);
                    }
                    else
                    {
                        NavigationService.Navigate(typeof(SettingsPasswordDonePage));
                    }
                }
                else if (response is Error error)
                {
                    Code = string.Empty;
                    await ShowErrorAsync(error, navigationVersion);
                }
                else
                {
                    await ShowFailureAsync(Strings.Resources.ErrorOccurred, navigationVersion);
                }
            }
            catch
            {
                if (IsCurrentPage(navigationVersion))
                {
                    await ShowFailureAsync(Strings.Resources.ErrorOccurred, navigationVersion);
                }
            }
            finally
            {
                SetLoading(false);
            }
        }

        private bool IsCurrentPage(int navigationVersion)
        {
            return _isActive && navigationVersion == _navigationVersion;
        }

        private void SetLoading(bool value)
        {
            IsLoading = value;
            SendCommand.RaiseCanExecuteChanged();
            ResendCommand.RaiseCanExecuteChanged();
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
            string message;
            if (error.TypeEquals(ErrorType.CODE_EMPTY) || error.TypeEquals(ErrorType.CODE_INVALID))
            {
                message = Strings.Resources.InvalidCode;
            }
            else if (error.TypeEquals(ErrorType.PASSWORD_RECOVERY_EXPIRED))
            {
                message = Strings.Resources.CodeExpired;
            }
            else
            {
                message = string.IsNullOrWhiteSpace(error.Message)
                    ? Strings.Resources.ErrorOccurred
                    : error.Message;
            }

            await ShowFailureAsync(message, navigationVersion);
        }
    }
}
