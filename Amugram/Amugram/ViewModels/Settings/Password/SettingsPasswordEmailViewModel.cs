using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Amugram.Views.Settings.Password;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels.Settings.Password
{
    public class SettingsPasswordEmailViewModel : TLViewModelBase
    {
        public SettingsPasswordEmailViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            SendCommand = new RelayCommand(SendExecute, () => !IsLoading);
        }

        private string _password;
        private string _hint;
        private int _navigationVersion;
        private bool _isActive;

        private string _address;
        public string Address
        {
            get => _address;
            set => Set(ref _address, value);
        }

        public override Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            _navigationVersion++;
            _isActive = true;

            if (state.TryGet("password", out string password))
            {
                _password = password;
            }

            if (state.TryGet("hint", out string hint))
            {
                _hint = hint;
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

        public RelayCommand SendCommand { get; }
        private async void SendExecute()
        {
            if (!_isActive || IsLoading)
            {
                return;
            }

            var navigationVersion = _navigationVersion;
            SetLoading(true);
            try
            {
                var password = _password;
                var hint = _hint;
                var address = _address;
                var addressValid = true;

                if (string.IsNullOrEmpty(address) || !new EmailAddressAttribute().IsValid(address))
                {
                    address = string.Empty;
                    addressValid = false;

                    var confirm = await MessagePopup.ShowAsync(Strings.Resources.YourEmailSkipWarningText, Strings.Resources.YourEmailSkipWarning, Strings.Resources.YourEmailSkip, Strings.Resources.Cancel);
                    if (!IsCurrentPage(navigationVersion) || confirm != ContentDialogResult.Primary)
                    {
                        return;
                    }
                }

                if (!IsCurrentPage(navigationVersion))
                {
                    return;
                }

                var response = await ProtoService.SendAsync(new SetPassword(string.Empty, password, hint, addressValid, address));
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
                            { "email", address },
                            { "pattern", passwordState.RecoveryEmailAddressCodeInfo.EmailAddressPattern },
                            { "length", passwordState.RecoveryEmailAddressCodeInfo.Length }
                        };

                        NavigationService.Navigate(typeof(SettingsPasswordConfirmPage), state: state);
                    }
                    else
                    {
                        NavigationService.Navigate(typeof(SettingsPasswordDonePage));
                    }
                }
                else if (response is Error error)
                {
                    if (error.TypeEquals(ErrorType.EMAIL_INVALID))
                    {
                        await ShowFailureAsync(Strings.Resources.PasswordEmailInvalid, navigationVersion);
                    }
                    else
                    {
                        await ShowErrorAsync(error, navigationVersion);
                    }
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
            var message = error.TypeEquals(ErrorType.PASSWORD_RECOVERY_EXPIRED)
                ? Strings.Resources.CodeExpired
                : string.IsNullOrWhiteSpace(error.Message)
                    ? Strings.Resources.ErrorOccurred
                    : error.Message;

            await ShowFailureAsync(message, navigationVersion);
        }
    }
}
