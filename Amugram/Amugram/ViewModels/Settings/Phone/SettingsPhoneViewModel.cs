using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Entities;
using Amugram.Services;
using Amugram.Views.Settings;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels.Settings
{
    public class SettingsPhoneViewModel : TLViewModelBase
    {
        private bool _isSending;

        public SettingsPhoneViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            SendCommand = new RelayCommand(SendExecute, () => !_isSending && !IsLoading);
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

            if (!_isSending)
            {
                IsLoading = false;
                SendCommand.RaiseCanExecuteChanged();
            }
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

        public RelayCommand SendCommand { get; }
        private async void SendExecute()
        {
            if (_isSending)
            {
                return;
            }

            var phoneNumber = _phoneNumber?.Trim('+').Replace(" ", string.Empty);
            if (string.IsNullOrEmpty(phoneNumber))
            {
                RaisePropertyChanged("PHONE_NUMBER_INVALID");
                return;
            }

            _isSending = true;
            try
            {
                IsLoading = true;
                SendCommand.RaiseCanExecuteChanged();

                var optionResponse = await ProtoService.SendAsync(new SetOption("x_phonenumber", new OptionValueString(phoneNumber)));
                if (!(optionResponse is Ok))
                {
                    await ShowUnexpectedErrorAsync();
                    return;
                }

                var response = await ProtoService.SendAsync(new SendPhoneNumberCode(phoneNumber, new PhoneNumberAuthenticationSettings(false, false, false, false, false, null, new string[0]), new PhoneNumberCodeTypeChange()));
                if (response is AuthenticationCodeInfo info)
                {
                    App.Current.SessionState["x_codeinfo"] = info;
                    NavigationService.Navigate(typeof(SettingsPhoneSentCodePage));
                }
                else if (response is Error error)
                {
                    if (error.TypeEquals(ErrorType.PHONE_NUMBER_FLOOD))
                    {
                        await MessagePopup.ShowAsync("Sorry, you have deleted and re-created your account too many times recently. Please wait for a few days before signing up again.", "Telegram", "OK");
                    }
                    else
                    {
                        await new MessagePopup(error.Message ?? "Error message", error.Code.ToString()).ShowQueuedAsync();
                    }
                }
                else
                {
                    await ShowUnexpectedErrorAsync();
                }
            }
            catch
            {
                await ShowUnexpectedErrorAsync();
            }
            finally
            {
                _isSending = false;
                IsLoading = false;
                SendCommand.RaiseCanExecuteChanged();
            }
        }

        private async Task ShowUnexpectedErrorAsync()
        {
            try
            {
                await MessagePopup.ShowAsync(Strings.Resources.ErrorOccurred, Strings.Resources.AppName, Strings.Resources.OK);
            }
            catch
            {
                // Keep the async-void send path from leaking dialog-host failures.
            }
        }
    }
}
